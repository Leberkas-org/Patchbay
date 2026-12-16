namespace Patchbay.Midea.Protocol;

/// <summary>
/// Builds 0xAA application-layer messages for Midea AC devices.
/// Ported from midea-local's <c>MessageACBase</c>, <c>MessageQuery</c>, and
/// <c>MessageGeneralSet</c>. Includes the two bytes that the old MideaSession
/// builders were missing:
/// <list type="bullet">
/// <item><description><c>_message_id</c> — a per-class incrementing serial (1–253, wraps at 254)</description></item>
/// <item><description>CRC-8 (polynomial 0x854) over the full body bytes</description></item>
/// </list>
/// Wire format:
/// <code>
/// [AA][len][AC][00 00 00 00 00][proto_ver][msg_type]  ← 10-byte header
/// [body_type][_body...][message_serial][crc8]          ← body
/// [checksum]                                           ← outer ~sum+1
/// </code>
/// </summary>
internal static class AcMessageBuilder
{
    // CLASS-LEVEL counter shared across all AC message types (mirrors Python's
    // MessageACBase._message_serial class variable).
    private static int _messageSerial;

    private const byte DeviceTypeAc = 0xAC;
    private const int HeaderLength = 10;
    private const int MaxMsgSerialNum = 254;

    // ── Public API ──────────────────────────────────────────────────────

    /// <summary>
    /// Build a query (0x03) message requesting the AC's current state.
    /// body_type=0x41, 19-byte _body starting with 0x81, 0x00, 0xFF.
    /// </summary>
    /// <param name="protocolVersion">Device protocol version byte (default 0).</param>
    public static byte[] BuildQuery(int protocolVersion = 0)
    {
        var messageId = NextSerial();
        const byte bodyType = 0x41;

        var innerBody = new byte[19];
        innerBody[0] = 0x81;
        // innerBody[1] = 0x00 (already zero)
        innerBody[2] = 0xFF;
        // innerBody[3..18] = 0x00 (already zero)

        return BuildMessage(
            messageType: 0x03,
            bodyType: bodyType,
            innerBody: innerBody,
            messageId: messageId,
            protocolVersion: (byte)protocolVersion);
    }

    /// <summary>
    /// Build a general-set (0x02) message applying the fields in <paramref name="cmd"/>.
    /// body_type=0x40, 22-byte _body.
    /// </summary>
    /// <param name="cmd">Command with nullable fields; unset fields use safe defaults.</param>
    /// <param name="protocolVersion">Device protocol version byte (default 0).</param>
    public static byte[] BuildSet(SetStateCommand cmd, int protocolVersion = 0)
    {
        var messageId = NextSerial();
        const byte bodyType = 0x40;

        var innerBody = BuildSetInnerBody(cmd);

        return BuildMessage(
            messageType: 0x02,
            bodyType: bodyType,
            innerBody: innerBody,
            messageId: messageId,
            protocolVersion: (byte)protocolVersion);
    }

    // ── Internal helpers exposed as internal for tests ──────────────────

    /// <summary>
    /// Compute the outer checksum: <c>(~sum(data) + 1) &amp; 0xFF</c>.
    /// Applied over <c>message[1..^1]</c> (skip first byte, exclude the checksum slot).
    /// </summary>
    internal static byte Checksum(ReadOnlySpan<byte> data)
    {
        byte sum = 0;
        foreach (var b in data) sum += b;
        return (byte)((~sum + 1) & 0xFF);
    }

    /// <summary>
    /// Compute CRC-8 using the Midea polynomial-0x854 table.
    /// </summary>
    internal static byte Crc8(ReadOnlySpan<byte> data)
    {
        byte crc = 0;
        foreach (var b in data)
            crc = Crc8Table[crc ^ b];
        return crc;
    }

    // ── Private helpers ─────────────────────────────────────────────────

    private static int NextSerial()
    {
        _messageSerial++;
        if (_messageSerial >= MaxMsgSerialNum)
            _messageSerial = 1;
        return _messageSerial;
    }

