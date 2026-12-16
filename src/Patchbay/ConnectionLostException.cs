namespace Patchbay;

/// <summary>A request was pending when its connection was lost or closed; it will not get a reply.</summary>
public sealed class ConnectionLostException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">What happened.</param>
    /// <param name="innerException">The underlying cause, if any.</param>
    public ConnectionLostException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
