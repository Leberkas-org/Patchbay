namespace Patchbay.Midea.Transport;

using System.Collections.Generic;
using System.Diagnostics;
using Akka;
using Akka.IO;
using Akka.Streams;
using Akka.Streams.Dsl;
using Akka.Streams.Stage;
using Microsoft.Extensions.Logging;
using Patchbay.Midea.Protocol;

/// <summary>
/// BidiFlow stage that handles the 8370 handshake and then encodes/decodes
/// Midea AC commands and responses over the encrypted TCP transport.
///
/// <code>
/// Commands (TaggedCommand) --> [Encode] --> ByteString --> TCP Out
///                                                          |
/// Responses (TaggedResponse) &lt;-- [Decode] &lt;-- ByteString &lt;-- TCP In
/// </code>
///
/// Phase 1 (Authenticating): On first pull from the TCP side, emits the 8370
/// handshake. Any upstream commands are buffered. When the handshake response
/// arrives, the TCP key is derived and the stage transitions to Phase 2.
///
/// Phase 2 (Ready): Encodes TaggedCommands into 8370-encrypted ByteStrings,
/// and decodes incoming ByteStrings into TaggedResponses (handling framing,
/// 8370 decrypt, 5A5A packet parsing, and 0xAA message parsing internally).
/// </summary>
internal sealed class MideaBidiStage
    : GraphStage<BidiShape<TaggedCommand, ByteString, ByteString, TaggedResponse>>
{
    private readonly byte[] _token;
    private readonly byte[] _key;
    private readonly ulong _deviceId;
    private readonly ILoggerFactory _loggerFactory;

    // Ports
    private readonly Inlet<TaggedCommand> _commandIn = new("MideaBidi.commandIn");
    private readonly Outlet<ByteString> _bytesOut = new("MideaBidi.bytesOut");
    private readonly Inlet<ByteString> _bytesIn = new("MideaBidi.bytesIn");
    private readonly Outlet<TaggedResponse> _responseOut = new("MideaBidi.responseOut");

    public MideaBidiStage(byte[] token, byte[] key, ulong deviceId, ILoggerFactory loggerFactory)
    {
        _token = token;
        _key = key;
        _deviceId = deviceId;
        _loggerFactory = loggerFactory;

        Shape = new BidiShape<TaggedCommand, ByteString, ByteString, TaggedResponse>(
            _commandIn, _bytesOut, _bytesIn, _responseOut);
    }

    public override BidiShape<TaggedCommand, ByteString, ByteString, TaggedResponse> Shape { get; }

    protected override GraphStageLogic CreateLogic(Attributes inheritedAttributes)
        => new Logic(this);

    /// <summary>
    /// Creates a <see cref="BidiFlow{TIn1,TOut1,TIn2,TOut2,TMat}"/> wrapping this stage.
    /// </summary>
    public static BidiFlow<TaggedCommand, ByteString, ByteString, TaggedResponse, NotUsed> Create(
        byte[] token, byte[] key, ulong deviceId, ILoggerFactory loggerFactory)
        => BidiFlow.FromGraph(new MideaBidiStage(token, key, deviceId, loggerFactory));

    // ── Logic ───────────────────────────────────────────────────────────

    private sealed class Logic : GraphStageLogic
    {
        private readonly MideaBidiStage _stage;
        private readonly V3Security _security;
        private readonly Queue<TaggedCommand> _commandBuffer = new();
        private readonly Queue<TaggedResponse> _responseBuffer = new();
        private readonly ILogger _logger;

        private byte[] _frameLeftover = [];
        private bool _authenticated;
        private bool _handshakeSent;
        private long _handshakeStartMs;

        // Track demand from downstream
        private bool _bytesOutPulled;
        private bool _responseOutPulled;

        public Logic(MideaBidiStage stage) : base(stage.Shape)
        {
            _stage = stage;
            _logger = stage._loggerFactory.CreateLogger<MideaBidiStage>();
            _security = new V3Security(stage._loggerFactory.CreateLogger<V3Security>());

            // ── commandIn handlers ─────────────────────────────────
            SetHandler(stage._commandIn, onPush: () =>
            {
                var cmd = Grab(stage._commandIn);

                if (!_authenticated || !_bytesOutPulled)
                {
                    _commandBuffer.Enqueue(cmd);
                    return;
                }

                PushCommand(cmd);
            },
            onUpstreamFinish: () =>
            {
                if (_commandBuffer.Count == 0 && IsClosed(stage._bytesIn))
                    CompleteStage();
            });

            // ── bytesOut handlers ──────────────────────────────────
            SetHandler(stage._bytesOut, onPull: () =>
            {
                _bytesOutPulled = true;

                if (!_handshakeSent)
                {
                    EmitHandshake();
                    return;
                }

                // If we have buffered commands to flush post-handshake
                if (_authenticated && _commandBuffer.Count > 0)
                {
                    FlushBufferedCommands();
                    return;
                }

                // Pull from command input if not already pulled
                if (!HasBeenPulled(_stage._commandIn) && !IsClosed(_stage._commandIn))
                    Pull(_stage._commandIn);
            });

            // ── bytesIn handlers ───────────────────────────────────
            SetHandler(stage._bytesIn, onPush: () =>
            {
                var bytes = Grab(stage._bytesIn);
                var data = ConcatBytes(_frameLeftover, bytes.ToArray());

                if (!_authenticated)
                {
                    ProcessHandshakeResponse(data);
                    return;
                }

                DecodeAndEmit(data);
            },
            onUpstreamFinish: () =>
            {
                // TCP closed. If command side is also done, complete.
                if (IsClosed(stage._commandIn))
                    CompleteStage();
                else
                    Complete(stage._responseOut);
            });

            // ── responseOut handlers ───────────────────────────────
            SetHandler(stage._responseOut, onPull: () =>
            {
                _responseOutPulled = true;

                // Try to emit from buffer
                if (_responseBuffer.Count > 0)
                {
                    Push(_stage._responseOut, _responseBuffer.Dequeue());
                    _responseOutPulled = false;
                    return;
                }

                // Pull more bytes from TCP if needed
                if (!HasBeenPulled(_stage._bytesIn) && !IsClosed(_stage._bytesIn))
                    Pull(_stage._bytesIn);
            });
        }

        // ── Handshake ──────────────────────────────────────────────

        private void EmitHandshake()
        {
            _handshakeStartMs = Stopwatch.GetTimestamp();
            _logger.LogDebug("Sending 8370 handshake");

            var handshakeBytes = _security.Encode8370(_stage._token, V3Security.MsgTypeHandshakeRequest);
            Push(_stage._bytesOut, ByteString.FromBytes(handshakeBytes));
            _handshakeSent = true;
            _bytesOutPulled = false;

            // Now we need to read the handshake response from TCP
            if (!HasBeenPulled(_stage._bytesIn) && !IsClosed(_stage._bytesIn))
                Pull(_stage._bytesIn);
        }

        private void ProcessHandshakeResponse(byte[] data)
        {
            // The handshake response is a single 8370 frame (msgType=1, not encrypted).
            // We parse it manually: [83 70 size(BE) 0x20 msgType] [counter(2)] [payload]
            // The 64-byte payload is passed to DeriveTcpKey.

            // Need at least 6 bytes for the header
            if (data.Length < 6)
            {
                // Incomplete, save and wait for more
                _frameLeftover = data;
                if (!HasBeenPulled(_stage._bytesIn) && !IsClosed(_stage._bytesIn))
                    Pull(_stage._bytesIn);
                return;
            }

            // Check if we have a complete frame
            var size = (data[2] << 8 | data[3]) + 8;
            if (data.Length < size)
            {
                _frameLeftover = data;
                if (!HasBeenPulled(_stage._bytesIn) && !IsClosed(_stage._bytesIn))
                    Pull(_stage._bytesIn);
                return;
            }

            // Extract the payload manually for handshake response:
            // Skip 6-byte header, 2-byte counter = payload starts at offset 8
            var payload = data[8..size];
            var remaining = data[size..];

            using var activity = MideaTelemetry.Source.StartActivity("midea.handshake");
            activity?.SetTag("midea.device_id", _stage._deviceId);

            try
            {
                _security.DeriveTcpKey(payload, _stage._key);
            }
            catch (Exception ex)
            {
                activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                FailStage(new MideaException($"Handshake failed: {ex.Message}"));
                return;
            }

            var elapsedMs = Stopwatch.GetElapsedTime(_handshakeStartMs).TotalMilliseconds;
            MideaTelemetry.HandshakeDuration.Record(elapsedMs);
            activity?.SetTag("midea.handshake.duration_ms", elapsedMs);

            _logger.LogInformation(
                "Handshake completed, TCP key derived for device {DeviceId} in {ElapsedMs:F1} ms",
                _stage._deviceId, elapsedMs);

            _authenticated = true;
            _frameLeftover = remaining;

            // Flush buffered commands
            if (_commandBuffer.Count > 0 && _bytesOutPulled)
                FlushBufferedCommands();
            else if (_bytesOutPulled && !HasBeenPulled(_stage._commandIn) && !IsClosed(_stage._commandIn))
                Pull(_stage._commandIn);

            // If there are leftover bytes from TCP, decode them
            if (_frameLeftover.Length > 0 && _responseOutPulled)
            {
                var leftover = _frameLeftover;
                _frameLeftover = [];
                DecodeAndEmit(leftover);
            }
            else if (_responseOutPulled && !HasBeenPulled(_stage._bytesIn) && !IsClosed(_stage._bytesIn))
            {
                Pull(_stage._bytesIn);
            }
        }

        // ── Command Encoding (Phase 2) ─────────────────────────────

        private void PushCommand(TaggedCommand cmd)
        {
            using var activity = MideaTelemetry.Source.StartActivity("midea.command.send");
            activity?.SetTag("midea.message_id", cmd.MessageId);
            activity?.SetTag("midea.command_type", cmd.Command.GetType().Name);

            var innerMsg = cmd.Command switch
            {
                QueryStateCommand => AcMessageBuilder.BuildQuery(),
                SetStateCommand set => AcMessageBuilder.BuildSet(set),
                _ => throw new NotSupportedException($"Unknown command: {cmd.Command.GetType().Name}")
            };

            var packet = PacketBuilder.Build(_stage._deviceId, innerMsg, cmd.MessageId);
            var encoded = _security.Encode8370(packet, V3Security.MsgTypeEncryptedRequest);

            _logger.LogDebug(
                "Sending command {CommandType} (messageId={MessageId}, encodedBytes={ByteCount})",
                cmd.Command.GetType().Name, cmd.MessageId, encoded.Length);

            MideaTelemetry.CommandsSent.Add(1);

            Push(_stage._bytesOut, ByteString.FromBytes(encoded));
            _bytesOutPulled = false;
        }

        private void FlushBufferedCommands()
        {
            if (_commandBuffer.Count > 0 && _bytesOutPulled)
            {
                var cmd = _commandBuffer.Dequeue();
                PushCommand(cmd);
            }

            // If there are still buffered commands, they'll be flushed on next bytesOut pull.
            // If buffer is now empty, pull more commands from upstream.
            if (_commandBuffer.Count == 0 && !HasBeenPulled(_stage._commandIn) && !IsClosed(_stage._commandIn))
                Pull(_stage._commandIn);
        }

        // ── Response Decoding (Phase 2) ─────────────────────────────

        private void DecodeAndEmit(byte[] data)
        {
            List<byte[]> packets;
            byte[] leftover;

            using var decodeActivity = MideaTelemetry.Source.StartActivity("midea.response.parse");

            try
            {
                (packets, leftover) = _security.Decode8370(data);
            }
            catch (Exception ex)
            {
                decodeActivity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                FailStage(new MideaException($"Decode8370 failed: {ex.Message}"));
                return;
            }

            _frameLeftover = leftover;

            foreach (var packet in packets)
            {
                var parsed = PacketBuilder.Parse(packet);
                if (parsed == null) continue;

                var (messageId, payload) = parsed.Value;
                var response = ParseAcMessage(payload);
                if (response == null) continue;

                var tagged = new TaggedResponse(messageId, response);

                MideaTelemetry.ResponsesReceived.Add(1);
                _logger.LogDebug(
                    "Received response {ResponseType} for messageId={MessageId}",
                    response.GetType().Name, messageId);

                if (_responseOutPulled)
                {
                    Push(_stage._responseOut, tagged);
                    _responseOutPulled = false;
                }
                else
                {
                    _responseBuffer.Enqueue(tagged);
                }
            }

            // Pull more bytes if downstream wants responses and we have no buffered ones
            if (_responseOutPulled && _responseBuffer.Count == 0
                && !HasBeenPulled(_stage._bytesIn) && !IsClosed(_stage._bytesIn))
            {
                Pull(_stage._bytesIn);
            }
        }

        // ── 0xAA Message Parsing ────────────────────────────────────

        /// <summary>
        /// Parse a decrypted 0xAA message into an <see cref="IMideaResponse"/>.
        /// Delegates to <see cref="AcResponseParser.Parse"/> for body decoding.
        /// </summary>
        private static IMideaResponse? ParseAcMessage(byte[] data)
        {
            if (data.Length < 12 || data[0] != 0xAA) return null;

            const int bodyStart = 10; // skip 10-byte header
            if (data.Length <= bodyStart + 1) return null;

            var bodyType = data[bodyStart];
            var body = data.AsSpan((bodyStart + 1)..^1); // skip body_type, remove checksum

            var state = AcResponseParser.Parse(bodyType, body);
            return state != null ? new StateResponse(state) : null;
        }

        // ── Helpers ─────────────────────────────────────────────────

        private static byte[] ConcatBytes(byte[] a, byte[] b)
        {
            if (a.Length == 0) return b;
            if (b.Length == 0) return a;
            var result = new byte[a.Length + b.Length];
            a.CopyTo(result, 0);
            b.CopyTo(result, a.Length);
            return result;
        }
    }
}
