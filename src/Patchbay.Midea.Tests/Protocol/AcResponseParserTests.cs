namespace Patchbay.Midea.Tests.Protocol;

using Patchbay.Midea;
using Patchbay.Midea.Protocol;
using Xunit;

/// <summary>
/// Tests for <see cref="AcResponseParser"/> — verifies that byte offsets match the
/// Python midea-local XC0MessageBody, XA0MessageBody and XA1MessageBody classes.
///
/// Indexing note: the body passed to Parse has the body_type byte stripped.
/// Python body[1] == C# body[0] (power byte for C0/A0).
/// </summary>
public sealed class AcResponseParserTests
{
    // ── Test 1: C0 body parsed from captured device response ────────────

    /// <summary>
    /// Captured from real PortaSplit device:
    ///   01 75 66 7F 7F 00 3C 00 00 00 5E 67 09 70 00 00 00 00 00 00
    /// Expected parsed state documented inline.
    /// </summary>
    [Fact]
    public void ParseC0_captured_device_bytes_power_on()
    {
        var body = ParseHex("01 75 66 7F 7F 00 3C 00 00 00 5E 67 09 70 00 00 00 00 00 00");
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        // body[0] = 0x01 → bit0 = 1
        Assert.True(state!.PowerOn);
    }

    [Fact]
    public void ParseC0_captured_device_bytes_mode_dry()
    {
        var body = ParseHex("01 75 66 7F 7F 00 3C 00 00 00 5E 67 09 70 00 00 00 00 00 00");
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        // body[1] = 0x75 → (0x75 & 0xE0) >> 5 = 0x60 >> 5 = 3 = Dry
        Assert.Equal(OperationMode.Dry, state!.Mode);
    }

    [Fact]
    public void ParseC0_captured_device_bytes_target_temperature_21_5()
    {
        var body = ParseHex("01 75 66 7F 7F 00 3C 00 00 00 5E 67 09 70 00 00 00 00 00 00");
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        // body[1] = 0x75 → (0x75 & 0x0F) + 16 = 5 + 16 = 21; bit4=0x10 set → +0.5 → 21.5
        Assert.Equal(21.5f, state!.TargetTemperature);
    }

    [Fact]
    public void ParseC0_captured_device_bytes_fan_speed_auto()
    {
        var body = ParseHex("01 75 66 7F 7F 00 3C 00 00 00 5E 67 09 70 00 00 00 00 00 00");
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        // body[2] = 0x66 → 0x66 & 0x7F = 102 = Auto
        Assert.Equal(FanSpeed.Auto, state!.FanSpeed);
    }

    [Fact]
    public void ParseC0_captured_device_bytes_swing_vertical_only()
    {
        var body = ParseHex("01 75 66 7F 7F 00 3C 00 00 00 5E 67 09 70 00 00 00 00 00 00");
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        // body[6] = 0x3C → vert=(0x3C & 0x0C)=0x0C (yes), horiz=(0x3C & 0x03)=0x00 (no) → Vertical
        Assert.Equal(SwingMode.Vertical, state!.SwingMode);
    }

    [Fact]
    public void ParseC0_captured_device_bytes_no_boost_eco_sleep()
    {
        var body = ParseHex("01 75 66 7F 7F 00 3C 00 00 00 5E 67 09 70 00 00 00 00 00 00");
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        // body[7]=0x00 → no boost, body[8]=0x00 → no eco, body[9]=0x00 → no sleep
        Assert.False(state!.TurboMode);
        Assert.False(state!.EcoMode);
        Assert.False(state!.SleepMode);
    }

    [Fact]
    public void ParseC0_captured_device_bytes_indoor_temperature_22_0()
    {
        var body = ParseHex("01 75 66 7F 7F 00 3C 00 00 00 5E 67 09 70 00 00 00 00 00 00");
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        // body[10]=0x5E=94 → (94-50)/2 = 22.0; decimal body[14]=0x00 → low nibble=0 → no decimal
        Assert.Equal(22.0f, state!.IndoorTemperature);
    }

