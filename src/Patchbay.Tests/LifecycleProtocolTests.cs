using System.Text;
using Akka.IO;
using Akka.Streams;
using Akka.Streams.Dsl;
using Akka.Streams.Stage;
using Patchbay.Testing;
using Patchbay.Tests.Support;
using Servus.Akka.Transport;
using Xunit;

namespace Patchbay.Tests;

public sealed class LifecycleProtocolTests : ActorSystemTest
{
    [Fact]
    public async Task Commands_wait_for_the_handshake_and_the_handshake_runs_again_after_a_reconnect()
    {
        var device = new FakeDevice();
        device.Accept();
        var protocol = Protocol.FromStage(BidiFlow.FromGraph(new HandshakeStage()));
        await using var connection = device.Open(System, protocol, FastReconnect());

        await connection.Commands.WriteAsync("first");
        Assert.Equal("HELLO\n", await device.ReceiveStringAsync().Soon());
        var next = device.ReceiveStringAsync();
        Assert.False(next.IsCompleted);
        device.Send("READY\n");
        Assert.Equal("first\n", await next.Soon());

        device.Drop();
        device.Accept();
        Assert.Equal("HELLO\n", await device.ReceiveStringAsync().Soon());
        await connection.Commands.WriteAsync("second");
        next = device.ReceiveStringAsync();
        Assert.False(next.IsCompleted);
        device.Send("READY\n");
        Assert.Equal("second\n", await next.Soon());

        device.Send("event\n");
        Assert.Equal("event", await connection.Events.ReadAsync().Soon());
    }

    /// <summary>
    /// Says HELLO after each connect and passes commands on only after the device answered READY.
    /// Each pushed chunk is one line, which is enough for the fake device.
    /// </summary>
    private sealed class HandshakeStage : GraphStage<BidiShape<string, ITransportOutbound, ITransportInbound, string>>
    {
        private readonly Inlet<string> _commandsIn = new("hs.commands-in");
        private readonly Outlet<ITransportOutbound> _toTransport = new("hs.to-transport");
        private readonly Inlet<ITransportInbound> _fromTransport = new("hs.from-transport");
        private readonly Outlet<string> _eventsOut = new("hs.events-out");

        public override BidiShape<string, ITransportOutbound, ITransportInbound, string> Shape =>
            new(_commandsIn, _toTransport, _fromTransport, _eventsOut);

        protected override GraphStageLogic CreateLogic(Attributes inheritedAttributes) => new Logic(this);

        private static TransportData Line(string text) => new(ByteString.FromString(text + "\n", Encoding.UTF8));

        private sealed class Logic : GraphStageLogic
        {
            private readonly HandshakeStage _s;
            private bool _ready;
            private string? _held;

            public Logic(HandshakeStage s) : base(s.Shape)
            {
                _s = s;
                SetHandler(s._commandsIn,
                    onPush: () =>
                    {
                        // a pull from before a reconnect can deliver a command while the handshake runs again
                        var command = Grab(s._commandsIn);
                        if (_ready) Push(s._toTransport, Line(command));
                        else _held = command;
                    },
                    onUpstreamFinish: () => Complete(s._toTransport));
                SetHandler(s._toTransport, onPull: PullCommands);
                SetHandler(s._fromTransport, onPush: () =>
                {
                    switch (Grab(s._fromTransport))
                    {
                        case TransportConnected:
                            _ready = false;
                            Emit(s._toTransport, Line("HELLO"));
                            Pull(s._fromTransport);
                            break;
                        case TransportData data when !_ready && data.Data.ToString(Encoding.UTF8) == "READY\n":
                            _ready = true;
                            if (_held is { } held)
                            {
                                _held = null;
                                Emit(s._toTransport, Line(held), PullCommands);
                            }
                            else
                            {
                                PullCommands();
                            }

                            Pull(s._fromTransport);
                            break;
                        case TransportData data:
                            Emit(s._eventsOut, data.Data.ToString(Encoding.UTF8).TrimEnd('\n'), () => Pull(s._fromTransport));
                            break;
                        default:
                            _ready = false;
                            Pull(s._fromTransport);
                            break;
                    }
                }, onUpstreamFinish: CompleteStage);
                SetHandler(s._eventsOut, onPull: DoNothing);
            }

            public override void PreStart() => Pull(_s._fromTransport);

            private void PullCommands()
            {
                if (_ready && IsAvailable(_s._toTransport) && !HasBeenPulled(_s._commandsIn) && !IsClosed(_s._commandsIn))
                {
                    Pull(_s._commandsIn);
                }
            }
        }
    }
}
