namespace Patchbay.E3dc;

/// <summary>
/// The E3DC rejected the RSCP user or password. The connection closes and does not retry; it is reported as the inner
/// exception of the <see cref="PatchbayConnectionException"/> that ends the connection.
/// </summary>
public sealed class E3dcAuthenticationException(string message) : Exception(message);
