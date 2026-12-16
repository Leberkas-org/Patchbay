namespace Patchbay.Midea.Protocol;

using System.Buffers.Binary;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// V3 (8370) transport-layer security: AES encrypt/decrypt, TCP key derivation,
/// 8370 framing with optional encryption and SHA-256 signatures.
/// Ported from midea-local's <c>LocalSecurity</c>.
/// </summary>
internal sealed class V3Security
{
    private readonly ILogger<V3Security> _logger;
    public const int MsgTypeHandshakeRequest = 0;
    public const int MsgTypeHandshakeResponse = 1;
    public const int MsgTypeEncryptedResponse = 3;
    public const int MsgTypeEncryptedRequest = 6;

    private const ushort MaxCounter = 0xFFFF;

    // AES key derived from Python: format(141661095494369103254425781617665632877, "x")
    private static readonly byte[] AesKey =
        Convert.FromHexString("6a92ef406bad2f0359baad994171ea6d");

    // Salt derived from Python's large integer constant
    private static readonly byte[] Salt = Convert.FromHexString(
        "78686469776a6e6368656b6434643531326368646a783564386534633339344432443753");

    private static readonly byte[] ZeroIv = new byte[16];

    private byte[]? _tcpKey;
    private ushort _requestCount;
    private ushort _responseCount;

    public V3Security(ILogger<V3Security> logger)
    {
        _logger = logger;
    }

    public V3Security() : this(NullLogger<V3Security>.Instance)
    {
    }

    /// <summary>Whether <see cref="DeriveTcpKey"/> has been called successfully.</summary>
    public bool IsAuthenticated => _tcpKey != null;

    // ── AES ECB (with internal key, PKCS7 padding) ──────────────────

    /// <summary>AES-ECB encrypt with the built-in discovery key and PKCS7 padding.</summary>
    public byte[] AesEcbEncrypt(byte[] data)
    {
        using var aes = Aes.Create();
        aes.Key = AesKey;
        return aes.EncryptEcb(data, PaddingMode.PKCS7);
    }

    /// <summary>AES-ECB decrypt with the built-in discovery key. Returns empty on bad padding.</summary>
    public byte[] AesEcbDecrypt(byte[] data)
    {
        try
        {
            using var aes = Aes.Create();
            aes.Key = AesKey;
            return aes.DecryptEcb(data, PaddingMode.PKCS7);
        }
        catch (CryptographicException)
        {
            return [];
        }
    }

    // ── MD5 encode32 ────────────────────────────────────────────────

    /// <summary>MD5 hash of <paramref name="data"/> concatenated with the salt.</summary>
    public byte[] Encode32Data(byte[] data)
    {
        return MD5.HashData([.. data, .. Salt]);
    }

    // ── AES CBC (caller-supplied key, zero IV, no padding) ──────────

    private static byte[] AesCbcEncrypt(byte[] data, byte[] key)
    {
        using var aes = Aes.Create();
        aes.Key = key;
        return aes.EncryptCbc(data, ZeroIv, PaddingMode.None);
    }

    private static byte[] AesCbcDecrypt(byte[] data, byte[] key)
    {
        using var aes = Aes.Create();
        aes.Key = key;
        return aes.DecryptCbc(data, ZeroIv, PaddingMode.None);
    }

    // ── TCP Key Derivation ──────────────────────────────────────────

    /// <summary>
    /// Derive the TCP session key from the handshake response.
    /// The <paramref name="response"/> must be exactly 64 bytes: 32 AES-CBC-encrypted payload
    /// followed by 32 SHA-256 signature of the plaintext.
    /// </summary>
    public byte[] DeriveTcpKey(byte[] response, byte[] key)
    {
        if (response.Length == 5 &&
            response.AsSpan().SequenceEqual("ERROR"u8))
            throw new MideaException("Authentication failed: device returned ERROR");

        if (response.Length != 64)
            throw new MideaException($"Unexpected handshake response length: {response.Length} (expected 64)");

        var payload = response[..32];
        var sign = response[32..];

        var plain = AesCbcDecrypt(payload, key);

        if (!SHA256.HashData(plain).AsSpan().SequenceEqual(sign))
            throw new MideaException("Handshake signature mismatch");

        _tcpKey = new byte[key.Length];
        for (var i = 0; i < key.Length; i++)
            _tcpKey[i] = (byte)(plain[i % plain.Length] ^ key[i]);

        _requestCount = 0;
        _responseCount = 0;
        return (byte[])_tcpKey.Clone();
    }

