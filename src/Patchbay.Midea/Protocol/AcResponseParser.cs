namespace Patchbay.Midea.Protocol;

/// <summary>
/// Parses AC device response bodies into <see cref="DeviceState"/>.
///
/// Ported from Python midea-local XC0MessageBody, XA0MessageBody, XA1MessageBody.
///
/// Indexing convention: the <paramref name="body"/> parameter has the body_type byte
/// already stripped. Python body[N] == C# body[N-1].
/// </summary>
internal static class AcResponseParser
{
    // Minimum body lengths required to safely read all mandatory fields.
    // C0/A0: need body[11] (outdoor temp integer) → min 12 bytes
    // A1: need body[13] (outdoor temp integer) → min 14 bytes
    private const int MinC0A0BodyLength = 12;
    private const int MinA1BodyLength   = 14;

    // Python: TEMP_DECIMAL_MIN_BODY_LENGTH = 20 (body including body_type byte)
    // In our convention (body_type stripped) the decimal byte is at index 14 (C0/A0)
    // or index 17 (A1), and is present only when body.Length > 19.
    private const int DecimalMinBodyLength = 20;

    /// <summary>
    /// Parses a response body into a <see cref="DeviceState"/>.
    /// </summary>
    /// <param name="bodyType">The body_type byte (0xC0, 0xA0, or 0xA1).</param>
    /// <param name="body">Body bytes with body_type already stripped.</param>
    /// <returns>Parsed state, or <c>null</c> for unknown/unsupported body types or too-short bodies.</returns>
    public static DeviceState? Parse(byte bodyType, ReadOnlySpan<byte> body)
    {
        return bodyType switch
        {
            0xC0 when body.Length >= MinC0A0BodyLength => ParseC0(body),
            0xA0 when body.Length >= MinC0A0BodyLength => ParseA0(body),
            0xA1 when body.Length >= MinA1BodyLength   => ParseA1(body),
            _ => null
        };
    }

    // ── XC0MessageBody ───────────────────────────────────────────────────

    private static DeviceState ParseC0(ReadOnlySpan<byte> body)
    {
        // Decimal byte: body[14] (Python body[15]), present only when body.Length > 19
        byte @decimal = body.Length >= DecimalMinBodyLength ? body[14] : (byte)0;

        return new DeviceState
        {
            // Python body[1] → body[0]
            PowerOn           = (body[0] & 0x01) != 0,
            // Python body[2] → body[1]
            Mode              = (OperationMode)((body[1] & 0xE0) >> 5),
            TargetTemperature = (body[1] & 0x0F) + 16f + ((body[1] & 0x10) != 0 ? 0.5f : 0f),
            // Python body[3] → body[2]
            FanSpeed          = (FanSpeed)(body[2] & 0x7F),
            // Python body[7] → body[6]: swing_vertical = bit3-2 set, swing_horizontal = bit1-0 set
            SwingMode         = BuildSwingMode(body[6]),
            // Python body[8] & 0x20 || body[10] & 0x02 → body[7] & 0x20 || body[9] & 0x02
            TurboMode         = (body[7] & 0x20) != 0 || (body.Length > 9 && (body[9] & 0x02) != 0),
            // Python body[9] & 0x10 → body[8] & 0x10
            EcoMode           = (body[8] & 0x10) != 0,
            // Python body[10] & 0x01 → body[9] & 0x01
            SleepMode         = (body[9] & 0x01) != 0,
            // Python body[11] → body[10]; decimal low nibble
            IndoorTemperature  = ParseTemperature(body[10], (byte)(@decimal & 0x0F)),
            // Python body[12] → body[11]; decimal high nibble
            OutdoorTemperature = ParseTemperature(body[11], (byte)(@decimal >> 4)),
        };
    }

    // ── XA0MessageBody ───────────────────────────────────────────────────

