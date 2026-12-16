namespace Patchbay;

/// <summary>A connection failed for good, for example because reconnecting gave up. Names the endpoint.</summary>
public class PatchbayConnectionException : Exception
{
    /// <summary>Creates the exception for <paramref name="endpoint"/>.</summary>
    /// <param name="endpoint">The device endpoint, as <c>host:port</c>.</param>
    /// <param name="message">What happened.</param>
    /// <param name="innerException">The underlying cause, if any.</param>
    public PatchbayConnectionException(string endpoint, string message, Exception? innerException = null)
        : base($"Connection to {endpoint}: {message}", innerException)
    {
        Endpoint = endpoint;
    }

    /// <summary>The device endpoint, as <c>host:port</c>.</summary>
    public string Endpoint { get; }
}