    [Fact]
    public void ParseC0_captured_device_bytes_outdoor_temperature_26_5()
    {
        var body = ParseHex("01 75 66 7F 7F 00 3C 00 00 00 5E 67 09 70 00 00 00 00 00 00");
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        // body[11]=0x67=103 → (103-50)/2 = 26.5; decimal body[14]=0x00 → high nibble=0 → no decimal
        Assert.Equal(26.5f, state!.OutdoorTemperature);
    }

    // ── Test 2: C0 body with constructed known bytes ─────────────────────

    /// <summary>
    /// Constructs a C0 body for:
    ///   PowerOn=true, Mode=Cool(2), TargetTemp=24.0, FanSpeed=Medium(60),
    ///   SwingMode=Both, EcoMode=true, TurboMode=true, SleepMode=true
    /// </summary>
    [Fact]
    public void ParseC0_constructed_power_on()
    {
        var body = BuildC0Body(powerOn: true, mode: 2, tempBase: 8, tempHalf: false,
            fanSpeed: 60, swingByte: 0x0F, boostBit8: true, ecoBit9: true, sleepBit10: true,
            indoorInt: 98, outdoorInt: 103);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.True(state!.PowerOn);
    }

    [Fact]
    public void ParseC0_constructed_mode_cool()
    {
        // Mode=Cool(2): (body[1] & 0xE0) >> 5 = 2
        var body = BuildC0Body(powerOn: true, mode: 2, tempBase: 8, tempHalf: false,
            fanSpeed: 60, swingByte: 0x0F, boostBit8: true, ecoBit9: true, sleepBit10: true,
            indoorInt: 98, outdoorInt: 103);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(OperationMode.Cool, state!.Mode);
    }

    [Fact]
    public void ParseC0_constructed_target_temperature_24()
    {
        // tempBase=8 → (8 & 0x0F) + 16 = 24; no half
        var body = BuildC0Body(powerOn: true, mode: 2, tempBase: 8, tempHalf: false,
            fanSpeed: 60, swingByte: 0x0F, boostBit8: true, ecoBit9: true, sleepBit10: true,
            indoorInt: 98, outdoorInt: 103);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(24.0f, state!.TargetTemperature);
    }

    [Fact]
    public void ParseC0_constructed_fan_speed_medium()
    {
        var body = BuildC0Body(powerOn: true, mode: 2, tempBase: 8, tempHalf: false,
            fanSpeed: 60, swingByte: 0x0F, boostBit8: true, ecoBit9: true, sleepBit10: true,
            indoorInt: 98, outdoorInt: 103);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(FanSpeed.Medium, state!.FanSpeed);
    }

    [Fact]
    public void ParseC0_constructed_swing_both()
    {
        // swingByte=0x0F → vert=(0x0F & 0x0C)=0x0C (yes), horiz=(0x0F & 0x03)=0x03 (yes) → Both
        var body = BuildC0Body(powerOn: true, mode: 2, tempBase: 8, tempHalf: false,
            fanSpeed: 60, swingByte: 0x0F, boostBit8: true, ecoBit9: true, sleepBit10: true,
            indoorInt: 98, outdoorInt: 103);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(SwingMode.Both, state!.SwingMode);
    }

    [Fact]
    public void ParseC0_constructed_swing_horizontal_only()
    {
        // swingByte=0x03 → vert=(0x03 & 0x0C)=0 (no), horiz=(0x03 & 0x03)=0x03 (yes) → Horizontal
        var body = BuildC0Body(powerOn: false, mode: 1, tempBase: 4, tempHalf: false,
            fanSpeed: 102, swingByte: 0x03, boostBit8: false, ecoBit9: false, sleepBit10: false,
            indoorInt: 98, outdoorInt: 98);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(SwingMode.Horizontal, state!.SwingMode);
    }

    [Fact]
    public void ParseC0_constructed_swing_off()
    {
        var body = BuildC0Body(powerOn: false, mode: 1, tempBase: 4, tempHalf: false,
            fanSpeed: 102, swingByte: 0x00, boostBit8: false, ecoBit9: false, sleepBit10: false,
            indoorInt: 98, outdoorInt: 98);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(SwingMode.Off, state!.SwingMode);
    }

