using Patchbay.Testing;
using Patchbay.Tests.Support;
using Xunit;

namespace Patchbay.Tests;

public sealed class ConnectionTests : ActorSystemTest
{
    [Fact]
    public async Task Command_reaches_the_device_and_the_answer_is_an_event()
    {
        var device = new FakeDevice();
        device.Accept();
        await using var connection = device.Open(System, LineCodec.Protocol());

        await connection.Commands.WriteAsync("PWR?");
        Assert.Equal("PWR?\n", await device.ReceiveStringAsync().Soon());

        device.Send("PWR=1\n");
        Assert.Equal("PWR=1", await connection.Events.ReadAsync().Soon());
    }

    [Fact]
    public async Task Open_returns_at_once_and_commands_written_meanwhile_are_sent_after_connecting()
    {
        var device = new FakeDevice();
        await using var connection = device.Open(System, LineCodec.Protocol());

        Assert.Equal(ConnectionState.Connecting, connection.State);
        await connection.Commands.WriteAsync("one");
        await connection.Commands.WriteAsync("two");
        await device.WaitForConnectAttemptAsync().Soon();

        device.Accept();

        Assert.Equal("one\n", await device.ReceiveStringAsync().Soon());
        Assert.Equal("two\n", await device.ReceiveStringAsync().Soon());
        Assert.Equal(ConnectionState.Connected, connection.State);
    }

    [Fact]
    public async Task States_are_connecting_connected_reconnecting_connected_when_the_device_drops_and_returns()
    {
        var device = new FakeDevice();
        await using var connection = device.Open(System, LineCodec.Protocol(), FastReconnect());
        var states = new List<ConnectionState> { connection.State };

        device.Accept();
        states.AddRange(await connection.StateChanges.ReadUntilAsync(ConnectionState.Connected));
        device.Drop();
        device.Accept();
        states.AddRange(await connection.StateChanges.ReadUntilAsync(ConnectionState.Reconnecting));
        states.AddRange(await connection.StateChanges.ReadUntilAsync(ConnectionState.Connected));

        Assert.Equal(
            [ConnectionState.Connecting, ConnectionState.Connected, ConnectionState.Reconnecting, ConnectionState.Connected],
            states);
    }

    [Fact]
    public async Task WaitUntilConnected_completes_when_the_device_accepts()
    {
        var device = new FakeDevice();
        await using var connection = device.Open(System, LineCodec.Protocol());

        var wait = connection.WaitUntilConnectedAsync();
        await device.WaitForConnectAttemptAsync().Soon();
        Assert.False(wait.IsCompleted);

        device.Accept();
        await wait.Soon();
        Assert.Equal(ConnectionState.Connected, connection.State);
    }

    [Fact]
    public async Task WaitUntilConnected_is_cancelled_when_the_token_is_cancelled_first()
    {
        var device = new FakeDevice();
        await using var connection = device.Open(System, LineCodec.Protocol());
        using var cts = new CancellationTokenSource();

        var wait = connection.WaitUntilConnectedAsync(cts.Token);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait.Soon());
        Assert.Equal(ConnectionState.Connecting, connection.State);
    }

    [Fact]
    public async Task A_fresh_codec_is_used_after_a_reconnect_so_half_a_frame_is_forgotten()
    {
        var device = new FakeDevice();
        device.Accept();
        await using var connection = device.Open(System, LineCodec.Protocol(), FastReconnect());
        await connection.WaitUntilConnectedAsync().Soon();

        device.Send("half a fr");
        device.Drop();
        device.Accept();
        device.Send("whole\n");

        Assert.Equal("whole", await connection.Events.ReadAsync().Soon());
        Assert.Equal(ConnectionState.Connected, connection.State);
    }

    [Fact]
    public async Task The_same_codec_blueprint_works_on_every_connection()
    {
        var device = new FakeDevice();
        device.Accept();
        var protocol = Protocol.FromCodec(LineCodec.Create());
        await using var connection = device.Open(System, protocol, FastReconnect());

        device.Send("first\n");
        Assert.Equal("first", await connection.Events.ReadAsync().Soon());
        device.Drop();
        device.Accept();
        device.Send("second\n");
        Assert.Equal("second", await connection.Events.ReadAsync().Soon());
    }
}
