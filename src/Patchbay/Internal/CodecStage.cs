using Akka;
using Akka.IO;
using Akka.Streams;
using Akka.Streams.Dsl;
using Akka.Streams.Stage;
using Servus.Akka.Transport;

namespace Patchbay.Internal;

/// <summary>
/// Runs a byte codec over a transport. On every <see cref="TransportConnected"/> it materializes a fresh codec
/// through the sub-fusing materializer and talks to it with sub-ports; on <see cref="TransportDisconnected"/> it
/// throws that codec away. Lifecycle messages never reach the codec.
/// </summary>
internal sealed class CodecStage<TCommand, TEvent>(Func<BidiFlow<TCommand, ByteString, ByteString, TEvent, NotUsed>> codec)
    : GraphStage<BidiShape<TCommand, ITransportOutbound, ITransportInbound, TEvent>>
{
    private readonly Inlet<TCommand> _commandsIn = new("codec.commands-in");
    private readonly Outlet<ITransportOutbound> _toTransport = new("codec.to-transport");
    private readonly Inlet<ITransportInbound> _fromTransport = new("codec.from-transport");
    private readonly Outlet<TEvent> _eventsOut = new("codec.events-out");

    private Func<BidiFlow<TCommand, ByteString, ByteString, TEvent, NotUsed>> Codec { get; } = codec;

    public override BidiShape<TCommand, ITransportOutbound, ITransportInbound, TEvent> Shape =>
        new(_commandsIn, _toTransport, _fromTransport, _eventsOut);

    protected override GraphStageLogic CreateLogic(Attributes inheritedAttributes) => new Logic(this);

    private sealed class Logic : GraphStageLogic
    {
        /// <summary>The codec of one connection and the sub-ports wired to it.</summary>
        private sealed class Session
        {
            public required SubSourceOutlet<TCommand> Commands;
            public required SubSinkInlet<ByteString> Encoded;
            public required SubSourceOutlet<ByteString> Received;
            public required SubSinkInlet<TEvent> Decoded;
        }

        private readonly CodecStage<TCommand, TEvent> _stage;
        private Session? _session;
        private bool _commandsDone;

        /// <summary>A command that arrived just after its connection ended; sent first on the next one.</summary>
        private TCommand? _pending;

        private bool _hasPending;

        public Logic(CodecStage<TCommand, TEvent> stage) : base(stage.Shape)
        {
            _stage = stage;

            SetHandler(stage._commandsIn,
                onPush: () =>
                {
                    var command = Grab(stage._commandsIn);
                    if (_session is { Commands.IsAvailable: true } session)
                    {
                        session.Commands.Push(command);
                    }
                    else
                    {
                        _pending = command;
                        _hasPending = true;
                    }
                },
                onUpstreamFinish: () =>
                {
                    _commandsDone = true;
                    if (_session is { } session)
                    {
                        session.Commands.Complete(); // the codec flushes, then Encoded completes
                    }
                    else
                    {
                        Complete(stage._toTransport);
                    }
                });

            SetHandler(stage._toTransport, onPull: () =>
            {
                if (_session is { Encoded: { IsClosed: false, HasBeenPulled: false } encoded })
                {
                    encoded.Pull();
                }
            });

            SetHandler(stage._fromTransport,
                onPush: () =>
                {
                    switch (Grab(stage._fromTransport))
                    {
                        case TransportConnected:
                            EndSession();
                            StartSession();
                            break;
                        case TransportDisconnected:
                            EndSession();
                            break;
                        case TransportData data when _session is not null:
                            _session.Received.Push(data.Data);
                            break;
                    }

                    PullTransport();
                },
                onUpstreamFinish: CompleteStage);

            SetHandler(stage._eventsOut, onPull: () =>
            {
                if (_session is { Decoded: { IsClosed: false, HasBeenPulled: false } decoded })
                {
                    decoded.Pull();
                }
            });
        }

        public override void PreStart() => Pull(_stage._fromTransport);

        public override void PostStop() => EndSession();

        private void StartSession()
        {
            Session session = null!;
            var commands = new SubSourceOutlet<TCommand>(this, "codec.session-commands");
            commands.SetHandler(new LambdaOutHandler(onPull: () => OnCommandDemand(session), onDownstreamFinish: _ => { }));

            var received = new SubSourceOutlet<ByteString>(this, "codec.session-received");
            received.SetHandler(new LambdaOutHandler(onPull: PullTransport, onDownstreamFinish: _ => { }));

            var encoded = new SubSinkInlet<ByteString>(this, "codec.session-encoded");
            encoded.SetHandler(new LambdaInHandler(
                onPush: () => Push(_stage._toTransport, new TransportData(encoded.Grab())),
                onUpstreamFinish: () =>
                {
                    if (session == _session && _commandsDone)
                    {
                        Complete(_stage._toTransport);
                    }
                },
                onUpstreamFailure: ex => FailIfCurrent(session, ex)));

            var decoded = new SubSinkInlet<TEvent>(this, "codec.session-decoded");
            decoded.SetHandler(new LambdaInHandler(
                onPush: () => Push(_stage._eventsOut, decoded.Grab()),
                onUpstreamFinish: () => { },
                onUpstreamFailure: ex => FailIfCurrent(session, ex)));

            session = new Session { Commands = commands, Encoded = encoded, Received = received, Decoded = decoded };
            _session = session;

            // codec top: commands in, events out; codec bottom: joined to the session's byte sub-ports
            Source.FromGraph(commands.Source)
                .Via(_stage.Codec().Join(Flow.FromSinkAndSource(encoded.Sink, received.Source)))
                .To(decoded.Sink)
                .Run(SubFusingMaterializer);

            if (IsAvailable(_stage._toTransport))
            {
                encoded.Pull();
            }

            if (IsAvailable(_stage._eventsOut))
            {
                decoded.Pull();
            }
        }

        private void FailIfCurrent(Session session, Exception error)
        {
            if (session == _session)
            {
                FailStage(error);
            }
        }

        private void OnCommandDemand(Session session)
        {
            if (session != _session)
            {
                return;
            }

            if (_hasPending)
            {
                session.Commands.Push(_pending!);
                _pending = default;
                _hasPending = false;
            }
            else if (_commandsDone)
            {
                session.Commands.Complete();
            }
            else if (!HasBeenPulled(_stage._commandsIn) && !IsClosed(_stage._commandsIn))
            {
                Pull(_stage._commandsIn);
            }
        }

        private void EndSession()
        {
            if (_session is not { } session)
            {
                return;
            }

            _session = null;
            // Cancel the outputs first: a codec that fails on a half-received frame must not fail the connection.
            if (!session.Encoded.IsClosed) session.Encoded.Cancel();
            if (!session.Decoded.IsClosed) session.Decoded.Cancel();
            if (!session.Commands.IsClosed) session.Commands.Complete();
            if (!session.Received.IsClosed) session.Received.Complete();

            if (_commandsDone && !IsClosed(_stage._toTransport))
            {
                Complete(_stage._toTransport);
            }
        }

        /// <summary>Reads the next transport message unless received bytes are still waiting for the codec.</summary>
        private void PullTransport()
        {
            if (!HasBeenPulled(_stage._fromTransport) && !IsClosed(_stage._fromTransport)
                && (_session is null || _session.Received.IsAvailable))
            {
                Pull(_stage._fromTransport);
            }
        }
    }
}