    private static byte[] BuildMessage(
        byte messageType,
        byte bodyType,
        byte[] innerBody,
        int messageId,
        byte protocolVersion)
    {
        // body = [body_type] + _body + [message_id] + [crc8(body_so_far)]
        var bodyBeforeCrc = new byte[1 + innerBody.Length + 1];
        bodyBeforeCrc[0] = bodyType;
        innerBody.CopyTo(bodyBeforeCrc, 1);
        bodyBeforeCrc[^1] = (byte)messageId;
        var crc = Crc8(bodyBeforeCrc);

        var body = new byte[bodyBeforeCrc.Length + 1];
        bodyBeforeCrc.CopyTo(body, 0);
        body[^1] = crc;

        // header = [AA][length][AC][00 00 00 00 00][proto_ver][msg_type]
        var totalLength = (byte)(HeaderLength + body.Length);
        var header = new byte[HeaderLength];
        header[0] = 0xAA;
        header[1] = totalLength;
        header[2] = DeviceTypeAc;
        // header[3..7] = 0x00 (already zero)
        header[8] = protocolVersion;
        header[9] = messageType;

        // message = header + body + [checksum]
        var messageWithoutChecksum = new byte[header.Length + body.Length];
        header.CopyTo(messageWithoutChecksum, 0);
        body.CopyTo(messageWithoutChecksum, header.Length);

        var checksum = Checksum(messageWithoutChecksum.AsSpan(1));

        var message = new byte[messageWithoutChecksum.Length + 1];
        messageWithoutChecksum.CopyTo(message, 0);
        message[^1] = checksum;

        return message;
    }

    private static byte[] BuildSetInnerBody(SetStateCommand cmd)
    {
        // 22 bytes matching Python's MessageGeneralSet._body
        var body = new byte[22];

        // Byte 0: prompt_tone (0x40 always on) | power (bit0)
        byte b0 = 0x40; // prompt_tone
        if (cmd.PowerOn == true) b0 |= 0x01;
        body[0] = b0;

        // Byte 1: mode (bits 5-7) | target_temp (bits 0-4, bit4=half-degree)
        byte b1 = 0;
        if (cmd.Mode.HasValue)
            b1 |= (byte)((byte)cmd.Mode.Value << 5);
        if (cmd.TargetTemperature.HasValue)
        {
            var temp = cmd.TargetTemperature.Value;
            // Python: (int(temp) & 0xF) — same result as (temp-16)&0xF for 16..31
            b1 |= (byte)((int)temp & 0x0F);
            // Python: round(temp * 2) % 2 != 0
            if ((int)Math.Round(temp * 2) % 2 != 0)
                b1 |= 0x10;
        }
        body[1] = b1;

        // Byte 2: fan_speed & 0x7F (auto = 102 default matches Python)
        body[2] = cmd.FanSpeed.HasValue
            ? (byte)((byte)cmd.FanSpeed.Value & 0x7F)
            : (byte)((byte)FanSpeed.Auto & 0x7F);

        // Bytes 3-5: 0x00 (already zero)

        // Byte 6: 0x30 | swing_vertical(0x0C) | swing_horizontal(0x03)
        {
            byte swing = 0x30;
            if (cmd.SwingMode.HasValue)
            {
                var mode = cmd.SwingMode.Value;
                // Vertical flag when mode is Vertical or Both
                if (mode == SwingMode.Vertical || mode == SwingMode.Both)
                    swing |= 0x0C;
                // Horizontal flag when mode is Horizontal or Both
                if (mode == SwingMode.Horizontal || mode == SwingMode.Both)
                    swing |= 0x03;
            }
            body[6] = swing;
        }

        // Byte 7: boost_mode/turbo (bit5)
        if (cmd.TurboMode == true) body[7] |= 0x20;

        // Byte 8: eco_mode (bit7); smart_eye/dry/aux_heating not exposed in SetStateCommand
        if (cmd.EcoMode == true) body[8] |= 0x80;

        // Byte 9: sleep_mode (bit0), boost_mode_1 (bit1); temp_fahrenheit not exposed
        if (cmd.SleepMode == true) body[9] |= 0x01;
        if (cmd.TurboMode == true) body[9] |= 0x02;

        // Bytes 10-15: 0x00 (already zero)
        // Byte 16: natural_wind — not exposed, stays 0x00
        // Bytes 17-19: 0x00 (already zero)
        // Byte 20: frost_protect — not exposed, stays 0x00
        // Byte 21: comfort_mode — not exposed, stays 0x00

        return body;
    }

