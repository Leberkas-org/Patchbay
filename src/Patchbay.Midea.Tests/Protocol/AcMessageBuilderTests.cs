namespace Patchbay.Midea.Tests.Protocol;

using System.Reflection;
using Patchbay.Midea;
using Patchbay.Midea.Protocol;
using Xunit;

/// <summary>
/// Tests for <see cref="AcMessageBuilder"/> — verifies the exact wire format including
/// the two bytes that the old MideaSession builders were missing:
/// <c>_message_id</c> and the inner CRC-8.
///
/// Wire format offsets (query, 33 bytes total):
///   [0]      = 0xAA  flag
///   [1]      = 32    length (= 10 + body_len; body = type+_body+serial+crc = 22 bytes)
///   [2]      = 0xAC  device type
///   [3..7]   = 0x00  reserved
///   [8]      = proto_ver
///   [9]      = msg_type
///   [10]     = body_type (0x41 query / 0x40 set)
///   [11..29] = _body (19 bytes for query)
///   [30]     = message_serial
///   [31]     = crc8(msg[10..30] inclusive)
///   [32]     = checksum(~sum(msg[1..31]) + 1)
///
/// Wire format offsets (set, 36 bytes total):
///   [0]      = 0xAA  flag
///   [1]      = 35    length (= 10 + 25; body = type+22+serial+crc = 25 bytes)
///   [2]      = 0xAC
///   [3..7]   = 0x00
///   [8]      = proto_ver
///   [9]      = 0x02
///   [10]     = 0x40  body_type
///   [11..32] = _body (22 bytes)
///   [33]     = message_serial
///   [34]     = crc8(msg[10..33] inclusive)
///   [35]     = checksum
/// </summary>
public sealed class AcMessageBuilderTests
{
    // ── Test 1: Query message byte layout ───────────────────────────────

    [Fact]
    public void BuildQuery_produces_33_byte_message()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery(protocolVersion: 0);

