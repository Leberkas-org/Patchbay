namespace Patchbay.Midea;

using System.Threading.Channels;
using Akka.Actor;
using Akka.IO;
using Akka.Streams;
using Akka.Streams.Dsl;
using Tcp = Akka.Streams.Dsl.Tcp;
using Microsoft.Extensions.Logging;
using Patchbay.Midea.Transport;

internal sealed class StreamOwnerActor : ReceiveActor
{
    private sealed record PipelineDied(Exception? Error);

    private static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(3);

    private readonly ChannelWriter<TaggedResponse> _responseWriter;
    private readonly Flow<ByteString, ByteString, Task<Tcp.OutgoingConnection>> _tcpFlow;
    private readonly byte[] _token;
    private readonly byte[] _key;
    private readonly ulong _deviceId;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<StreamOwnerActor> _logger;
    private readonly IMaterializer _mat;

    private ISourceQueueWithComplete<TaggedCommand>? _commandQueue;
    private bool _connected;

    public StreamOwnerActor(
        ChannelReader<TaggedCommand> commandReader,
        ChannelWriter<TaggedResponse> responseWriter,
        Flow<ByteString, ByteString, Task<Tcp.OutgoingConnection>> tcpFlow,
        byte[] token, byte[] key, ulong deviceId,
        ILoggerFactory loggerFactory)
    {
        _responseWriter = responseWriter;
        _tcpFlow = tcpFlow;
        _token = token;
        _key = key;
        _deviceId = deviceId;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<StreamOwnerActor>();
        _mat = Context.Materializer();

        Receive<TaggedCommand>(OnCommand);
        Receive<PipelineDied>(OnPipelineDied);

        PumpCommandChannel(commandReader);
        Connect();
    }

    private void OnCommand(TaggedCommand cmd)
    {
        if (!_connected)
        {
            _logger.LogInformation("Reconnecting to device {DeviceId} (triggered by command)", _deviceId);
            Connect();
        }

        _commandQueue?.OfferAsync(cmd);
    }

    private void OnPipelineDied(PipelineDied msg)
    {
        _connected = false;
        _commandQueue = null;

        if (msg.Error != null)
            _logger.LogWarning(msg.Error, "Connection lost to device {DeviceId}", _deviceId);
        else
            _logger.LogInformation("Connection to device {DeviceId} closed", _deviceId);
    }

    private void Connect()
    {
        try
        {
            _logger.LogInformation("Connecting to device {DeviceId}", _deviceId);

            var bidi = MideaBidiStage.Create(_token, _key, _deviceId, _loggerFactory);
            var self = Self;

            var tcpWithTimeout = _tcpFlow.IdleTimeout(IdleTimeout);

            var (queue, done) = Source.Queue<TaggedCommand>(64, OverflowStrategy.DropNew)
                .Via(bidi.Join(tcpWithTimeout))
                .ToMaterialized(
                    Sink.ForEach<TaggedResponse>(r => _responseWriter.TryWrite(r)),
                    Keep.Both)
                .Run(_mat);

            _commandQueue = queue;
            _connected = true;

            done.ContinueWith(t =>
                self.Tell(new PipelineDied(t.Exception?.InnerException)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to device {DeviceId}", _deviceId);
            _connected = false;
            _commandQueue = null;
        }
    }

    private void PumpCommandChannel(ChannelReader<TaggedCommand> reader)
    {
        var self = Self;
        _ = Task.Run(async () =>
        {
            await foreach (var cmd in reader.ReadAllAsync())
                self.Tell(cmd);
        });
    }

    protected override void PostStop()
    {
        _commandQueue?.Complete();
        _responseWriter.TryComplete();
        base.PostStop();
    }
}