    // ── CRC-8 table (polynomial 0x854, Midea variant) ──────────────────

    private static readonly byte[] Crc8Table =
    [
        0x00, 0x5E, 0xBC, 0xE2, 0x61, 0x3F, 0xDD, 0x83,
        0xC2, 0x9C, 0x7E, 0x20, 0xA3, 0xFD, 0x1F, 0x41,
        0x9D, 0xC3, 0x21, 0x7F, 0xFC, 0xA2, 0x40, 0x1E,
        0x5F, 0x01, 0xE3, 0xBD, 0x3E, 0x60, 0x82, 0xDC,
        0x23, 0x7D, 0x9F, 0xC1, 0x42, 0x1C, 0xFE, 0xA0,
        0xE1, 0xBF, 0x5D, 0x03, 0x80, 0xDE, 0x3C, 0x62,
        0xBE, 0xE0, 0x02, 0x5C, 0xDF, 0x81, 0x63, 0x3D,
        0x7C, 0x22, 0xC0, 0x9E, 0x1D, 0x43, 0xA1, 0xFF,
        0x46, 0x18, 0xFA, 0xA4, 0x27, 0x79, 0x9B, 0xC5,
        0x84, 0xDA, 0x38, 0x66, 0xE5, 0xBB, 0x59, 0x07,
        0xDB, 0x85, 0x67, 0x39, 0xBA, 0xE4, 0x06, 0x58,
        0x19, 0x47, 0xA5, 0xFB, 0x78, 0x26, 0xC4, 0x9A,
        0x65, 0x3B, 0xD9, 0x87, 0x04, 0x5A, 0xB8, 0xE6,
        0xA7, 0xF9, 0x1B, 0x45, 0xC6, 0x98, 0x7A, 0x24,
        0xF8, 0xA6, 0x44, 0x1A, 0x99, 0xC7, 0x25, 0x7B,
        0x3A, 0x64, 0x86, 0xD8, 0x5B, 0x05, 0xE7, 0xB9,
        0x8C, 0xD2, 0x30, 0x6E, 0xED, 0xB3, 0x51, 0x0F,
        0x4E, 0x10, 0xF2, 0xAC, 0x2F, 0x71, 0x93, 0xCD,
        0x11, 0x4F, 0xAD, 0xF3, 0x70, 0x2E, 0xCC, 0x92,
        0xD3, 0x8D, 0x6F, 0x31, 0xB2, 0xEC, 0x0E, 0x50,
        0xAF, 0xF1, 0x13, 0x4D, 0xCE, 0x90, 0x72, 0x2C,
        0x6D, 0x33, 0xD1, 0x8F, 0x0C, 0x52, 0xB0, 0xEE,
        0x32, 0x6C, 0x8E, 0xD0, 0x53, 0x0D, 0xEF, 0xB1,
        0xF0, 0xAE, 0x4C, 0x12, 0x91, 0xCF, 0x2D, 0x73,
        0xCA, 0x94, 0x76, 0x28, 0xAB, 0xF5, 0x17, 0x49,
        0x08, 0x56, 0xB4, 0xEA, 0x69, 0x37, 0xD5, 0x8B,
        0x57, 0x09, 0xEB, 0xB5, 0x36, 0x68, 0x8A, 0xD4,
        0x95, 0xCB, 0x29, 0x77, 0xF4, 0xAA, 0x48, 0x16,
        0xE9, 0xB7, 0x55, 0x0B, 0x88, 0xD6, 0x34, 0x6A,
        0x2B, 0x75, 0x97, 0xC9, 0x4A, 0x14, 0xF6, 0xA8,
        0x74, 0x2A, 0xC8, 0x96, 0x15, 0x4B, 0xA9, 0xF7,
        0xB6, 0xE8, 0x0A, 0x54, 0xD7, 0x89, 0x6B, 0x35,
    ];
}
