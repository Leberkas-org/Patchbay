namespace Patchbay.Midea;

using System.Collections.Concurrent;
using System.Threading.Channels;
using Akka.Actor;

internal sealed class MideaClient : IMideaClient
{
    private readonly ChannelWriter<TaggedCommand> _commands;
    private readonly IActorRef _streamOwner;
    private readonly ConcurrentDictionary<uint, TaskCompletionSource<IMideaResponse>> _pending = new();
    private readonly Channel<IMideaResponse> _userChannel = Channel.CreateUnbounded<IMideaResponse>();
    private uint _messageId;

    public ChannelReader<IMideaResponse> Responses => _userChannel.Reader;

    internal MideaClient(
        ChannelWriter<TaggedCommand> commands,
        ChannelReader<TaggedResponse> streamOutput,
        IActorRef streamOwner)
    {
        _commands = commands;
        _streamOwner = streamOwner;
        _ = Task.Run(() => Dispatch(streamOutput));
    }

    public bool TrySend(IMideaCommand command) =>
        _commands.TryWrite(new TaggedCommand(NextId(), command));

    public ValueTask SendAsync(IMideaCommand command, CancellationToken ct = default) =>
        _commands.WriteAsync(new TaggedCommand(NextId(), command), ct);

    public async Task<IMideaResponse> RequestAsync(IMideaCommand command, CancellationToken ct = default)
    {
        var id = NextId();
        var tcs = new TaskCompletionSource<IMideaResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;

        try
        {
            await _commands.WriteAsync(new TaggedCommand(id, command), ct);
            await using var reg = ct.Register(() => tcs.TrySetCanceled());
            return await tcs.Task;
        }
        finally
        {
            _pending.TryRemove(id, out _);
        }
    }

    private async Task Dispatch(ChannelReader<TaggedResponse> streamOutput)
    {
        await foreach (var tagged in streamOutput.ReadAllAsync())
        {
            if (_pending.TryRemove(tagged.MessageId, out var tcs))
            {
                tcs.TrySetResult(tagged.Response);
                continue;
            }

            _userChannel.Writer.TryWrite(tagged.Response);
        }

        _userChannel.Writer.TryComplete();
    }

    public void Dispose()
    {
        _commands.TryComplete();
        _streamOwner.Tell(PoisonPill.Instance);
    }

    private uint NextId() => Interlocked.Increment(ref _messageId);
}
