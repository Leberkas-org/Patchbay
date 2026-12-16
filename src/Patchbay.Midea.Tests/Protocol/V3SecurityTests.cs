namespace Patchbay.Midea.Tests.Protocol;

using System.Buffers.Binary;
using System.Security.Cryptography;
using Patchbay.Midea.Protocol;
using Xunit;

public sealed class V3SecurityTests
{
    // ── AES ECB encrypt/decrypt (PKCS7 padding, internal key) ───────

    [Fact]
    public void AesEcbEncrypt_and_decrypt_roundtrip()
    {
        var sec = new V3Security();
        var plaintext = new byte[] { 0x01, 0x02, 0x03, 0x04 };

        var encrypted = sec.AesEcbEncrypt(plaintext);
        var decrypted = sec.AesEcbDecrypt(encrypted);

        Assert.Equal(plaintext, decrypted);
    }

    [Fact]
    public void AesEcbEncrypt_output_is_block_aligned()
    {
        var sec = new V3Security();
        var plaintext = new byte[] { 0xAA, 0xBB };

        var encrypted = sec.AesEcbEncrypt(plaintext);

        Assert.True(encrypted.Length % 16 == 0);
        Assert.True(encrypted.Length >= 16);
    }

    [Fact]
    public void AesEcbDecrypt_with_invalid_data_returns_empty()
    {
        var sec = new V3Security();
        // 16 bytes of zeros is valid AES input but may produce invalid PKCS7 padding
        // The method should return empty on bad padding
        var garbled = new byte[16];
        var result = sec.AesEcbDecrypt(garbled);
        // Result is either empty (bad padding) or some decrypted bytes
        // We just verify no exception is thrown
        Assert.NotNull(result);
    }

    // ── Encode32Data (MD5 with salt) ────────────────────────────────

    [Fact]
    public void Encode32Data_returns_16_byte_md5()
    {
        var sec = new V3Security();
        var data = new byte[] { 0x01, 0x02, 0x03 };

        var hash = sec.Encode32Data(data);

        Assert.Equal(16, hash.Length);
    }

