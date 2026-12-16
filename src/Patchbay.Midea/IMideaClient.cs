namespace Patchbay.Midea;

using System.Threading.Channels;

public interface IMideaClient : IDisposable
{
    ChannelReader<IMideaResponse> Responses { get; }
    bool TrySend(IMideaCommand command);
    ValueTask SendAsync(IMideaCommand command, CancellationToken ct = default);
    Task<IMideaResponse> RequestAsync(IMideaCommand command, CancellationToken ct = default);
}