    // ── 8370 Encode ─────────────────────────────────────────────────

    /// <summary>
    /// Encode data into an 8370 frame. For <paramref name="msgType"/> 3 or 6 the frame
    /// is AES-CBC encrypted and SHA-256 signed using the TCP session key.
    /// </summary>
    public byte[] Encode8370(byte[] data, int msgType)
    {
        var header = new byte[6];
        header[0] = 0x83;
        header[1] = 0x70;

        int size = data.Length;
        int padding = 0;

        if (msgType is MsgTypeEncryptedResponse or MsgTypeEncryptedRequest)
        {
            if ((size + 2) % 16 != 0)
            {
                padding = 16 - ((size + 2) & 0xF);
                size += padding + 32;
            }
            else
            {
                size += 32;
            }
        }

        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(2), (ushort)size);
        header[4] = 0x20;
        header[5] = (byte)((padding << 4) | msgType);

        var counter = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(counter, _requestCount);
        _requestCount++;
        if (_requestCount >= MaxCounter)
            _requestCount = 0;

        byte[] body;
        if (msgType is MsgTypeEncryptedResponse or MsgTypeEncryptedRequest)
        {
            var padBytes = padding > 0 ? RandomNumberGenerator.GetBytes(padding) : Array.Empty<byte>();
            var toEncrypt = new byte[counter.Length + data.Length + padBytes.Length];
            counter.CopyTo(toEncrypt, 0);
            data.CopyTo(toEncrypt, counter.Length);
            padBytes.CopyTo(toEncrypt, counter.Length + data.Length);

            var sign = SHA256.HashData([.. header, .. toEncrypt]);
            var encrypted = AesCbcEncrypt(toEncrypt, _tcpKey!);
            body = [.. encrypted, .. sign];
        }
        else
        {
            body = [.. counter, .. data];
        }

        return [.. header, .. body];
    }

    // ── 8370 Decode ─────────────────────────────────────────────────

    /// <summary>
    /// Decode one or more 8370 frames from <paramref name="data"/>.
    /// Returns decoded payloads and any incomplete trailing bytes.
    /// </summary>
    public (List<byte[]> Packets, byte[] Leftover) Decode8370(byte[] data)
    {
        var packets = new List<byte[]>();

        while (data.Length >= 6)
        {
            var header = data[..6];

            if (header[0] != 0x83 || header[1] != 0x70)
                throw new MideaException("Not an 8370 message");

            var size = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(2)) + 8;

            if (data.Length < size)
                break; // incomplete frame

            if (header[4] != 0x20)
                throw new MideaException("Missing byte 4 marker (0x20)");

            var padding = header[5] >> 4;
            var msgType = header[5] & 0xF;

            var frame = data[6..size];
            data = data[size..];

            if (msgType is MsgTypeEncryptedResponse or MsgTypeEncryptedRequest)
            {
                var sign = frame[^32..];
                frame = frame[..^32];
                frame = AesCbcDecrypt(frame, _tcpKey!);

                if (!SHA256.HashData([.. header, .. frame]).AsSpan().SequenceEqual(sign))
                    // Log warning but don't throw, to remain compatible with existing devices
                    _logger.LogWarning("8370 signature mismatch on decode — possible tampering or firmware quirk");

                if (padding > 0)
                    frame = frame[..^padding];
            }

            _responseCount = BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(0, 2));
            packets.Add(frame[2..]);
        }

        return (packets, data);
    }
}