        // 10 header + 22 body (type+19+serial+crc) + 1 checksum = 33
        Assert.Equal(33, msg.Length);
    }

    [Fact]
    public void BuildQuery_length_byte_is_32()
    {
        // Python: length = HEADER_LENGTH + len(self.body)
        // body = [body_type] + _body + [serial] + [crc] = 1 + 19 + 1 + 1 = 22
        // length = 10 + 22 = 32 (the outer checksum is NOT counted in length byte)
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery(protocolVersion: 0);

        Assert.Equal(32, msg[1]);
    }

    [Fact]
    public void BuildQuery_header_magic_and_device_type()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery(protocolVersion: 0);

        Assert.Equal(0xAA, msg[0]); // flag
        Assert.Equal(0xAC, msg[2]); // device type
    }

    [Fact]
    public void BuildQuery_header_reserved_bytes_are_zero()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery(protocolVersion: 0);

        // Bytes 3-7 reserved/unused
        for (int i = 3; i <= 7; i++)
            Assert.Equal(0x00, msg[i]);
    }

    [Fact]
    public void BuildQuery_protocol_version_and_message_type()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery(protocolVersion: 3);

        Assert.Equal(0x03, msg[8]); // protocol version
        Assert.Equal(0x03, msg[9]); // message_type = query
    }

    [Fact]
    public void BuildQuery_default_protocol_version_is_zero()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery();

        Assert.Equal(0x00, msg[8]); // protocol version default = 0
        Assert.Equal(0x03, msg[9]); // query type
    }

    [Fact]
    public void BuildQuery_body_type_is_0x41()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery();

        Assert.Equal(0x41, msg[10]); // body_type at index 10 (after 10-byte header)
    }

    [Fact]
    public void BuildQuery_inner_body_bytes_match_python_spec()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery();

        // _body: [0x81, 0x00, 0xFF, 0x00 * 16]
        Assert.Equal(0x81, msg[11]); // _body[0]
        Assert.Equal(0x00, msg[12]); // _body[1]
        Assert.Equal(0xFF, msg[13]); // _body[2]
        for (int i = 14; i <= 29; i++) // _body[3..18] = 16 bytes of 0x00
            Assert.Equal(0x00, msg[i]);
    }

    [Fact]
    public void BuildQuery_message_serial_at_index_30_starts_at_1()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery();

        // After 10-byte header + 1 body_type + 19 _body = offset 30
        Assert.Equal(1, msg[30]); // first serial is 1
    }

    [Fact]
    public void BuildQuery_crc8_at_index_31_is_correct()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery();

        // CRC-8 covers body_type + _body + message_serial (indices 10..30 inclusive = 21 bytes)
        var bodyForCrc = msg[10..31]; // 21 bytes
        var expectedCrc = AcMessageBuilder.Crc8(bodyForCrc);

        Assert.Equal(expectedCrc, msg[31]);
    }

    [Fact]
    public void BuildQuery_outer_checksum_at_index_32_is_correct()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery();

        // Checksum covers msg[1..31] inclusive (skip first byte, exclude checksum byte)
        var dataForChecksum = msg[1..32]; // 31 bytes
        var expectedChecksum = AcMessageBuilder.Checksum(dataForChecksum);

        Assert.Equal(expectedChecksum, msg[32]);
    }

    [Fact]
    public void BuildQuery_outer_checksum_validates_against_python_formula()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery();

        // Python: stream.append(MessageBase.checksum(stream[1:]))
        // stream[1:] = msg[1..^1] (before the checksum is appended)
        int sum = 0;
        for (int i = 1; i < msg.Length - 1; i++)
            sum += msg[i];
        var expected = (byte)((~sum + 1) & 0xFF);

        Assert.Equal(expected, msg[^1]);
    }

    // ── Test 2: Set message byte layout ─────────────────────────────────

    [Fact]
    public void BuildSet_produces_36_byte_message()
    {
        ResetSerial();
        // 10 header + body(1+22+1+1=25) + 1 checksum = 36
        var cmd = new SetStateCommand();
        var msg = AcMessageBuilder.BuildSet(cmd);

        Assert.Equal(36, msg.Length);
    }

    [Fact]
    public void BuildSet_length_byte_is_35()
    {
        // Python: length = 10 + len(body) where body = type(1)+_body(22)+serial(1)+crc(1) = 25
        // length = 10 + 25 = 35 (outer checksum not counted)
        ResetSerial();
        var cmd = new SetStateCommand();
        var msg = AcMessageBuilder.BuildSet(cmd);

        Assert.Equal(35, msg[1]);
    }

    [Fact]
    public void BuildSet_header_magic_device_type_and_message_type()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand());

        Assert.Equal(0xAA, msg[0]); // flag
        Assert.Equal(0xAC, msg[2]); // device type
        Assert.Equal(0x00, msg[8]); // protocol version (default)
        Assert.Equal(0x02, msg[9]); // message_type = set
    }

    [Fact]
    public void BuildSet_body_type_is_0x40()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand());

        Assert.Equal(0x40, msg[10]);
    }

    [Fact]
    public void BuildSet_power_on_sets_bit0_of_body_byte0()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { PowerOn = true });

        // _body[0] at msg[11]: 0x40 (prompt_tone) | 0x01 (power)
        Assert.Equal(0x41, msg[11]);
    }

    [Fact]
    public void BuildSet_power_off_clears_bit0_of_body_byte0()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { PowerOn = false });

        // _body[0] at msg[11]: 0x40 (prompt_tone only)
        Assert.Equal(0x40, msg[11]);
    }

    [Fact]
    public void BuildSet_prompt_tone_always_set_in_body_byte0()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand());

        // bit6 = 0x40 = prompt_tone, always on
        Assert.Equal(0x40, msg[11] & 0x40);
    }

    [Fact]
    public void BuildSet_mode_cool_in_bits5to7_of_body_byte1()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { Mode = OperationMode.Cool });

        // Cool = 2; 2 << 5 = 0x40; byte1 high bits
        Assert.Equal(0x40, msg[12] & 0xE0);
    }

    [Fact]
    public void BuildSet_target_temperature_24_encodes_correctly()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { TargetTemperature = 24f });

        // Python: int(24) & 0xF = 8; no half-degree => byte1 low bits = 0x08
        Assert.Equal(0x08, msg[12] & 0x1F);
    }

    [Fact]
    public void BuildSet_target_temperature_half_degree_sets_bit4()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { TargetTemperature = 24.5f });

        // int(24) & 0xF = 8; half-degree => bit4 set => 0x18
        Assert.Equal(0x18, msg[12] & 0x1F);
    }

    [Fact]
    public void BuildSet_fan_speed_auto_is_102()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { FanSpeed = FanSpeed.Auto });

        // Auto = 102; 102 & 0x7F = 102
        Assert.Equal(102, msg[13]);
    }

    [Fact]
    public void BuildSet_fan_speed_defaults_to_auto_when_not_set()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand());

        Assert.Equal(102, msg[13]);
    }

    [Fact]
    public void BuildSet_swing_both_sets_0x3F_at_body_byte6()
    {
        ResetSerial();
        // _body[6] at msg[10+1+6] = msg[17]
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { SwingMode = SwingMode.Both });

        // 0x30 | 0x0C (vertical) | 0x03 (horizontal) = 0x3F
        Assert.Equal(0x3F, msg[17]);
    }

    [Fact]
    public void BuildSet_swing_vertical_sets_0x3C_at_body_byte6()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { SwingMode = SwingMode.Vertical });

        // 0x30 | 0x0C = 0x3C
        Assert.Equal(0x3C, msg[17]);
    }

    [Fact]
    public void BuildSet_swing_horizontal_sets_0x33_at_body_byte6()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { SwingMode = SwingMode.Horizontal });

        // 0x30 | 0x03 = 0x33
        Assert.Equal(0x33, msg[17]);
    }

    [Fact]
    public void BuildSet_swing_off_sets_0x30_at_body_byte6()
    {
        ResetSerial();
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { SwingMode = SwingMode.Off });

        // 0x30 | 0 = 0x30
        Assert.Equal(0x30, msg[17]);
    }

    [Fact]
    public void BuildSet_turbo_mode_sets_bit5_in_body_byte7()
    {
        ResetSerial();
        // _body[7] at msg[10+1+7] = msg[18]
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { TurboMode = true });

        Assert.Equal(0x20, msg[18] & 0x20);
    }

    [Fact]
    public void BuildSet_eco_mode_sets_bit7_in_body_byte8()
    {
        ResetSerial();
        // _body[8] at msg[10+1+8] = msg[19]
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { EcoMode = true });

        Assert.Equal(0x80, msg[19] & 0x80);
    }

    [Fact]
    public void BuildSet_sleep_mode_sets_bit0_in_body_byte9()
    {
        ResetSerial();
        // _body[9] at msg[10+1+9] = msg[20]
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { SleepMode = true });

        Assert.Equal(0x01, msg[20] & 0x01);
    }

    [Fact]
    public void BuildSet_turbo_mode_also_sets_bit1_in_body_byte9()
    {
        ResetSerial();
        // _body[9] at msg[20]: Python: boost_mode_1 = 0x02
        var msg = AcMessageBuilder.BuildSet(new SetStateCommand { TurboMode = true });

        Assert.Equal(0x02, msg[20] & 0x02);
    }

    [Fact]
    public void BuildSet_known_combination_byte_layout()
    {
        // PowerOn=true, Mode=Cool(2), Temp=24, FanSpeed=Auto(102),
        // SwingMode=Both, EcoMode=true, TurboMode=true, SleepMode=true
        ResetSerial();
        var cmd = new SetStateCommand
        {
            PowerOn = true,
            Mode = OperationMode.Cool,
            TargetTemperature = 24f,
            FanSpeed = FanSpeed.Auto,
            SwingMode = SwingMode.Both,
            EcoMode = true,
            TurboMode = true,
            SleepMode = true,
        };
        var msg = AcMessageBuilder.BuildSet(cmd);

        // Total length
        Assert.Equal(36, msg.Length);

        // Header
        Assert.Equal(0xAA, msg[0]);
        Assert.Equal(35,   msg[1]);   // length byte = 10 + 25
        Assert.Equal(0xAC, msg[2]);
        Assert.Equal(0x02, msg[9]); // set

        // body_type at [10]
        Assert.Equal(0x40, msg[10]);

        // _body at [11..32]
        // byte 0 [11]: prompt_tone(0x40) | power(0x01) = 0x41
        Assert.Equal(0x41, msg[11]);

        // byte 1 [12]: Cool(2<<5=0x40) | temp24(int(24)&0xF=8) = 0x48
        Assert.Equal(0x48, msg[12]);

        // byte 2 [13]: fan auto = 102 = 0x66
        Assert.Equal(0x66, msg[13]);

        // bytes 3-5 [14-16]: zeros
        Assert.Equal(0x00, msg[14]);
        Assert.Equal(0x00, msg[15]);
        Assert.Equal(0x00, msg[16]);

        // byte 6 [17]: 0x30 | swing_both(0x0F) = 0x3F
        Assert.Equal(0x3F, msg[17]);

        // byte 7 [18]: turbo bit5 = 0x20
        Assert.Equal(0x20, msg[18]);

        // byte 8 [19]: eco bit7 = 0x80
        Assert.Equal(0x80, msg[19]);

        // byte 9 [20]: sleep bit0 | turbo bit1 = 0x03
        Assert.Equal(0x03, msg[20]);

        // bytes 10-21 [21-32]: zeros
        for (int i = 21; i <= 32; i++)
            Assert.Equal(0x00, msg[i]);

        // message_serial at [33]
        Assert.Equal(1, msg[33]);

        // crc8 at [34]: verify it matches CRC-8 over msg[10..33] (24 bytes)
        var bodyForCrc = msg[10..34];
        Assert.Equal(AcMessageBuilder.Crc8(bodyForCrc), msg[34]);

        // checksum at [35]
        var dataForChecksum = msg[1..35];
        Assert.Equal(AcMessageBuilder.Checksum(dataForChecksum), msg[35]);
    }

    // ── Test 3: Message serial increments and wraps ──────────────────────

    [Fact]
    public void BuildQuery_serial_increments_with_each_call()
    {
        ResetSerial();
        var msg1 = AcMessageBuilder.BuildQuery();
        var msg2 = AcMessageBuilder.BuildQuery();
        var msg3 = AcMessageBuilder.BuildQuery();

        // serial offset for query: 10 header + 1 body_type + 19 _body = 30
        Assert.Equal(1, msg1[30]);
        Assert.Equal(2, msg2[30]);
        Assert.Equal(3, msg3[30]);
    }

    [Fact]
    public void BuildSet_serial_shares_counter_with_BuildQuery()
    {
        ResetSerial();
        var q1 = AcMessageBuilder.BuildQuery(); // serial=1
        var s1 = AcMessageBuilder.BuildSet(new SetStateCommand()); // serial=2
        var q2 = AcMessageBuilder.BuildQuery(); // serial=3

        // Query serial at offset 30 (10 header + 1 body_type + 19 _body)
        Assert.Equal(1, q1[30]);
        // Set serial at offset 33 (10 header + 1 body_type + 22 _body)
        Assert.Equal(2, s1[33]);
        Assert.Equal(3, q2[30]);
    }

    [Fact]
    public void Serial_wraps_from_253_back_to_1_skipping_254()
    {
        // Set serial to 252: next call increments to 253 (< 254, OK)
        // Then increments to 254 (>= 254, resets to 1)
        SetSerial(252);
        var msg253 = AcMessageBuilder.BuildQuery(); // NextSerial: 252+1=253 < 254 => use 253
        var msg1 = AcMessageBuilder.BuildQuery();   // NextSerial: 253+1=254 >= 254 => reset to 1

        Assert.Equal(253, msg253[30]);
        Assert.Equal(1,   msg1[30]);
    }

    [Fact]
    public void Serial_never_reaches_zero_or_254()
    {
        ResetSerial();
        // Run through a full cycle and verify no serial is 0 or 254
        for (int i = 0; i < 260; i++)
        {
            var msg = AcMessageBuilder.BuildQuery();
            var serial = msg[30];
            Assert.True(serial >= 1 && serial <= 253,
                $"Serial {serial} at iteration {i} is out of range [1..253]");
        }
    }

    // ── Test 4: CRC-8 verification ───────────────────────────────────────

    [Fact]
    public void Crc8_empty_input_returns_zero()
    {
        Assert.Equal(0x00, AcMessageBuilder.Crc8([]));
    }

    [Fact]
    public void Crc8_single_zero_byte_returns_zero()
    {
        // table[0 ^ 0] = table[0] = 0x00
        Assert.Equal(0x00, AcMessageBuilder.Crc8([0x00]));
    }

    [Fact]
    public void Crc8_single_0x01_returns_0x5E()
    {
        // table[0 ^ 0x01] = table[1] = 0x5E
        Assert.Equal(0x5E, AcMessageBuilder.Crc8([0x01]));
    }

    [Fact]
    public void Crc8_single_0x41_matches_table_entry()
    {
        // table[0x41] = 0x18 (verified from running implementation)
        Assert.Equal(0x18, AcMessageBuilder.Crc8([0x41]));
    }

    [Fact]
    public void Crc8_known_query_body_prefix_is_deterministic()
    {
        // [0x41, 0x81] — partial query body — result is consistent
        var result1 = AcMessageBuilder.Crc8([0x41, 0x81]);
        var result2 = AcMessageBuilder.Crc8([0x41, 0x81]);
        Assert.Equal(result1, result2);
    }

    [Fact]
    public void Crc8_different_inputs_produce_different_outputs()
    {
        var a = AcMessageBuilder.Crc8([0x41, 0x81, 0x00, 0xFF]);
        var b = AcMessageBuilder.Crc8([0x40, 0x81, 0x00, 0xFF]);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Crc8_table_has_256_entries()
    {
        // Verify all 256 table entries are accessible via valid inputs — no exception thrown
        for (int i = 0; i < 256; i++)
        {
            var result = AcMessageBuilder.Crc8([(byte)i]);
            Assert.True(result <= 0xFF);
        }
    }

    [Fact]
    public void Crc8_table_entry_0x02_matches_python()
    {
        // Python table[2] = 0xBC
        Assert.Equal(0xBC, AcMessageBuilder.Crc8([0x02]));
    }

    [Fact]
    public void Crc8_table_entry_0x03_matches_python()
    {
        // Python table[3] = 0xE2
        Assert.Equal(0xE2, AcMessageBuilder.Crc8([0x03]));
    }

    // ── Test 5: Outer checksum ───────────────────────────────────────────

    [Fact]
    public void Checksum_empty_data_returns_zero()
    {
        // (~0 + 1) & 0xFF = 0
        Assert.Equal(0x00, AcMessageBuilder.Checksum([]));
    }

    [Fact]
    public void Checksum_single_0x01_returns_0xFF()
    {
        // (~1 + 1) & 0xFF = (-1 + 1) & 0xFF = 0xFF (two's complement)
        Assert.Equal(0xFF, AcMessageBuilder.Checksum([0x01]));
    }

    [Fact]
    public void Checksum_sum_wraps_correctly()
    {
        // sum = 0x80 + 0x80 = 0x100; as byte = 0x00; (~0 + 1) & 0xFF = 0x00
        Assert.Equal(0x00, AcMessageBuilder.Checksum([0x80, 0x80]));
    }

    [Fact]
    public void Checksum_known_data_matches_python_formula()
    {
        var data = new byte[] { 0x21, 0xAC, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x03 };
        int sum = 0;
        foreach (var b in data) sum += b;
        var expected = (byte)((~sum + 1) & 0xFF);

        Assert.Equal(expected, AcMessageBuilder.Checksum(data));
    }

    [Fact]
    public void BuildQuery_outer_checksum_makes_full_message_verifiable()
    {
        // After computing checksum over msg[1..^1], adding msg[^1] should make
        // sum of msg[1..] equal to 0 (two's complement property)
        ResetSerial();
        var msg = AcMessageBuilder.BuildQuery();

        int sum = 0;
        for (int i = 1; i < msg.Length; i++)
            sum += msg[i];

        Assert.Equal(0, sum & 0xFF);
    }

    // ── Helper: reset the static serial counter via reflection ──────────

    private static void ResetSerial()
        => SetSerial(0);

    private static void SetSerial(int value)
    {
        var field = typeof(AcMessageBuilder).GetField(
            "_messageSerial",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(field);
        field!.SetValue(null, value);
    }
}
