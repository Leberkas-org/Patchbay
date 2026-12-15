using System.Globalization;
using Akka.Actor;
using Patchbay.Eiscp.Commands;
using Patchbay.Eiscp.Connection;
using Patchbay.Eiscp.Events;

namespace Patchbay.Eiscp.WebRemote;

public sealed class ReceiverStateActor : ReceiveActor
{
    // Commands
    public sealed record ConnectTo(EiscpEndpoint Endpoint);
    public sealed record Disconnect;
    public sealed record SetPower(bool On);
    public sealed record SetVolume(int Level);
    public sealed record SetMute(bool Muted);
    public sealed record SetInput(string Code);
    public sealed record SendRaw(string Code, string Parameter);
    public sealed record Subscribe(Action<ReceiverState> Handler);
    public sealed record SubscribeEvents(Action<string, string> Handler);
    public sealed record SubscribeLog(Action<MessageLog> Handler);

    // State snapshot pushed to subscribers
    public sealed record ReceiverState(
        bool IsConnected,
        bool IsPoweredOn,
        int Volume,
        bool IsMuted,
        string Input,
        string? ConnectedModel);

    private readonly IEiscpClientFactory _factory;
    private readonly List<Action<ReceiverState>> _subscribers = [];
    private readonly List<Action<string, string>> _eventSubscribers = [];
    private readonly List<Action<MessageLog>> _logSubscribers = [];
    private readonly Queue<MessageLog> _logBuffer = new();
    private IEiscpConnection? _connection;
    private CancellationTokenSource? _eventLoopCts;

    private bool _isPoweredOn;
    private int _volume;
    private bool _isMuted;
    private string _input = "";
    private string? _connectedModel;

    public static Props Props(IEiscpClientFactory factory) =>
        Akka.Actor.Props.Create(() => new ReceiverStateActor(factory));

    public ReceiverStateActor(IEiscpClientFactory factory)
    {
        _factory = factory;

        Receive<ConnectTo>(msg => HandleConnect(msg.Endpoint));
        Receive<Disconnect>(_ => HandleDisconnect());
        Receive<SetPower>(msg => Send("PWR", msg.On ? "01" : "00"));
        Receive<SetVolume>(msg => Send("MVL", msg.Level.ToString("X2")));
        Receive<SetMute>(msg => Send("AMT", msg.Muted ? "01" : "00"));
        Receive<SetInput>(msg => Send("SLI", msg.Code));
        Receive<SendRaw>(msg => Send(msg.Code, msg.Parameter));
        Receive<Subscribe>(msg => _subscribers.Add(msg.Handler));
        Receive<SubscribeEvents>(msg => _eventSubscribers.Add(msg.Handler));
        Receive<SubscribeLog>(msg =>
        {
            foreach (var entry in _logBuffer)
                msg.Handler(entry);
            _logSubscribers.Add(msg.Handler);
        });
        Receive<IEiscpEvent>(HandleEvent);
    }

    private void HandleConnect(EiscpEndpoint endpoint)
    {
        HandleDisconnect();

        _connection = _factory.Connect(endpoint);
        _connectedModel = endpoint.Model ?? endpoint.ToString();

        _eventLoopCts = new CancellationTokenSource();
        StartEventLoop(_connection, _eventLoopCts.Token);

        SendInitialQueries();
        NotifySubscribers();
    }

    private void HandleDisconnect()
    {
        _eventLoopCts?.Cancel();
        _eventLoopCts?.Dispose();

        var old = _connection;
        if (old is not null)
            old.DisposeAsync().AsTask().PipeTo(Self);

        _connection = null;
        _connectedModel = null;
        _isPoweredOn = false;
        _volume = 0;
        _isMuted = false;
        _input = "";
        NotifySubscribers();
    }

    private void HandleEvent(IEiscpEvent evt)
    {
        switch (evt)
        {
            case { Code: "PWR" }:
                var wasOff = !_isPoweredOn;
                _isPoweredOn = evt.Parameter == "01";
                if (wasOff && _isPoweredOn)
                    SendInitialQueries();
                break;
            case { Code: "MVL" } when int.TryParse(evt.Parameter,
                NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var vol):
                _volume = vol;
                break;
            case { Code: "AMT" }:
                _isMuted = evt.Parameter == "01";
                break;
            case { Code: "SLI" }:
                _input = evt.Parameter;
                break;
        }

        NotifySubscribers();
        EmitLog(MessageDirection.Received, evt.Code, evt.Parameter);

        foreach (var handler in _eventSubscribers)
            handler(evt.Code, evt.Parameter);
    }

    private void StartEventLoop(IEiscpConnection connection, CancellationToken ct)
    {
        var self = Self;
        Task.Run(async () =>
        {
            try
            {
                await foreach (var evt in connection.Events.ReadAllAsync(ct))
                    self.Tell(evt);
            }
            catch (OperationCanceledException) { }
        }, ct);
    }

    private void SendInitialQueries()
    {
        Send("PWR", "QSTN");
        Send("MVL", "QSTN");
        Send("AMT", "QSTN");
        Send("SLI", "QSTN");
    }

    private void Send(string code, string parameter)
    {
        _connection?.Commands.TryWrite(new RawEiscpCommand(code, parameter));
        EmitLog(MessageDirection.Sent, code, parameter);
    }

    private void EmitLog(MessageDirection direction, string code, string parameter)
    {
        var entry = new MessageLog(DateTime.Now, direction, code, parameter);
        _logBuffer.Enqueue(entry);
        while (_logBuffer.Count > 100)
            _logBuffer.Dequeue();
        foreach (var h in _logSubscribers) h(entry);
    }

    private void NotifySubscribers()
    {
        var state = new ReceiverState(
            _connection is not null, _isPoweredOn, _volume, _isMuted, _input, _connectedModel);

        foreach (var handler in _subscribers)
            handler(state);
    }

    protected override void PostStop()
    {
        _eventLoopCts?.Cancel();
        _eventLoopCts?.Dispose();
        _ = _connection?.DisposeAsync();
    }
}