    [Fact]
    public void ParseC0_constructed_eco_mode_true()
    {
        var body = BuildC0Body(powerOn: true, mode: 2, tempBase: 8, tempHalf: false,
            fanSpeed: 60, swingByte: 0x0F, boostBit8: true, ecoBit9: true, sleepBit10: true,
            indoorInt: 98, outdoorInt: 103);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.True(state!.EcoMode);
    }

    [Fact]
    public void ParseC0_constructed_turbo_mode_from_bit8()
    {
        // boost_mode from body[7] & 0x20 (Python body[8] & 0x20)
        var body = BuildC0Body(powerOn: true, mode: 2, tempBase: 8, tempHalf: false,
            fanSpeed: 60, swingByte: 0x0F, boostBit8: true, ecoBit9: false, sleepBit10: false,
            indoorInt: 98, outdoorInt: 103);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.True(state!.TurboMode);
    }

    [Fact]
    public void ParseC0_constructed_sleep_mode_true()
    {
        var body = BuildC0Body(powerOn: true, mode: 2, tempBase: 8, tempHalf: false,
            fanSpeed: 60, swingByte: 0x0F, boostBit8: false, ecoBit9: false, sleepBit10: true,
            indoorInt: 98, outdoorInt: 103);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.True(state!.SleepMode);
    }

    [Fact]
    public void ParseC0_constructed_indoor_temp_with_decimal()
    {
        // indoor: integer=98=(98-50)/2=24, decimal nibble=5 → 24.0 + 5*0.1 = 24.5
        var body = BuildC0BodyWithDecimal(indoorInt: 98, outdoorInt: 98, decimalByte: 0x05);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(24.5f, state!.IndoorTemperature, precision: 1);
    }

    [Fact]
    public void ParseC0_constructed_outdoor_temp_with_decimal()
    {
        // outdoor: integer=98=(98-50)/2=24, decimal high nibble=3 → 24.0 + 3*0.1 = 24.3
        var body = BuildC0BodyWithDecimal(indoorInt: 98, outdoorInt: 98, decimalByte: 0x30);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(24.3f, state!.OutdoorTemperature, precision: 1);
    }

    [Fact]
    public void ParseC0_half_degree_target_temperature()
    {
        // tempHalf=true: bit4 set → +0.5
        var body = BuildC0Body(powerOn: true, mode: 2, tempBase: 8, tempHalf: true,
            fanSpeed: 102, swingByte: 0x00, boostBit8: false, ecoBit9: false, sleepBit10: false,
            indoorInt: 98, outdoorInt: 98);
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(24.5f, state!.TargetTemperature);
    }

    // ── Test 3: A0 body parsing ──────────────────────────────────────────

    [Fact]
    public void ParseA0_power_on_bit0_of_body0()
    {
        // A0: power = body[0] & 0x01 (Python body[1] & 0x01)
        var body = BuildA0Body(powerOn: true, mode: 2, tempEncoded: 0x18, fanSpeed: 102,
            swingByte: 0x00, boostBit8: false, ecoBit9: false, sleepBit10: false);
        var state = AcResponseParser.Parse(0xA0, body);

        Assert.NotNull(state);
        Assert.True(state!.PowerOn);
    }

    [Fact]
    public void ParseA0_target_temperature_uses_different_encoding()
    {
        // A0 encoding: ((body[0] & 0x3E) >> 1) - 4 + 16
        // For temp=24: value = 24 - 16 + 4 = 12; 12 << 1 = 24 = 0x18
        // body[0] = power(0x01) | 0x18 = 0x19
        var body = new byte[20];
        body[0] = 0x19; // power=1, temp_bits = 0x18 = (12 << 1)
        body[1] = (byte)(2 << 5); // mode = Cool(2)
        body[2] = 102; // fan speed auto
        // All other bytes zero
        var state = AcResponseParser.Parse(0xA0, body);

        Assert.NotNull(state);
        // ((0x18 >> 1)) - 4 + 16 = 12 - 4 + 16 = 24.0
        Assert.Equal(24.0f, state!.TargetTemperature);
    }

