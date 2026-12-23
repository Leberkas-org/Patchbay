using System.Buffers.Binary;
using Patchbay.E3dc.Connection;
using Patchbay.E3dc.Protocol;
using Patchbay.E3dc.Tags;
using Patchbay.Testing;

namespace Patchbay.E3dc.Tests;

/// <summary>
/// The device side of RSCP on top of a <see cref="FakeDevice"/>: decrypts what the client sends and encrypts answers
/// with the same key. Every accepted connection starts a fresh cipher, like a real E3DC.
/// </summary>
internal sealed class SimulatedE3dc(string rscpKey = SimulatedE3dc.Key)
{
    public const string Key = "secret-rscp-key";
    public const string User = "user@example.com";
    public const string Password = "pass";

    private readonly Queue<RscpFrame> _received = new();
    private RscpCrypt _crypt = new(rscpKey);
    private RscpFrameReader _reader = null!;

    public FakeDevice Device { get; } = new();

    public E3dcConnectionOptions Options(ConnectionOptions connection) => new()
    {
        User = User,
        Password = Password,
        RscpKey = Key,
        Connection = connection with { Transport = Device.Transport }
    };

    /// <summary>Accepts the next connection with a fresh cipher.</summary>
    public void Accept()
    {
        _crypt = new RscpCrypt(rscpKey);
        _reader = new RscpFrameReader(_crypt);
        _received.Clear();
        Device.Accept();
    }

    public async Task<RscpFrame> ReceiveFrameAsync()
    {
        while (_received.Count == 0)
        {
            var bytes = await Device.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(10));
            foreach (var frame in _reader.Feed(bytes.ToArray()))
            {
                _received.Enqueue(frame);
            }
        }

        return _received.Dequeue();
    }

    /// <summary>Waits for the login and answers it with <paramref name="level"/> (0 rejects it).</summary>
    public async Task AnswerLoginAsync(byte level = 10)
    {
        var login = await ReceiveFrameAsync();
        if (login.Items[0].Tag != (uint)RscpTag.RSCP_REQ_AUTHENTICATION)
        {
            throw new InvalidOperationException($"Expected the login, got tag 0x{login.Items[0].Tag:X8}.");
        }

        Send(new RscpDataItem((uint)RscpTag.RSCP_AUTHENTICATION, RscpDataType.UChar8, new[] { level }));
    }

    public void Send(params RscpDataItem[] items) => Device.Send(Encrypt(items));

    public byte[] Encrypt(params RscpDataItem[] items) =>
        _crypt.Encrypt(new RscpFrame(DateTimeOffset.UtcNow, items).ToBytes());

    public static RscpDataItem Int32(RscpTag tag, int value)
    {
        var buffer = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
        return new RscpDataItem((uint)tag, RscpDataType.Int32, buffer);
    }

    public static RscpDataItem Text(RscpTag tag, string value) =>
        new((uint)tag, RscpDataType.CString, System.Text.Encoding.UTF8.GetBytes(value));
}