    private static DeviceState ParseA0(ReadOnlySpan<byte> body)
    {
        // Decimal byte: body[14] (Python body[15]), present only when body.Length > 19
        byte @decimal = body.Length >= DecimalMinBodyLength ? body[14] : (byte)0;

        return new DeviceState
        {
            // Python body[1] & 0x01 → body[0] & 0x01
            PowerOn           = (body[0] & 0x01) != 0,
            // A0 different target_temp encoding: ((body[0] & 0x3E) >> 1) - 4 + 16.0 + half
            // Python: ((body[1] & 0x3E) >> 1) - 4 + 16.0 + (0.5 if body[1] & 0x40 > 0 else 0)
            TargetTemperature = ((body[0] & 0x3E) >> 1) - 4 + 16f + ((body[0] & 0x40) != 0 ? 0.5f : 0f),
            // Python body[2] → body[1]
            Mode              = (OperationMode)((body[1] & 0xE0) >> 5),
            // Python body[3] → body[2]
            FanSpeed          = (FanSpeed)(body[2] & 0x7F),
            // Python body[7] → body[6]
            SwingMode         = BuildSwingMode(body[6]),
            // Python body[8] & 0x20 || body[10] & 0x02 → body[7] & 0x20 || body[9] & 0x02
            TurboMode         = (body[7] & 0x20) != 0 || (body.Length > 9 && (body[9] & 0x02) != 0),
            // Python body[9] & 0x10 → body[8] & 0x10
            EcoMode           = (body[8] & 0x10) != 0,
            // Python body[10] & 0x01 → body[9] & 0x01
            SleepMode         = (body[9] & 0x01) != 0,
            // Python XA0MessageBody has no temperature fields; we parse at C0 offsets pragmatically
            IndoorTemperature  = ParseTemperature(body[10], (byte)(@decimal & 0x0F)),
            OutdoorTemperature = ParseTemperature(body[11], (byte)(@decimal >> 4)),
        };
    }

    // ── XA1MessageBody ───────────────────────────────────────────────────

    private static DeviceState ParseA1(ReadOnlySpan<byte> body)
    {
        // Decimal byte: body[17] (Python body[18]), present only when body.Length > 19
        byte @decimal = body.Length >= DecimalMinBodyLength ? body[17] : (byte)0;

        return new DeviceState
        {
            // Python body[13] → body[12]
            IndoorTemperature  = ParseTemperature(body[12], (byte)(@decimal & 0x0F)),
            // Python body[14] → body[13]
            OutdoorTemperature = ParseTemperature(body[13], (byte)(@decimal >> 4)),
            // Python body[17] → body[16]; 0 means no data
            IndoorHumidity     = body.Length > 16 ? body[16] : (byte)0,
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    /// <summary>
    /// Constructs a <see cref="SwingMode"/> from the raw swing byte.
    /// Vertical flag: bits 3-2 (mask 0x0C); Horizontal flag: bits 1-0 (mask 0x03).
    /// </summary>
    private static SwingMode BuildSwingMode(byte swingByte)
    {
        bool vert  = (swingByte & 0x0C) != 0;
        bool horiz = (swingByte & 0x03) != 0;
        return (vert, horiz) switch
        {
            (true,  true)  => SwingMode.Both,
            (true,  false) => SwingMode.Vertical,
            (false, true)  => SwingMode.Horizontal,
            _              => SwingMode.Off,
        };
    }

    /// <summary>
    /// Parses a temperature from an integer byte and a decimal nibble (0–9).
    /// Ported from Python XMessageBody.parse_temperature.
    /// Returns 0.0f when integer == 0xFF (no data / MAX_BYTE_VALUE).
    /// </summary>
    private static float ParseTemperature(byte integer, byte decimalNibble)
    {
        if (integer == 0xFF) return 0f;

        float tempInteger = (integer - 50) / 2f;
        if (decimalNibble == 0) return tempInteger;

        // Python: if temp_integer < 0 → int(temp_integer) - decimal * 0.1
        //         else                → int(temp_integer) + decimal * 0.1
        float decimalPart = decimalNibble * 0.1f;
        if (tempInteger < 0)
            return (int)tempInteger - decimalPart;
        return (int)tempInteger + decimalPart;
    }
}
