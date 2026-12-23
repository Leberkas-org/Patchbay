using Akka.Event;
using Akka.Streams;
using Akka.Streams.Stage;
using Servus.Akka.Transport;

namespace Patchbay.Internal;

/// <summary>
/// The top of every connection. It publishes the connection state from the transport's lifecycle messages,
/// holds caller commands while not connected, and after each connect sends the protocol's connect commands
/// followed by the held ones. A fatal transport error fails the stage with a <see cref="PatchbayConnectionException"/>.
/// </summary>
internal sealed class ConnectionStage<TCommand, TEvent>(
    IProtocol<TCommand, TEvent> protocol,
    ReconnectOptions reconnect,
    ConnectionStatus status)
    : GraphStage<BidiShape<TCommand, TCommand, Signal<TEvent>, TEvent>>
{
    private readonly Inlet<TCommand> _commandsIn = new("connection.commands-in");
    private readonly Outlet<TCommand> _toProtocol = new("connection.to-protocol");
    private readonly Inlet<Signal<TEvent>> _fromBelow = new("connection.from-below");
    private readonly Outlet<TEvent> _eventsOut = new("connection.events-out");

    private IProtocol<TCommand, TEvent> Protocol { get; } = protocol;

    private ReconnectOptions Reconnect { get; } = reconnect;

    private ConnectionStatus Status { get; } = status;

    public override BidiShape<TCommand, TCommand, Signal<TEvent>, TEvent> Shape =>
        new(_commandsIn, _toProtocol, _fromBelow, _eventsOut);

    protected override GraphStageLogic CreateLogic(Attributes inheritedAttributes) => new Logic(this);

    private sealed class Logic : GraphStageLogic
    {
        private readonly ConnectionStage<TCommand, TEvent> _stage;
        private readonly Queue<TCommand> _held = new();
        private bool _connected;
        private bool _everConnected;
        private Exception? _failure;

        public Logic(ConnectionStage<TCommand, TEvent> stage) : base(stage.Shape)
        {
            _stage = stage;

            SetHandler(stage._commandsIn,
                onPush: () =>
                {
                    var command = Grab(stage._commandsIn);
                    if (_connected)
                    {
                        Emit(stage._toProtocol, command, PullCommands);
                    }
                    else
                    {
                        Hold(command);
                        PullCommands();
                    }
                },
                onUpstreamFinish: () =>
                {
                    if (_held.Count > 0)
                    {
                        Log.Debug("Discarding {0} command(s) held for {1}: the connection was disposed.", _held.Count, stage.Status.Endpoint);
                        _held.Clear();
                    }

                    Complete(stage._toProtocol); // after anything still being emitted
                });

            // Commands are emitted; see PullCommands. A protocol that fails cancels this outlet with its error before the
            // failure reaches the events side, so keep the error: it is what closes the connection.
            SetHandler(stage._toProtocol, onPull: DoNothing, onDownstreamFinish: cause =>
            {
                if (cause is SubscriptionWithCancelException.NonFailureCancellation)
                {
                    CompleteStage();
                }
                else
                {
                    Fail(cause as PatchbayConnectionException
                         ?? new PatchbayConnectionException(stage.Status.Endpoint, cause.Message, cause));
                }
            });

            SetHandler(stage._fromBelow,
                onPush: () =>
                {
                    var signal = Grab(stage._fromBelow);
                    if (signal.Lifecycle is { } lifecycle)
                    {
                        OnLifecycle(lifecycle);
                        PullBelow();
                    }
                    else
                    {
                        Push(stage._eventsOut, signal.Event!);
                    }
                },
                onUpstreamFinish: CompleteStage,
                onUpstreamFailure: ex => Fail(ex as PatchbayConnectionException
                                              ?? new PatchbayConnectionException(stage.Status.Endpoint, ex.Message, ex)));

            SetHandler(stage._eventsOut, onPull: PullBelow);
        }

        public override void PreStart() => PullCommands();

        public override void PostStop() => _stage.Status.Set(ConnectionState.Closed, _failure);

        private void OnLifecycle(ITransportInbound message)
        {
            switch (message)
            {
                case TransportConnected:
                    _connected = true;
                    _everConnected = true;
                    _stage.Status.Set(ConnectionState.Connected);
                    var batch = _stage.Protocol.ConnectCommands().Concat(_held).ToList();
                    _held.Clear();
                    if (batch.Count > 0)
                    {
                        EmitMultiple(_stage._toProtocol, batch, PullCommands);
                    }
                    else
                    {
                        PullCommands();
                    }

                    break;

                case TransportReconnecting reconnecting:
                    if (_everConnected)
                    {
                        _stage.Status.Set(ConnectionState.Reconnecting);
                    }

                    Log.Debug("Reconnecting to {0}: attempt {1} in {2}.", _stage.Status.Endpoint, reconnecting.Attempt, reconnecting.Delay);
                    break;

                case TransportDisconnected disconnected:
                    _connected = false;
                    Log.Debug("Disconnected from {0}: {1}.", _stage.Status.Endpoint, disconnected.Reason);
                    PullCommands();
                    break;

                case TransportError { Fatal: true } error:
                    Fail(new PatchbayConnectionException(_stage.Status.Endpoint, error.Exception.Message, error.Exception));
                    break;

                case TransportError error:
                    Log.Debug("Transport error on {0}: {1}", _stage.Status.Endpoint, error.Exception.Message);
                    break;
            }
        }

        private void Hold(TCommand command)
        {
            if (_stage.Reconnect.BufferPolicy == ReconnectBufferPolicy.Drop)
            {
                Log.Warning("Dropped a command for {0}: not connected and the buffer policy is Drop.", _stage.Status.Endpoint);
            }
            else if (_held.Count >= _stage.Reconnect.BufferSize)
            {
                Log.Warning("Dropped a command for {0}: {1} commands are already held.", _stage.Status.Endpoint, _held.Count);
            }
            else
            {
                _held.Enqueue(command);
            }
        }

        private void Fail(Exception error)
        {
            _failure = error;
            FailStage(error);
        }

        /// <summary>
        /// While connected, the next command is read once the previous one was handed to the protocol. While not
        /// connected, commands are read right away so they can be held.
        /// </summary>
        private void PullCommands()
        {
            if (!HasBeenPulled(_stage._commandsIn) && !IsClosed(_stage._commandsIn))
            {
                Pull(_stage._commandsIn);
            }
        }

        private void PullBelow()
        {
            if (!HasBeenPulled(_stage._fromBelow) && !IsClosed(_stage._fromBelow) && IsAvailable(_stage._eventsOut))
            {
                Pull(_stage._fromBelow);
            }
        }
    }
}
