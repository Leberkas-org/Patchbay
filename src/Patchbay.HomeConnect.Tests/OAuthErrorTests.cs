using System.Net;
using System.Text;
using Patchbay.HomeConnect.OAuth;
using Shouldly;
using Xunit;

namespace Patchbay.HomeConnect.Tests;

public sealed class OAuthErrorTests
{
    private static HomeConnectAuthorizationCodeFlow CreateFlow(
        IPersistedTokenStore store, HttpStatusCode status, string body)
        => new(
            new HomeConnectOAuthOptions
            {
                ClientId = "test-client",
                RedirectUri = new Uri("http://localhost:5099/oauth/callback"),
                TokenEndpoint = new Uri("https://auth.example.com/token"),
                OpenBrowser = false,
                TokenStore = store,
            },
            new HttpClient(new StubHandler(status, body)));

    private static async Task<IPersistedTokenStore> ExpiredTokenStore()
    {
        var store = new InMemoryTokenStore();
        await store.SaveAsync(
            new PersistedToken("old-access", "old-refresh", DateTimeOffset.UtcNow.AddHours(-1)),
            CancellationToken.None);
        return store;
    }

    [Fact]
    public async Task Rejected_refresh_token_requires_authorization()
    {
        using var flow = CreateFlow(await ExpiredTokenStore(), HttpStatusCode.BadRequest,
            """{ "error": "invalid_grant", "error_description": "invalid refresh_token" }""");

        var ex = await Should.ThrowAsync<HomeConnectOAuthException>(() => flow.GetAccessTokenAsync());

        ex.Error.ShouldBe("invalid_grant");
        ex.ErrorDescription.ShouldBe("invalid refresh_token");
        ex.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ex.RequiresAuthorization.ShouldBeTrue();
        ex.ShouldBeAssignableTo<InvalidOperationException>();
    }

    [Fact]
    public async Task Rate_limited_refresh_does_not_require_authorization()
    {
        using var flow = CreateFlow(await ExpiredTokenStore(), HttpStatusCode.TooManyRequests,
            """{ "error": "429", "error_description": "The rate limit for refresh token requests was reached." }""");

        var ex = await Should.ThrowAsync<HomeConnectOAuthException>(() => flow.GetAccessTokenAsync());

        ex.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        ex.RequiresAuthorization.ShouldBeFalse();
    }

    [Fact]
    public async Task Error_body_that_is_not_json_still_carries_the_status()
    {
        using var flow = CreateFlow(await ExpiredTokenStore(), HttpStatusCode.BadGateway, "<html>bad gateway</html>");

        var ex = await Should.ThrowAsync<HomeConnectOAuthException>(() => flow.GetAccessTokenAsync());

        ex.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        ex.Error.ShouldBeNull();
        ex.RequiresAuthorization.ShouldBeFalse();
    }

    [Fact]
    public async Task Missing_refresh_token_requires_authorization()
    {
        using var flow = CreateFlow(new InMemoryTokenStore(), HttpStatusCode.OK, "{}");

        var ex = await Should.ThrowAsync<HomeConnectOAuthException>(() => flow.GetAccessTokenAsync());

        ex.RequiresAuthorization.ShouldBeTrue();
        ex.StatusCode.ShouldBeNull();
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
    }
}
