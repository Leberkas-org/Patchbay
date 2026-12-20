<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="../../branding/homeconnect/logo-dark.svg">
    <img src="../../branding/homeconnect/logo.svg" alt="Patchbay HOMECONNECT" width="420">
  </picture>
</p>

# Patchbay.HomeConnect

Reactive [Akka.Streams](https://getakka.net/) client for the [Home Connect API](https://developer.home-connect.com/) (Bosch, Siemens, Neff, Gaggenau). It sends REST commands and receives live appliance events over server-sent events, using `HttpClient`.

Part of the **Patchbay** family of Akka.Streams protocol clients. Full documentation: [leberkas-org.github.io/Patchbay/homeconnect](https://leberkas-org.github.io/Patchbay/homeconnect/).

## Installation

```shell
dotnet add package Patchbay.HomeConnect
```

To host the OAuth callback as an endpoint of an ASP.NET Core app, also add [Patchbay.HomeConnect.AspNetCore](https://www.nuget.org/packages/Patchbay.HomeConnect.AspNetCore). Console and worker apps don't need it.

## Usage

```csharp
using Patchbay.HomeConnect;
using Patchbay.HomeConnect.Commands;

using var client = HomeConnectBuilder.Create()
    .UseSimulator()                              // or .UseProduction()
    .TokenProvider(ct => GetAccessTokenAsync(ct))
    .Build(actorSystem);

// Request-response
var appliances = await client.RequestAsync(new GetAppliancesCommand());
foreach (var a in appliances.Appliances)
    Console.WriteLine($"{a.HaId}: {a.Type}");

// Live events, resubscribed with backoff after a disconnect
await client.SendAsync(new SubscribeEventsCommand());
await foreach (var msg in client.Responses.ReadAllAsync())
{
    if (msg is HomeConnectEventMessage e)
        foreach (var item in e.Items)
            Console.WriteLine($"{e.HaId}: {item.Key} = {item.Value}");
}
```

## Access tokens

The token provider is called for every request and every (re)subscribe. Use any OAuth library, or the built-in authorization code flow:

```csharp
using Patchbay.HomeConnect.OAuth;

using var oauth = new HomeConnectAuthorizationCodeFlow(new HomeConnectOAuthOptions
{
    ClientId = "...",
    ClientSecret = "...",
    RedirectUri = new Uri("http://localhost:5099/oauth/callback"),
    TokenStore = new FileTokenStore(".tokens/token.json"),
});

await oauth.AuthorizeInteractiveAsync();   // only the first run needs the browser
```

Then pass `oauth.GetAccessTokenAsync` to `.TokenProvider(...)`. The flow receives the callback on its own `HttpListener`, or through a `CallbackReceiver` you supply.

## License

Apache-2.0