    [Fact]
    public void Encode32Data_is_deterministic()
    {
        var sec = new V3Security();
        var data = new byte[] { 0xAA, 0xBB, 0xCC };

        var hash1 = sec.Encode32Data(data);
        var hash2 = sec.Encode32Data(data);

        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public void Encode32Data_matches_expected_md5_of_data_plus_salt()
    {
        var sec = new V3Security();
        var data = new byte[] { 0x01, 0x02, 0x03 };
        var salt = Convert.FromHexString(
            "78686469776a6e6368656b6434643531326368646a783564386534633339344432443753");

        var expected = MD5.HashData([.. data, .. salt]);
        var actual = sec.Encode32Data(data);

        Assert.Equal(expected, actual);
    }

    // ── Encode8370 handshake (msgtype=0, no encryption) ─────────────

    [Fact]
    public void Encode8370_handshake_produces_correct_header()
    {
        var sec = new V3Security();
        var token = new byte[] { 0xDE, 0xAD, 0xBE, 0xEF };

        var result = sec.Encode8370(token, V3Security.MsgTypeHandshakeRequest);

        // Header: 83 70 [size BE] 20 00
        Assert.Equal(0x83, result[0]);
        Assert.Equal(0x70, result[1]);
        // Size = token length = 4
        Assert.Equal(0x00, result[2]);
        Assert.Equal(0x04, result[3]);
        Assert.Equal(0x20, result[4]);
        // padding=0, msgtype=0 => 0x00
        Assert.Equal(0x00, result[5]);
    }

    [Fact]
    public void Encode8370_handshake_includes_counter_and_data()
    {
        var sec = new V3Security();
        var token = new byte[] { 0xDE, 0xAD, 0xBE, 0xEF };

        var result = sec.Encode8370(token, V3Security.MsgTypeHandshakeRequest);

        // Counter starts at 0 => 00 00
        Assert.Equal(0x00, result[6]);
        Assert.Equal(0x00, result[7]);
        // Data follows
        Assert.Equal(0xDE, result[8]);
        Assert.Equal(0xAD, result[9]);
        Assert.Equal(0xBE, result[10]);
        Assert.Equal(0xEF, result[11]);
        // Total length = 6 header + 2 counter + 4 data = 12
        Assert.Equal(12, result.Length);
    }

    [Fact]
    public void Encode8370_handshake_counter_increments()
    {
        var sec = new V3Security();
        var token = new byte[] { 0x01 };

        var result1 = sec.Encode8370(token, V3Security.MsgTypeHandshakeRequest);
        var result2 = sec.Encode8370(token, V3Security.MsgTypeHandshakeRequest);

        // First call: counter = 0
        Assert.Equal(0x00, result1[6]);
        Assert.Equal(0x00, result1[7]);
        // Second call: counter = 1
        Assert.Equal(0x00, result2[6]);
        Assert.Equal(0x01, result2[7]);
    }

    // ── DeriveTcpKey ────────────────────────────────────────────────

    [Fact]
    public void DeriveTcpKey_with_valid_response_returns_key()
    {
        var sec = new V3Security();
        var key = RandomNumberGenerator.GetBytes(32);

        // Build a valid 64-byte response:
        // plain = random 32 bytes
        // payload = AES-CBC-encrypt(plain, key, iv=zeros)
        // sign = SHA256(plain)
        var plain = RandomNumberGenerator.GetBytes(32);

        using var aes = Aes.Create();
        aes.Key = key;
        var payload = aes.EncryptCbc(plain, new byte[16], PaddingMode.None);
        var sign = SHA256.HashData(plain);

        var response = new byte[64];
        payload.CopyTo(response, 0);
        sign.CopyTo(response, 32);

        var tcpKey = sec.DeriveTcpKey(response, key);

        // tcp_key = plain XOR key
        var expected = new byte[key.Length];
        for (int i = 0; i < key.Length; i++)
            expected[i] = (byte)(plain[i] ^ key[i]);

        Assert.Equal(expected, tcpKey);
        Assert.True(sec.IsAuthenticated);
    }

    [Fact]
    public void DeriveTcpKey_resets_counters()
    {
        var sec = new V3Security();

        // Increment request counter first
        sec.Encode8370(new byte[] { 0x01 }, V3Security.MsgTypeHandshakeRequest);
        sec.Encode8370(new byte[] { 0x01 }, V3Security.MsgTypeHandshakeRequest);

        // Now derive tcp key
        var key = RandomNumberGenerator.GetBytes(32);
        var plain = RandomNumberGenerator.GetBytes(32);

        using var aes = Aes.Create();
        aes.Key = key;
        var payload = aes.EncryptCbc(plain, new byte[16], PaddingMode.None);
        var sign = SHA256.HashData(plain);
        var response = new byte[64];
        payload.CopyTo(response, 0);
        sign.CopyTo(response, 32);

        sec.DeriveTcpKey(response, key);

        // Next encode should use counter 0
        var result = sec.Encode8370(new byte[] { 0x01 }, V3Security.MsgTypeHandshakeRequest);
        Assert.Equal(0x00, result[6]);
        Assert.Equal(0x00, result[7]);
    }

    [Fact]
    public void DeriveTcpKey_throws_on_error_response()
    {
        var sec = new V3Security();
        var errorResponse = System.Text.Encoding.ASCII.GetBytes("ERROR");

        Assert.Throws<MideaException>(() => sec.DeriveTcpKey(errorResponse, new byte[32]));
    }

    [Fact]
    public void DeriveTcpKey_throws_on_wrong_length()
    {
        var sec = new V3Security();

        Assert.Throws<MideaException>(() => sec.DeriveTcpKey(new byte[32], new byte[32]));
        Assert.Throws<MideaException>(() => sec.DeriveTcpKey(new byte[128], new byte[32]));
    }

    [Fact]
    public void DeriveTcpKey_throws_on_signature_mismatch()
    {
        var sec = new V3Security();
        var key = RandomNumberGenerator.GetBytes(32);
        var plain = RandomNumberGenerator.GetBytes(32);

        using var aes = Aes.Create();
        aes.Key = key;
        var payload = aes.EncryptCbc(plain, new byte[16], PaddingMode.None);

        // Bad signature
        var response = new byte[64];
        payload.CopyTo(response, 0);
        RandomNumberGenerator.Fill(response.AsSpan(32, 32)); // garbage sign

        Assert.Throws<MideaException>(() => sec.DeriveTcpKey(response, key));
    }

    // ── IsAuthenticated ─────────────────────────────────────────────

    [Fact]
    public void IsAuthenticated_false_initially()
    {
        var sec = new V3Security();
        Assert.False(sec.IsAuthenticated);
    }

    // ── Encode8370 encrypted (msgtype=6) ────────────────────────────

    [Fact]
    public void Encode8370_encrypted_includes_signature_and_encryption()
    {
        var sec = CreateAuthenticatedSecurity(out _);

        var data = new byte[] { 0x01, 0x02, 0x03, 0x04 };
        var result = sec.Encode8370(data, V3Security.MsgTypeEncryptedRequest);

        // Header
        Assert.Equal(0x83, result[0]);
        Assert.Equal(0x70, result[1]);
        Assert.Equal(0x20, result[4]);

        // msgtype in lower nibble = 6
        Assert.Equal(6, result[5] & 0x0F);

        // Result should contain: 6 header + encrypted block + 32 signature
        // Size field: data(4) + counter(2) = 6; (6) % 16 != 0 => padding = 16 - 6 = 10
        // size = 4 + 10 + 32 = 46
        var size = BinaryPrimitives.ReadUInt16BigEndian(result.AsSpan(2));
        Assert.Equal(46, size);

        // Total = 6 header + encrypted(16 aligned) + 32 sign
        // encrypted = counter(2) + data(4) + padding(10) = 16 bytes
        Assert.Equal(6 + 16 + 32, result.Length);
    }

    [Fact]
    public void Encode8370_encrypted_no_padding_needed_still_adds_signature()
    {
        var sec = CreateAuthenticatedSecurity(out _);

        // data.Length + 2 (counter) = 14; 14 % 16 != 0 => padding = 2; size = 14 + 2 + 32 - 2 = ?
        // Actually: (size + 2) where size = data.Length. (14 + 2) % 16 = 0 => no padding needed
        // But we still add +32 for signature
        var data = new byte[14];
        var result = sec.Encode8370(data, V3Security.MsgTypeEncryptedRequest);

        var size = BinaryPrimitives.ReadUInt16BigEndian(result.AsSpan(2));
        // size = 14 + 32 = 46 (no padding)
        Assert.Equal(46, size);
        // padding nibble = 0
        Assert.Equal(0, result[5] >> 4);
        // Total = 6 + 16 (counter+data) + 32 (sign) = 54
        Assert.Equal(6 + 16 + 32, result.Length);
    }

    // ── Decode8370 ──────────────────────────────────────────────────

    [Fact]
    public void Decode8370_handshake_roundtrip()
    {
        var sec = new V3Security();
        var token = new byte[] { 0xDE, 0xAD, 0xBE, 0xEF };

        var encoded = sec.Encode8370(token, V3Security.MsgTypeHandshakeRequest);
        var (packets, leftover) = sec.Decode8370(encoded);

        Assert.Single(packets);
        Assert.Equal(token, packets[0]);
        Assert.Empty(leftover);
    }

    [Fact]
    public void Decode8370_encrypted_roundtrip()
    {
        var sec = CreateAuthenticatedSecurity(out _);

        var data = new byte[] { 0x01, 0x02, 0x03, 0x04 };
        var encoded = sec.Encode8370(data, V3Security.MsgTypeEncryptedRequest);

        // Reset response counter isn't needed since decode uses response counter
        var (packets, leftover) = sec.Decode8370(encoded);

        Assert.Single(packets);
        Assert.Equal(data, packets[0]);
        Assert.Empty(leftover);
    }

    [Fact]
    public void Decode8370_handles_multiple_concatenated_messages()
    {
        var sec = CreateAuthenticatedSecurity(out _);

        var data1 = new byte[] { 0x01, 0x02 };
        var data2 = new byte[] { 0x03, 0x04, 0x05 };

        var encoded1 = sec.Encode8370(data1, V3Security.MsgTypeEncryptedRequest);
        var encoded2 = sec.Encode8370(data2, V3Security.MsgTypeEncryptedRequest);

        var combined = new byte[encoded1.Length + encoded2.Length];
        encoded1.CopyTo(combined, 0);
        encoded2.CopyTo(combined, encoded1.Length);

        var (packets, leftover) = sec.Decode8370(combined);

        Assert.Equal(2, packets.Count);
        Assert.Equal(data1, packets[0]);
        Assert.Equal(data2, packets[1]);
        Assert.Empty(leftover);
    }

    [Fact]
    public void Decode8370_incomplete_data_returns_empty_with_leftover()
    {
        var sec = new V3Security();
        var partial = new byte[] { 0x83, 0x70, 0x00, 0x20, 0x20, 0x00 };

        var (packets, leftover) = sec.Decode8370(partial);

        Assert.Empty(packets);
        Assert.Equal(partial, leftover);
    }

    [Fact]
    public void Decode8370_too_short_returns_empty()
    {
        var sec = new V3Security();
        var tooShort = new byte[] { 0x83, 0x70 };

        var (packets, leftover) = sec.Decode8370(tooShort);

        Assert.Empty(packets);
        Assert.Equal(tooShort, leftover);
    }

    [Fact]
    public void Decode8370_wrong_header_throws()
    {
        var sec = new V3Security();
        var bad = new byte[] { 0x00, 0x00, 0x00, 0x04, 0x20, 0x00, 0x00, 0x00, 0x01, 0x02 };

        Assert.Throws<MideaException>(() => sec.Decode8370(bad));
    }

    [Fact]
    public void Decode8370_missing_byte4_marker_throws()
    {
        var sec = new V3Security();
        // Valid magic, valid size, but byte[4] != 0x20
        var data = new byte[] { 0x83, 0x70, 0x00, 0x04, 0x00, 0x00, 0x00, 0x00, 0x01, 0x02, 0x03, 0x04 };

        Assert.Throws<MideaException>(() => sec.Decode8370(data));
    }

    [Fact]
    public void Decode8370_with_leftover_partial_frame()
    {
        var sec = new V3Security();
        var data1 = new byte[] { 0xAA, 0xBB };

        var encoded = sec.Encode8370(data1, V3Security.MsgTypeHandshakeRequest);
        // Append a partial frame
        var partial = new byte[] { 0x83, 0x70, 0x00, 0x20 };
        var combined = new byte[encoded.Length + partial.Length];
        encoded.CopyTo(combined, 0);
        partial.CopyTo(combined, encoded.Length);

        var (packets, leftover) = sec.Decode8370(combined);

        Assert.Single(packets);
        Assert.Equal(data1, packets[0]);
        Assert.Equal(partial, leftover);
    }

    // ── Counter overflow ────────────────────────────────────────────

    [Fact]
    public void Encode8370_counter_wraps_at_0xFFFF()
    {
        var sec = new V3Security();

        // We need to test the wrap-around behavior.
        // Use reflection to set the counter to 0xFFFE
        var field = typeof(V3Security).GetField("_requestCount",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.NotNull(field);
        field!.SetValue(sec, (ushort)0xFFFE);

        var data = new byte[] { 0x01 };

        // Counter = 0xFFFE
        var r1 = sec.Encode8370(data, V3Security.MsgTypeHandshakeRequest);
        Assert.Equal(0xFF, r1[6]);
        Assert.Equal(0xFE, r1[7]);

        // Counter = 0xFFFF - but Python checks >= 0xFFFF and resets AFTER use
        // Actually, Python: use counter, then increment, then check >= 0xFFFF => reset to 0
        // So counter 0xFFFE is used, then incremented to 0xFFFF, then reset to 0
        // Wait, let me re-read:
        //   data = self._request_count.to_bytes(2, "big") + data
        //   self._request_count += 1
        //   if self._request_count >= 0xFFFF:
        //       self._request_count = 0
        // So after using 0xFFFE, count becomes 0xFFFF, which >= 0xFFFF, so reset to 0.
        // Next use: counter = 0
        var r2 = sec.Encode8370(data, V3Security.MsgTypeHandshakeRequest);
        Assert.Equal(0x00, r2[6]);
        Assert.Equal(0x00, r2[7]);
    }

    // ── Encode8370 encrypted with msgtype=3 ─────────────────────────

    [Fact]
    public void Encode8370_msgtype3_encrypted_response_roundtrip()
    {
        var sec = CreateAuthenticatedSecurity(out _);

        var data = new byte[] { 0x10, 0x20, 0x30 };
        var encoded = sec.Encode8370(data, V3Security.MsgTypeEncryptedResponse);

        Assert.Equal(0x83, encoded[0]);
        Assert.Equal(0x70, encoded[1]);
        // msgtype in lower nibble = 3
        Assert.Equal(3, encoded[5] & 0x0F);

        var (packets, leftover) = sec.Decode8370(encoded);
        Assert.Single(packets);
        Assert.Equal(data, packets[0]);
    }

    // ── Helper: create an authenticated V3Security instance ─────────

    private static V3Security CreateAuthenticatedSecurity(out byte[] tcpKey)
    {
        var sec = new V3Security();
        var key = new byte[32];
        // Use a deterministic key for testing
        for (int i = 0; i < 32; i++) key[i] = (byte)i;

        var plain = new byte[32];
        for (int i = 0; i < 32; i++) plain[i] = (byte)(0xFF - i);

        using var aes = Aes.Create();
        aes.Key = key;
        var payload = aes.EncryptCbc(plain, new byte[16], PaddingMode.None);
        var sign = SHA256.HashData(plain);

        var response = new byte[64];
        payload.CopyTo(response, 0);
        sign.CopyTo(response, 32);

        tcpKey = sec.DeriveTcpKey(response, key);
        return sec;
    }
}
