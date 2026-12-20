using System.Net;

namespace Patchbay.HomeConnect.OAuth;

/// <summary>
/// An OAuth step of the Home Connect authorization code flow failed: the authorize callback
/// returned an error, the token endpoint rejected a request, or there is no refresh token to use.
/// Derives from <see cref="InvalidOperationException"/>, so existing handlers keep catching it.
/// </summary>
public sealed class HomeConnectOAuthException : InvalidOperationException
{
    public HomeConnectOAuthException(
        string message,
        string? error = null,
        string? errorDescription = null,
        HttpStatusCode? statusCode = null,
        bool? requiresAuthorization = null)
        : base(message)
    {
        Error = error;
        ErrorDescription = errorDescription;
        StatusCode = statusCode;
        RequiresAuthorization = requiresAuthorization ?? error == "invalid_grant";
    }

    /// <summary>The OAuth error code, such as <c>invalid_grant</c> (RFC 6749), when the server sent one.</summary>
    public string? Error { get; }

    /// <summary>The server's <c>error_description</c>, when it sent one.</summary>
    public string? ErrorDescription { get; }

    /// <summary>HTTP status of the token endpoint response. Null for errors that did not come from it.</summary>
    public HttpStatusCode? StatusCode { get; }

    /// <summary>
    /// True when retrying cannot help and the user has to authorize again: the refresh token was
    /// rejected (expired or revoked) or there is none. False for transient failures such as rate limits.
    /// </summary>
    public bool RequiresAuthorization { get; }
}