    [Fact]
    public void ParseA0_target_temperature_half_degree()
    {
        // half-degree: body[0] & 0x40 > 0 → +0.5
        // For temp=24.5: value bits = 12 → (12 << 1) | half-flag(0x40) | power
        var body = new byte[20];
        body[0] = (byte)(0x19 | 0x40); // power=1, temp_bits=0x18, half=0x40
        body[1] = (byte)(2 << 5);      // mode = Cool
        body[2] = 102;
        var state = AcResponseParser.Parse(0xA0, body);

        Assert.NotNull(state);
        Assert.Equal(24.5f, state!.TargetTemperature);
    }

    [Fact]
    public void ParseA0_mode_heat()
    {
        // mode = (body[1] & 0xE0) >> 5 = 4 = Heat
        var body = new byte[20];
        body[0] = 0x01; // power on
        body[1] = (byte)(4 << 5); // Heat
        body[2] = 102;
        var state = AcResponseParser.Parse(0xA0, body);

        Assert.NotNull(state);
        Assert.Equal(OperationMode.Heat, state!.Mode);
    }

    [Fact]
    public void ParseA0_fan_speed_encoding_same_as_C0()
    {
        var body = new byte[20];
        body[0] = 0x00;
        body[1] = (byte)(1 << 5);
        body[2] = 80; // High
        var state = AcResponseParser.Parse(0xA0, body);

        Assert.NotNull(state);
        Assert.Equal(FanSpeed.High, state!.FanSpeed);
    }

    // ── Test 4: A1 body parsing ──────────────────────────────────────────

    [Fact]
    public void ParseA1_indoor_temperature_parsed_from_body12()
    {
        // indoor_temp at body[12] (Python body[13])
        // integer=98 → (98-50)/2 = 24.0
        var body = new byte[20];
        body[12] = 98;
        body[13] = 98; // outdoor
        var state = AcResponseParser.Parse(0xA1, body);

        Assert.NotNull(state);
        Assert.Equal(24.0f, state!.IndoorTemperature);
    }

    [Fact]
    public void ParseA1_outdoor_temperature_parsed_from_body13()
    {
        // outdoor_temp at body[13] (Python body[14])
        // integer=103 → (103-50)/2 = 26.5
        var body = new byte[20];
        body[12] = 98;  // indoor
        body[13] = 103; // outdoor
        var state = AcResponseParser.Parse(0xA1, body);

        Assert.NotNull(state);
        Assert.Equal(26.5f, state!.OutdoorTemperature);
    }

    [Fact]
    public void ParseA1_indoor_humidity_from_body16()
    {
        // humidity at body[16] (Python body[17])
        var body = new byte[20];
        body[12] = 98;
        body[13] = 98;
        body[16] = 65; // 65% humidity
        var state = AcResponseParser.Parse(0xA1, body);

        Assert.NotNull(state);
        Assert.Equal(65, state!.IndoorHumidity);
    }

    [Fact]
    public void ParseA1_zero_humidity_remains_zero()
    {
        // Python: body[17] != 0 else None → C# uses 0 for "no data"
        var body = new byte[20];
        body[12] = 98;
        body[13] = 98;
        body[16] = 0; // no humidity
        var state = AcResponseParser.Parse(0xA1, body);

        Assert.NotNull(state);
        Assert.Equal(0, state!.IndoorHumidity);
    }

    [Fact]
    public void ParseA1_indoor_temperature_with_decimal()
    {
        // decimal body[17] (Python body[18]) if body.Length > 19
        // indoor decimal = decimal & 0x0F = 5 → 24.0 + 5*0.1 = 24.5
        var body = new byte[20];
        body[12] = 98;
        body[13] = 98;
        body[17] = 0x05; // decimal low nibble for indoor = 5
        var state = AcResponseParser.Parse(0xA1, body);

        Assert.NotNull(state);
        Assert.Equal(24.5f, state!.IndoorTemperature, precision: 1);
    }

    [Fact]
    public void ParseA1_outdoor_temperature_with_decimal()
    {
        // outdoor decimal = decimal >> 4 = 3 → 24.0 + 3*0.1 = 24.3
        var body = new byte[20];
        body[12] = 98;
        body[13] = 98;
        body[17] = 0x30; // decimal high nibble for outdoor = 3
        var state = AcResponseParser.Parse(0xA1, body);

        Assert.NotNull(state);
        Assert.Equal(24.3f, state!.OutdoorTemperature, precision: 1);
    }

