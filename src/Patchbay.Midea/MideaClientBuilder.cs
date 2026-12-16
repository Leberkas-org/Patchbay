namespace Patchbay.Midea;

using System.Threading.Channels;
using Akka.Actor;
using Akka.Streams.Dsl;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

public sealed class MideaClientBuilder
{
    private string _host = "";
    private int _port = 6444;
    private ulong _deviceId;
    private byte[] _token = [];
    private byte[] _key = [];
    private ILoggerFactory? _loggerFactory;

    public MideaClientBuilder Host(string host) { _host = host; return this; }
    public MideaClientBuilder Port(int port) { _port = port; return this; }
    public MideaClientBuilder DeviceId(ulong id) { _deviceId = id; return this; }
    public MideaClientBuilder Token(byte[] token) { _token = token; return this; }
    public MideaClientBuilder Key(byte[] key) { _key = key; return this; }

    private MideaClientBuilder() { }

    public static MideaClientBuilder Create() => new();

    /// <summary>
    /// Provide an <see cref="ILoggerFactory"/> so the library emits structured log
    /// output. If omitted, all logging is a no-op.
    /// </summary>
    public MideaClientBuilder LoggerFactory(ILoggerFactory factory) { _loggerFactory = factory; return this; }

    public IMideaClient Build(ActorSystem system, int commandCapacity = 64)
    {
        var commands = Channel.CreateBounded<TaggedCommand>(commandCapacity);
        var responses = Channel.CreateUnbounded<TaggedResponse>();

        var tcpFlow = system.TcpStream().OutgoingConnection(_host, _port);

        var loggerFactory = _loggerFactory ?? NullLoggerFactory.Instance;

        var actor = system.ActorOf(Props.Create(() =>
            new StreamOwnerActor(
                commands.Reader, responses.Writer,
                tcpFlow,
                _token, _key, _deviceId,
                loggerFactory)));

        return new MideaClient(commands.Writer, responses.Reader, actor);
    }
}
