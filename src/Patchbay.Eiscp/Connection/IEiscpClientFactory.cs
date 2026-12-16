namespace Patchbay.Eiscp.Connection;

public interface IEiscpClientFactory
{
    Task<IReadOnlyList<EiscpEndpoint>> DiscoverAsync(
        TimeSpan timeout,
        CancellationToken ct = default);

    IEiscpConnection Connect(EiscpEndpoint endpoint);

    /// <summary>Connects with explicit settings, for example to query the receiver's status after every connect.</summary>
    /// <param name="endpoint">The receiver.</param>
    /// <param name="options">Connection settings.</param>
    IEiscpConnection Connect(EiscpEndpoint endpoint, EiscpConnectionOptions options);
}