    // ── Test 5: parse_temperature edge cases ────────────────────────────

    [Fact]
    public void ParseC0_indoor_temperature_0xFF_integer_returns_zero()
    {
        // integer=0xFF → None in Python → 0 in C#
        var body = new byte[20];
        body[0] = 0x01; // power on
        body[1] = (byte)((2 << 5) | 8); // mode=Cool, temp bits
        body[2] = 102;
        body[10] = 0xFF; // invalid indoor temp
        body[11] = 98;   // valid outdoor temp
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(0.0f, state!.IndoorTemperature);
    }

    [Fact]
    public void ParseC0_outdoor_temperature_0xFF_integer_returns_zero()
    {
        var body = new byte[20];
        body[0] = 0x01;
        body[1] = (byte)((2 << 5) | 8);
        body[2] = 102;
        body[10] = 98;   // valid indoor
        body[11] = 0xFF; // invalid outdoor
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(0.0f, state!.OutdoorTemperature);
    }

    [Fact]
    public void ParseTemperature_negative_temp_with_decimal_subtracts()
    {
        // integer=40=(40-50)/2=-5.0 (negative); decimal=3 → int(-5.0) - 3*0.1 = -5 - 0.3 = -5.3
        // We test via C0 indoor temp
        var body = new byte[20];
        body[0] = 0x00;
        body[1] = (byte)(1 << 5);
        body[2] = 102;
        body[10] = 40;   // integer: (40-50)/2 = -5.0
        body[11] = 98;
        body[14] = 0x03; // indoor decimal low nibble = 3
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(-5.3f, state!.IndoorTemperature, precision: 1);
    }

    [Fact]
    public void ParseTemperature_positive_temp_with_decimal_adds()
    {
        // integer=98=(98-50)/2=24.0 (positive); decimal=7 → int(24.0) + 7*0.1 = 24.7
        var body = new byte[20];
        body[0] = 0x00;
        body[1] = (byte)(1 << 5);
        body[2] = 102;
        body[10] = 98;
        body[11] = 98;
        body[14] = 0x07; // indoor decimal low nibble = 7
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(24.7f, state!.IndoorTemperature, precision: 1);
    }

    [Fact]
    public void ParseTemperature_no_decimal_when_body_too_short_for_decimal_byte()
    {
        // body.Length <= 19 → decimal=0 → no decimal part added
        // indoor=98=(98-50)/2=24.0; without decimal byte it stays exactly 24.0
        var body = new byte[15]; // shorter than 20, no decimal byte (index 14 needed)
        body[0] = 0x00;
        body[1] = (byte)(1 << 5);
        body[2] = 102;
        body[10] = 98;
        body[11] = 98;
        var state = AcResponseParser.Parse(0xC0, body);

        Assert.NotNull(state);
        Assert.Equal(24.0f, state!.IndoorTemperature);
    }

    // ── Test 6: Unknown body type returns null ───────────────────────────

    [Fact]
    public void Parse_unknown_body_type_returns_null()
    {
        var body = new byte[20];
        var state = AcResponseParser.Parse(0xB0, body);
        Assert.Null(state);
    }

    [Fact]
    public void Parse_body_type_0x41_returns_null()
    {
        // 0x41 = query body type, not a response type
        var body = new byte[20];
        var state = AcResponseParser.Parse(0x41, body);
        Assert.Null(state);
    }

    // ── Test 7: Too-short body returns null ──────────────────────────────

    [Fact]
    public void ParseC0_too_short_body_returns_null()
    {
        // C0 requires at least 12 bytes (indices 0..11 needed)
        var body = new byte[11]; // too short
        var state = AcResponseParser.Parse(0xC0, body);
        Assert.Null(state);
    }

    [Fact]
    public void ParseA0_too_short_body_returns_null()
    {
        var body = new byte[11]; // too short
        var state = AcResponseParser.Parse(0xA0, body);
        Assert.Null(state);
    }

