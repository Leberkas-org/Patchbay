# OAuth

Every request and every (re)subscribe asks the builder's token provider for an access token. The provider is the place to refresh tokens.

## Bring your own token

Use any OAuth library and pass a function that returns a current access token:

```csharp
.TokenProvider(ct => myAuthClient.GetAccessTokenAsync(ct))
```

## Built-in authorization code flow

`HomeConnectAuthorizationCodeFlow` runs the authorization code flow, stores the tokens and refreshes the access token before it expires.

```csharp
using var oauth = new HomeConnectAuthorizationCodeFlow(new HomeConnectOAuthOptions
{
    ClientId = "...",
    ClientSecret = "...",
    RedirectUri = new Uri("http://localhost:5099/oauth/callback"),
    TokenStore = new FileTokenStore(".tokens/token.json"),
});

await oauth.AuthorizeInteractiveAsync();
```

`HomeConnectOAuthOptions.ForSimulator(...)` sets the simulator's endpoints. `InMemoryTokenStore` is the default store. `FileTokenStore` keeps the tokens across restarts, and you can implement `IPersistedTokenStore` for anything else.

`AuthorizeInteractiveAsync` opens the browser unless `OpenBrowser` is `false`. `OnAuthorizeUrlReady` hands you the URL to show it yourself.

## When a token can't be obtained

OAuth failures throw `HomeConnectOAuthException`, with the OAuth `Error` code (such as `invalid_grant`), `ErrorDescription` and the token endpoint's `StatusCode`. `RequiresAuthorization` tells you whether the user has to authorize again, because the refresh token was rejected or there is none. Rate limits and server errors leave it `false`, so retrying later can work.

```csharp
try
{
    var token = await oauth.GetAccessTokenAsync(ct);
}
catch (HomeConnectOAuthException ex) when (ex.RequiresAuthorization)
{
    await oauth.AuthorizeInteractiveAsync(ct);
}
```

When the client's token provider throws during a request, `RequestAsync` fails with a `HomeConnectApiException` whose `InnerException` is the `HomeConnectOAuthException`.

## Receiving the callback

### Own listener (default)

Without further settings, the flow starts an `HttpListener` on the redirect URI's port for the duration of the authorization. This works in console and worker apps and needs no ASP.NET Core. Set `BindToAllInterfaces` when it runs in a container.

### Endpoint in an ASP.NET Core app

When the redirect has to reach your web app, for example behind a reverse proxy, add `Patchbay.HomeConnect.AspNetCore`:

```shell
dotnet add package Patchbay.HomeConnect.AspNetCore
```

Map the callback and pass the result to the flow as its `CallbackReceiver`:

```csharp
using Patchbay.HomeConnect.AspNetCore;

var receiver = app.MapHomeConnectOAuthCallback("/oauth/callback");

var options = new HomeConnectOAuthOptions
{
    ClientId = "...",
    RedirectUri = new Uri("https://my-app.example.com/oauth/callback"),
    CallbackReceiver = receiver,
};
```

`CallbackReceiver` is a plain `Func<Uri, CancellationToken, Task<AuthorizationCode>>`, so any other host can supply its own.
