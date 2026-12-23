using System.Buffers.Binary;
using Akka.Actor;
using Akka.Configuration;
using Patchbay.E3dc.Messages;
using Patchbay.E3dc.Protocol;
using Patchbay.E3dc.Tags;
using Servus.Akka.Transport;
using Xunit;
using D = Patchbay.E3dc.Descriptors;

namespace Patchbay.E3dc.Tests;

public sealed class E3dcConnectionTests : IAsyncLifetime
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly ActorSystem _system = ActorSystem.Create("e3dc-tests",
        ConfigurationFactory.ParseString("akka.loglevel = WARNING"));

    private readonly SimulatedE3dc _e3dc = new();

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _system.Terminate();

    private static ConnectionOptions FastReconnect(int? maxAttempts = null) => new()
    {
        Reconnect = new ReconnectOptions
        {
            InitialDelay = TimeSpan.FromMilliseconds(10),
            MaxDelay = TimeSpan.FromMilliseconds(200),
            Jitter = false,
            MaxAttempts = maxAttempts
        }
    };

    private IE3dcConnection Connect(Func<E3dcConnectionOptions, E3dcConnectionOptions>? configure = null, int? maxAttempts = null)
    {
        var options = _e3dc.Options(FastReconnect(maxAttempts));
        return new E3dcClientFactory(_system).Connect("e3dc", configure?.Invoke(options) ?? options);
    }

    private async Task<IE3dcConnection> LoggedInAsync(Func<E3dcConnectionOptions, E3dcConnectionOptions>? configure = null)
    {
        _e3dc.Accept();
        var connection = Connect(configure);
        await _e3dc.AnswerLoginAsync();
        await connection.WaitUntilConnectedAsync().WaitAsync(Patience);
        return connection;
    }

    private static readonly RscpRequest PowerRequest = RscpRequest.Create().Read(D.Ems.PowerPv, D.Ems.PowerHome);

    private async Task<RscpDataResponse> AnswerPowerAsync(Task<RscpDataResponse> pending, int pv)
    {
        var request = await _e3dc.ReceiveFrameAsync();
        Assert.Equal((uint)RscpTag.EMS_REQ_POWER_PV, request.Items[0].Tag);
        _e3dc.Send(SimulatedE3dc.Int32(RscpTag.EMS_POWER_PV, pv), SimulatedE3dc.Int32(RscpTag.EMS_POWER_HOME, 400));
        return await pending.WaitAsync(Patience);
    }

    private static int ReadInt32(RscpDataItem item) => BinaryPrimitives.ReadInt32LittleEndian(item.Value.Span);

    [Fact]
    public async Task A_request_after_the_login_gets_its_answer()
    {
        await using var connection = await LoggedInAsync();

        var response = await AnswerPowerAsync(connection.SendAsync(PowerRequest), pv: 3500);

        Assert.Equal(3500, ReadInt32(response.Items[0]));
        Assert.Equal(3500, response.ToEmsPowerSnapshot()!.PvWatts);
    }

    [Fact]
    public async Task Requests_wait_for_the_login()
    {
        _e3dc.Accept();
        await using var connection = Connect();
        var pending = connection.SendAsync(PowerRequest);

        var login = await _e3dc.ReceiveFrameAsync();
        Assert.Equal((uint)RscpTag.RSCP_REQ_AUTHENTICATION, login.Items[0].Tag);
        Assert.False(pending.IsCompleted);
        _e3dc.Send(new RscpDataItem((uint)RscpTag.RSCP_AUTHENTICATION, RscpDataType.UChar8, new byte[] { 10 }));

        var response = await AnswerPowerAsync(pending, pv: 1200);
        Assert.Equal(1200, ReadInt32(response.Items[0]));
    }

    [Fact]
    public async Task A_rejected_login_closes_the_connection_without_retrying()
    {
        _e3dc.Accept();
        await using var connection = Connect();
        await _e3dc.Device.WaitForConnectAttemptAsync().WaitAsync(Patience);
        await _e3dc.AnswerLoginAsync(level: 0);

        var ended = await Assert.ThrowsAsync<PatchbayConnectionException>(async () =>
        {
            await foreach (var _ in connection.Events.ReadAllAsync()) { }
        }).WaitAsync(Patience);
        Assert.IsType<E3dcAuthenticationException>(ended.InnerException);

        var closed = await Assert.ThrowsAsync<PatchbayConnectionException>(() => connection.WaitUntilConnectedAsync().WaitAsync(Patience));
        Assert.IsType<E3dcAuthenticationException>(closed.InnerException);
        Assert.Equal(ConnectionState.Closed, connection.State);
        var retry = _e3dc.Device.WaitForConnectAttemptAsync();
        await Task.Delay(300);
        Assert.False(retry.IsCompleted);
    }

    [Fact]
    public async Task After_a_reconnect_the_client_logs_in_again_with_a_fresh_cipher()
    {
        await using var connection = await LoggedInAsync();
        await AnswerPowerAsync(connection.SendAsync(PowerRequest), pv: 100);

        _e3dc.Device.Drop();
        _e3dc.Accept();
        await _e3dc.AnswerLoginAsync();

        var response = await AnswerPowerAsync(connection.SendAsync(PowerRequest), pv: 200);
        Assert.Equal(200, ReadInt32(response.Items[0]));
    }

    [Fact]
    public async Task An_answer_split_across_reads_is_put_back_together()
    {
        await using var connection = await LoggedInAsync();
        var pending = connection.SendAsync(PowerRequest);
        await _e3dc.ReceiveFrameAsync();

        var bytes = _e3dc.Encrypt(SimulatedE3dc.Int32(RscpTag.EMS_POWER_PV, 777), SimulatedE3dc.Int32(RscpTag.EMS_POWER_HOME, 1));
        _e3dc.Device.Send(bytes[..5]);
        _e3dc.Device.Send(bytes[5..40]);
        _e3dc.Device.Send(bytes[40..]);

        Assert.Equal(777, ReadInt32((await pending.WaitAsync(Patience)).Items[0]));
    }

    [Fact]
    public async Task A_frame_that_fails_its_checks_closes_the_connection_naming_the_rscp_key()
    {
        _e3dc.Accept();
        await using var connection = Connect();
        await _e3dc.Device.WaitForConnectAttemptAsync().WaitAsync(Patience);
        await _e3dc.ReceiveFrameAsync(); // the login

        var garbage = new byte[32];
        new Random(1).NextBytes(garbage);
        _e3dc.Device.Send(garbage); // what a device with another RSCP key sends back

        var closed = await Assert.ThrowsAsync<PatchbayConnectionException>(async () =>
        {
            await foreach (var _ in connection.Events.ReadAllAsync()) { }
        }).WaitAsync(Patience);
        var error = Assert.IsType<E3dcProtocolException>(closed.InnerException);
        Assert.Equal(ConnectionState.Closed, connection.State);
        Assert.Contains("RSCP key", error.Message);
        var retry = _e3dc.Device.WaitForConnectAttemptAsync();
        await Task.Delay(300);
        Assert.False(retry.IsCompleted);
    }

    [Fact]
    public async Task An_answer_that_comes_too_late_is_discarded_and_does_not_answer_the_next_request()
    {
        await using var connection = await LoggedInAsync(o => o with { ReplyTimeout = TimeSpan.FromMilliseconds(100) });

        var slow = connection.SendAsync(PowerRequest, TimeSpan.FromMilliseconds(100));
        await _e3dc.ReceiveFrameAsync();
        await Assert.ThrowsAsync<TimeoutException>(() => slow.WaitAsync(Patience));

        var next = connection.SendAsync(PowerRequest);
        await _e3dc.ReceiveFrameAsync();
        _e3dc.Send(SimulatedE3dc.Int32(RscpTag.EMS_POWER_PV, 1)); // the late answer to the first request
        _e3dc.Send(SimulatedE3dc.Int32(RscpTag.EMS_POWER_PV, 2));

        Assert.Equal(2, ReadInt32((await next.WaitAsync(Patience)).Items[0]));
        Assert.Equal(ConnectionState.Connected, connection.State);
    }

    [Fact]
    public async Task An_error_item_is_part_of_the_answer_and_the_connection_stays_open()
    {
        await using var connection = await LoggedInAsync();
        var pending = connection.SendAsync(new ReadTagsCommand(RscpTag.WB_REQ_DATA));
        await _e3dc.ReceiveFrameAsync();
        _e3dc.Send(new RscpDataItem((uint)RscpTag.WB_DATA, RscpDataType.Error, BitConverter.GetBytes(6)));

        var response = await pending.WaitAsync(Patience);

        Assert.Equal(RscpDataType.Error, response.Items[0].DataType);
        Assert.Equal(ConnectionState.Connected, connection.State);
    }

    [Fact]
    public async Task A_request_without_answer_times_out()
    {
        await using var connection = await LoggedInAsync();

        await Assert.ThrowsAsync<TimeoutException>(
            () => connection.SendAsync(PowerRequest, TimeSpan.FromMilliseconds(100)).WaitAsync(Patience));
    }

    [Fact]
    public async Task A_pending_request_fails_when_the_connection_is_lost()
    {
        await using var connection = await LoggedInAsync();
        var pending = connection.SendAsync(PowerRequest, TimeSpan.FromMinutes(5));
        await _e3dc.ReceiveFrameAsync();

        _e3dc.Device.Drop();
        _e3dc.Device.Refuse();

        await Assert.ThrowsAsync<ConnectionLostException>(() => pending.WaitAsync(Patience));
    }

    [Fact]
    public async Task Connect_reads_are_sent_after_every_login_and_arrive_as_events()
    {
        var info = new ReadTagsCommand(RscpTag.INFO_REQ_SW_RELEASE);
        await using var connection = await LoggedInAsync(o => o with { ConnectReads = [info] });

        Assert.Equal((uint)RscpTag.INFO_REQ_SW_RELEASE, (await _e3dc.ReceiveFrameAsync()).Items[0].Tag);
        _e3dc.Send(SimulatedE3dc.Text(RscpTag.INFO_SW_RELEASE, "S10_2024_01"));
        Assert.Equal("S10_2024_01", Text(await connection.Events.ReadAsync().AsTask().WaitAsync(Patience)));

        _e3dc.Device.Drop();
        _e3dc.Accept();
        await _e3dc.AnswerLoginAsync();
        Assert.Equal((uint)RscpTag.INFO_REQ_SW_RELEASE, (await _e3dc.ReceiveFrameAsync()).Items[0].Tag);
        _e3dc.Send(SimulatedE3dc.Text(RscpTag.INFO_SW_RELEASE, "S10_2024_02"));
        Assert.Equal("S10_2024_02", Text(await connection.Events.ReadAsync().AsTask().WaitAsync(Patience)));

        static string Text(RscpDataResponse response) => System.Text.Encoding.UTF8.GetString(response.Items[0].Value.Span);
    }

    [Fact]
    public async Task A_poll_delivers_answers_while_connected()
    {
        await using var connection = await LoggedInAsync();
        await using var poll = connection.Poll(TimeSpan.FromMilliseconds(50), PowerRequest);

        for (var pv = 1; pv <= 3; pv++)
        {
            await _e3dc.ReceiveFrameAsync();
            _e3dc.Send(SimulatedE3dc.Int32(RscpTag.EMS_POWER_PV, pv));
            var result = await poll.Results.ReadAsync().AsTask().WaitAsync(Patience);
            Assert.True(result.Succeeded);
            Assert.Equal(pv, ReadInt32(result.Value!.Items[0]));
        }

        _e3dc.Device.Drop();
        _e3dc.Device.Refuse();
        await Task.Delay(300);
        var sent = _e3dc.Device.ReceiveAsync();
        await Task.Delay(200);
        Assert.False(sent.IsCompleted);
    }
}
