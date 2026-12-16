using System.Threading.Channels;
using Akka.Actor;
using Akka.IO;
using Akka.Streams.Dsl;
using Patchbay.Testing;
using Patchbay.Tests.Support;
using Xunit;

namespace Patchbay.Tests;

// The request/response example of docs/guide/building-a-protocol.md. Keep both in sync.

public sealed record Request(int Id, string Text);

public sealed record Reply(int Id, string Text);

public static class EchoProtocol
{
    public static IProtocol<Request, Reply> Create() => Protocol.FromCodec(() => BidiFlow.FromFlows(
        Flow.Create<Request>().Select(r => ByteString.FromString($"{r.Id}:{r.Text}\n")),
        Framing.Delimiter(ByteString.FromString("\n"), maximumFrameLength: 1024)
            .Select(frame => frame.ToString().Split(':', 2))
            .Select(parts => new Reply(int.Parse(parts[0]), parts[1]))));
}

public sealed class EchoClient : IAsyncDisposable
{
    private readonly PatchbayConnection<Request, Reply> _connection;
    private readonly RequestTracker<int, Request, Reply> _tracker;
    private readonly KeySequence<int> _ids = new(max: 9999);

    public EchoClient(ActorSystem system, string host, int port, ConnectionOptions? options = null)
    {
        _connection = PatchbayConnection.Open(system, host, port, EchoProtocol.Create(), options);
        _tracker = new RequestTracker<int, Request, Reply>(_connection, r => r.Id, e => e.Id);
    }

    public ConnectionState State => _connection.State;

    /// <summary>Replies nobody waited for.</summary>
    public ChannelReader<Reply> Unsolicited => _tracker.Events;

    public async Task<string> EchoAsync(string text, CancellationToken ct = default)
    {
        var request = new Request(_ids.Next(_tracker.IsPending), text);
        var reply = await _tracker.SendAsync(request, cancellationToken: ct);
        return reply.Text;
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}

public sealed class DocsExampleTests : ActorSystemTest
{
    [Fact]
    public async Task The_request_response_example_works_against_a_fake_device()
    {
        var device = new FakeDevice();
        device.Accept();
        await using var client = new EchoClient(System, "echo", 7, new ConnectionOptions { Transport = device.Transport });

        var echo = client.EchoAsync("hello");
        var request = await device.ReceiveStringAsync().Soon();
        Assert.Equal("0:hello\n", request);
        device.Send("0:hello\n");

        Assert.Equal("hello", await echo.Soon());
    }
}