    [Fact]
    public void ParseA1_too_short_body_returns_null()
    {
        // A1 requires at least 14 bytes (indices 0..13 needed)
        var body = new byte[13]; // too short
        var state = AcResponseParser.Parse(0xA1, body);
        Assert.Null(state);
    }

    [Fact]
    public void ParseC0_minimum_valid_length_returns_state()
    {
        var body = new byte[12]; // exactly minimum for C0
        var state = AcResponseParser.Parse(0xC0, body);
        Assert.NotNull(state);
    }

    [Fact]
    public void ParseA1_minimum_valid_length_returns_state()
    {
        var body = new byte[14]; // exactly minimum for A1
        var state = AcResponseParser.Parse(0xA1, body);
        Assert.NotNull(state);
    }

    // ── Helpers ──────────────────────────────────────────────────────────

    private static ReadOnlySpan<byte> ParseHex(string hex)
    {
        var tokens = hex.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var bytes = new byte[tokens.Length];
        for (int i = 0; i < tokens.Length; i++)
            bytes[i] = Convert.ToByte(tokens[i], 16);
        return bytes;
    }

    /// <summary>
    /// Builds a 20-byte C0 body with the given field values.
    /// Index mapping: body[0]=power+flags, body[1]=mode+temp, body[2]=fan,
    /// body[6]=swing, body[7]=boost, body[8]=eco, body[9]=sleep,
    /// body[10]=indoor_int, body[11]=outdoor_int, body[14]=decimal(0)
    /// </summary>
    private static byte[] BuildC0Body(bool powerOn, int mode, int tempBase, bool tempHalf,
        int fanSpeed, byte swingByte, bool boostBit8, bool ecoBit9, bool sleepBit10,
        byte indoorInt, byte outdoorInt)
    {
        var body = new byte[20];
        // body[0]: power
        body[0] = powerOn ? (byte)0x01 : (byte)0x00;
        // body[1]: mode (bits 7-5) + temp (bits 3-0) + half (bit 4)
        body[1] = (byte)((mode << 5) | (tempBase & 0x0F) | (tempHalf ? 0x10 : 0));
        // body[2]: fan speed
        body[2] = (byte)(fanSpeed & 0x7F);
        // body[6]: swing
        body[6] = swingByte;
        // body[7]: boost bit5 (Python body[8])
        if (boostBit8) body[7] |= 0x20;
        // body[8]: eco bit4 (Python body[9])
        if (ecoBit9) body[8] |= 0x10;
        // body[9]: sleep bit0 (Python body[10])
        if (sleepBit10) body[9] |= 0x01;
        // body[10]: indoor integer
        body[10] = indoorInt;
        // body[11]: outdoor integer
        body[11] = outdoorInt;
        // body[14]: decimal = 0 (no decimal)
        body[14] = 0x00;
        return body;
    }

    private static byte[] BuildC0BodyWithDecimal(byte indoorInt, byte outdoorInt, byte decimalByte)
    {
        var body = new byte[20];
        body[0] = 0x01;
        body[1] = (byte)((2 << 5) | 8); // mode=Cool, temp=24
        body[2] = 102;
        body[10] = indoorInt;
        body[11] = outdoorInt;
        body[14] = decimalByte; // index 14 (Python body[15]) when body.Length > 19
        return body;
    }

    private static byte[] BuildA0Body(bool powerOn, int mode, byte tempEncoded, int fanSpeed,
        byte swingByte, bool boostBit8, bool ecoBit9, bool sleepBit10)
    {
        var body = new byte[20];
        // A0: body[0] = power(bit0) | tempBits(bits 1-5) | half(bit6)
        body[0] = (byte)((powerOn ? 0x01 : 0x00) | (tempEncoded & 0x7E));
        // body[1]: mode in bits 7-5
        body[1] = (byte)(mode << 5);
        // body[2]: fan speed
        body[2] = (byte)(fanSpeed & 0x7F);
        // body[6]: swing
        body[6] = swingByte;
        // body[7]: boost
        if (boostBit8) body[7] |= 0x20;
        // body[8]: eco
        if (ecoBit9) body[8] |= 0x10;
        // body[9]: sleep
        if (sleepBit10) body[9] |= 0x01;
        return body;
    }
}
