using System.Net;
using System.Net.Sockets;
using Akka.Actor;
using Patchbay.Eiscp.Commands;
using Patchbay.Eiscp.Connection;
using Patchbay.Eiscp.Events;
using Patchbay.Eiscp.Framing;
using Patchbay.Testing;
using Servus.Akka.Transport;
using Xunit;

namespace Patchbay.Eiscp.Tests.Connection;

public sealed class EiscpConnectionTests : IAsyncLifetime
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private static readonly EiscpEndpoint Receiver = new(IPAddress.Parse("192.0.2.10"));

    private static readonly EiscpConnectionOptions FastReconnect = new()
    {
        Connection = new ConnectionOptions
        {
            Reconnect = new ReconnectOptions { InitialDelay = TimeSpan.FromMilliseconds(10), Jitter = false }
        }
    };

    private readonly ActorSystem _system = ActorSystem.Create("eiscp-tests", "akka.loglevel = WARNING");

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _system.Terminate();

    private static async Task<EiscpMessage> NextMessageAsync(FakeDevice device) =>
        EiscpFrame.Decode(await device.ReceiveAsync().WaitAsync(Patience));

    [Fact]
    public async Task Commands_are_framed_and_receiver_frames_become_typed_events()
    {
        var device = new FakeDevice();
        device.Accept();
        var factory = new EiscpClientFactory(_system, device.Transport);
        await using var receiver = factory.Connect(Receiver);

        await receiver.Commands.WriteAsync(new MasterVolumeQuery());
        Assert.Equal(new EiscpMessage("MVL", "QSTN"), await NextMessageAsync(device));

        device.Send(EiscpFrame.Encode(new EiscpMessage("PWR", "01"), "\x1a"));
        var evt = await receiver.Events.ReadAsync().AsTask().WaitAsync(Patience);
        Assert.IsType<SystemPowerChanged>(evt);
        Assert.Equal(("PWR", "01"), (evt.Code, evt.Parameter));
        Assert.Equal(ConnectionState.Connected, receiver.State);
    }

    [Fact]
    public async Task Status_queries_are_sent_after_connecting_and_again_after_a_reconnect_when_opted_in()
    {
        var device = new FakeDevice();
        device.Accept();
        var factory = new EiscpClientFactory(_system, device.Transport);
        await using var receiver = factory.Connect(Receiver, FastReconnect with { QueryStatusOnConnect = true });

        string[] expected = ["PWR", "MVL", "SLI"];
        foreach (var code in expected)
        {
            Assert.Equal(new EiscpMessage(code, "QSTN"), await NextMessageAsync(device));
        }

        await receiver.WaitUntilConnectedAsync().WaitAsync(Patience);
        device.Drop();
        device.Accept();

        foreach (var code in expected)
        {
            Assert.Equal(new EiscpMessage(code, "QSTN"), await NextMessageAsync(device));
        }
    }

    [Fact]
    public async Task No_status_queries_are_sent_by_default()
    {
        var device = new FakeDevice();
        device.Accept();
        var factory = new EiscpClientFactory(_system, device.Transport);
        await using var receiver = factory.Connect(Receiver);
        await receiver.WaitUntilConnectedAsync().WaitAsync(Patience);

        await receiver.Commands.WriteAsync(new RawEiscpCommand("NRI", "QSTN"));

        Assert.Equal(new EiscpMessage("NRI", "QSTN"), await NextMessageAsync(device));
    }

    [Fact]
    public async Task Connecting_twice_to_the_same_receiver_works()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var endpoint = new EiscpEndpoint(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
            var factory = new EiscpClientFactory(_system);

            await using var first = factory.Connect(endpoint);
            await using var second = factory.Connect(endpoint);
            using var firstPeer = await listener.AcceptTcpClientAsync().WaitAsync(Patience);
            using var secondPeer = await listener.AcceptTcpClientAsync().WaitAsync(Patience);

            await first.WaitUntilConnectedAsync().WaitAsync(Patience);
            await second.WaitUntilConnectedAsync().WaitAsync(Patience);
        }
        finally
        {
            listener.Stop();
        }
    }
}
