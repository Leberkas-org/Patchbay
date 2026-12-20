# Getting Started

## Prerequisites

- .NET 10.0 SDK or later
- A Home Connect developer account from [developer.home-connect.com](https://developer.home-connect.com/)

## Register an app

In the developer portal, create an application for the simulator and add `http://localhost:5099/oauth/callback` as a redirect URI. Note the client ID and the client secret.

## Install

```shell
dotnet add package Patchbay.HomeConnect
```

## Authorize and connect

```csharp
using Akka.Actor;
using Patchbay.HomeConnect;
using Patchbay.HomeConnect.Commands;
using Patchbay.HomeConnect.OAuth;

using var oauth = new HomeConnectAuthorizationCodeFlow(
    HomeConnectOAuthOptions.ForSimulator(clientId, new Uri("http://localhost:5099/oauth/callback"), clientSecret)
        with { TokenStore = new FileTokenStore(".tokens/token.json") });

// Opens the browser on the first run. Later runs use the stored refresh token.
await oauth.AuthorizeInteractiveAsync();

using var system = ActorSystem.Create("home");
using var client = HomeConnectBuilder.Create()
    .UseSimulator()
    .TokenProvider(oauth.GetAccessTokenAsync)
    .Build(system);

var appliances = await client.RequestAsync(new GetAppliancesCommand());
foreach (var a in appliances.Appliances)
    Console.WriteLine($"{a.HaId}: {a.Type}");
```

## Run the sample

The repo has a Blazor dashboard in `samples/Patchbay.HomeConnect.Sample`. Copy its `.env.example` to `.env`, fill in the client ID and secret, then start it from the repo root:

```shell
docker compose up --build homeconnect-sample
```

Open the authorization URL it prints. The tokens are kept in a Docker volume, so later runs skip that step.

## Next Steps

- [Usage Patterns](/homeconnect/usage-patterns): the ways to send commands and receive events
- [OAuth](/homeconnect/oauth): callback options and token stores
