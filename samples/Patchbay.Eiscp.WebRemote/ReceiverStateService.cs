using Akka.Actor;
using Patchbay.Eiscp.Connection;

namespace Patchbay.Eiscp.WebRemote;

public sealed class ReceiverStateService
{
    private readonly IActorRef _actor;
    private readonly IEiscpClientFactory _factory;

    public ReceiverStateActor.ReceiverState Current { get; private set; } =
        new(false, false, 0, false, "", null);

    public event Action? StateChanged;
    public event Action<string, string>? EventReceived;
    public event Action<MessageLog>? LogReceived;

    private readonly Queue<MessageLog> _logBuffer = new();
    private readonly object _logLock = new();
    public IReadOnlyList<MessageLog> LogSnapshot
    {
        get { lock (_logLock) return _logBuffer.ToArray(); }
    }

    public ReceiverStateService(ActorSystem system, IEiscpClientFactory factory)
    {
        _factory = factory;
        _actor = system.ActorOf(ReceiverStateActor.Props(factory), "receiver-state");
        _actor.Tell(new ReceiverStateActor.Subscribe(OnStateChanged));
        _actor.Tell(new ReceiverStateActor.SubscribeEvents(OnEventReceived));
        _actor.Tell(new ReceiverStateActor.SubscribeLog(OnLogReceived));
    }

    private void OnStateChanged(ReceiverStateActor.ReceiverState state)
    {
        Current = state;
        StateChanged?.Invoke();
    }

    private void OnEventReceived(string code, string parameter)
    {
        EventReceived?.Invoke(code, parameter);
    }

    private void OnLogReceived(MessageLog log)
    {
        lock (_logLock)
        {
            _logBuffer.Enqueue(log);
            while (_logBuffer.Count > 100)
                _logBuffer.Dequeue();
        }
        LogReceived?.Invoke(log);
    }

    public Task<IReadOnlyList<EiscpEndpoint>> DiscoverAsync(CancellationToken ct = default) =>
        _factory.DiscoverAsync(TimeSpan.FromSeconds(3), ct);

    public void Connect(EiscpEndpoint endpoint) =>
        _actor.Tell(new ReceiverStateActor.ConnectTo(endpoint));

    public void Disconnect() =>
        _actor.Tell(new ReceiverStateActor.Disconnect());

    public void SetPower(bool on) =>
        _actor.Tell(new ReceiverStateActor.SetPower(on));

    public void SetVolume(int level) =>
        _actor.Tell(new ReceiverStateActor.SetVolume(level));

    public void SetMute(bool muted) =>
        _actor.Tell(new ReceiverStateActor.SetMute(muted));

    public void SetInput(string code) =>
        _actor.Tell(new ReceiverStateActor.SetInput(code));

    public void SendRaw(string code, string parameter) =>
        _actor.Tell(new ReceiverStateActor.SendRaw(code, parameter));
}
