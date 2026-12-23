using Akka.Event;
using Akka.IO;
using Akka.Streams;
using Akka.Streams.Dsl;
using Akka.Streams.Stage;
using Patchbay.E3dc.Messages;
using Patchbay.E3dc.Protocol;
using Servus.Akka.Transport;

namespace Patchbay.E3dc.Connection;

/// <summary>A frame to send, with the key its answer is matched by.</summary>
internal sealed record RscpOutbound(uint Key, IReadOnlyList<RscpDataItem> Items);

/// <summary>A received frame, with the key of the request it answers.</summary>
internal sealed record RscpInbound(uint? Key, RscpDataResponse Response);

internal static class E3dcProtocol
{
    /// <summary>Key of the connect-time reads: never handed out to callers, so their answers are unsolicited.</summary>
    public const uint ConnectKey = uint.MaxValue;

    public static IProtocol<RscpOutbound, RscpInbound> Create(E3dcConnectionOptions options, TimeProvider time) =>
        Patchbay.Protocol.FromStage(
            BidiFlow.FromGraph(new RscpStage(options, time)),
            () => options.ConnectReads.Select(read => new RscpOutbound(ConnectKey, read.BuildItems())));

    /// <summary>
    /// Runs one RSCP session per connection: a fresh cipher, the login, then one request frame at a time, each answer
    /// stamped with the key of the request it belongs to. RSCP answers in order, so an answer that does not come in time
    /// is given up and discarded when it arrives late. A rejected login, or a frame that fails its checks (over TCP that
    /// means a wrong RSCP key), fails the connection for good.
    /// </summary>
    private sealed class RscpStage(E3dcConnectionOptions options, TimeProvider time)
        : GraphStage<BidiShape<RscpOutbound, ITransportOutbound, ITransportInbound, RscpInbound>>
    {
        private readonly Inlet<RscpOutbound> _commandsIn = new("rscp.commands-in");
        private readonly Outlet<ITransportOutbound> _toTransport = new("rscp.to-transport");
        private readonly Inlet<ITransportInbound> _fromTransport = new("rscp.from-transport");
        private readonly Outlet<RscpInbound> _eventsOut = new("rscp.events-out");

        private E3dcConnectionOptions Options { get; } = options;

        private TimeProvider Time { get; } = time;

        public override BidiShape<RscpOutbound, ITransportOutbound, ITransportInbound, RscpInbound> Shape =>
            new(_commandsIn, _toTransport, _fromTransport, _eventsOut);

        protected override GraphStageLogic CreateLogic(Attributes inheritedAttributes) => new Logic(this);

        private sealed class Logic : TimerGraphStageLogic
        {
            private const string ReplyTimer = "reply";
            private readonly RscpStage _s;
            private RscpCrypt? _crypt;
            private RscpFrameReader? _reader;
            private bool _authenticated;
            private uint? _awaiting; // key of the request whose answer is due
            private bool _awaitingAnswer;
            private int _lateAnswers; // answers given up on; discarded when they arrive
            private RscpOutbound? _held;

            public Logic(RscpStage s) : base(s.Shape)
            {
                _s = s;
                SetHandler(s._commandsIn,
                    onPush: () =>
                    {
                        // A pull from before a reconnect can deliver a command while the login runs again
                        var command = Grab(s._commandsIn);
                        if (Ready) Send(command);
                        else _held = command;
                    },
                    onUpstreamFinish: () => Complete(s._toTransport));
                SetHandler(s._toTransport, onPull: DoNothing);
                SetHandler(s._fromTransport, onPush: OnTransport, onUpstreamFinish: CompleteStage);
                SetHandler(s._eventsOut, onPull: DoNothing);
            }

            private bool Ready => _authenticated && !_awaitingAnswer;

            public override void PreStart() => Pull(_s._fromTransport);

            private void OnTransport()
            {
                switch (Grab(_s._fromTransport))
                {
                    case TransportConnected:
                        Reset();
                        _crypt = new RscpCrypt(_s.Options.RscpKey);
                        _reader = new RscpFrameReader(_crypt);
                        Write(RscpAuthentication.BuildRequest(_s.Options.User, _s.Options.Password, _s.Time.GetUtcNow()));
                        Pull(_s._fromTransport);
                        break;
                    case TransportData data when _reader is not null:
                        OnData(data.Data);
                        break;
                    case TransportDisconnected:
                        Reset();
                        Pull(_s._fromTransport);
                        break;
                    default:
                        Pull(_s._fromTransport);
                        break;
                }
            }

            private void OnData(ByteString data)
            {
                IReadOnlyList<RscpFrame> frames;
                try
                {
                    frames = _reader!.Feed(data.ToArray());
                }
                catch (InvalidDataException error)
                {
                    FailStage(new E3dcProtocolException(
                        $"A frame from the E3DC could not be read ({error.Message}): check the RSCP key.", error));
                    return;
                }

                var answers = new List<RscpInbound>();
                foreach (var frame in frames)
                {
                    if (!_authenticated)
                    {
                        var level = RscpAuthentication.ParseLevel(frame);
                        if (level == 0)
                        {
                            FailStage(new E3dcAuthenticationException(
                                "The E3DC rejected the RSCP login: check the RSCP user and password."));
                            return;
                        }

                        _authenticated = true;
                        continue;
                    }

                    if (_lateAnswers > 0)
                    {
                        _lateAnswers--;
                        continue;
                    }

                    var key = _awaitingAnswer ? _awaiting : null;
                    _awaiting = null;
                    _awaitingAnswer = false;
                    CancelTimer(ReplyTimer);
                    answers.Add(new RscpInbound(key, new RscpDataResponse(frame.Items, frame.Timestamp)));
                }

                if (answers.Count > 0)
                {
                    EmitMultiple(_s._eventsOut, answers, () => Pull(_s._fromTransport));
                }
                else
                {
                    Pull(_s._fromTransport);
                }

                SendNext();
            }

            private void SendNext()
            {
                if (!Ready)
                {
                    return;
                }

                if (_held is { } held)
                {
                    _held = null;
                    Send(held);
                }
                else if (!HasBeenPulled(_s._commandsIn) && !IsClosed(_s._commandsIn))
                {
                    Pull(_s._commandsIn);
                }
            }

            private void Send(RscpOutbound command)
            {
                _awaiting = command.Key;
                _awaitingAnswer = true;
                Write(new RscpFrame(_s.Time.GetUtcNow(), command.Items));
                StartReplyTimer();
            }

            private void Write(RscpFrame frame) =>
                Emit(_s._toTransport, new TransportData(ByteString.FromBytes(_crypt!.Encrypt(frame.ToBytes()))));

            private void StartReplyTimer() => ScheduleOnce(ReplyTimer, _s.Options.ReplyTimeout);

            protected override void OnTimer(object timerKey)
            {
                if (!_awaitingAnswer)
                {
                    return;
                }

                Log.Warning("The E3DC did not answer within {0}; its answer is discarded if it comes later.", _s.Options.ReplyTimeout);
                _awaiting = null;
                _awaitingAnswer = false;
                _lateAnswers++;
                SendNext();
            }

            private void Reset()
            {
                CancelTimer(ReplyTimer);
                _crypt = null;
                _reader = null;
                _authenticated = false;
                _awaiting = null;
                _awaitingAnswer = false;
                _lateAnswers = 0;
            }
        }
    }
}
