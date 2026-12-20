<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="../../branding/homeconnect/logo-dark.svg">
    <img src="../../branding/homeconnect/logo.svg" alt="Patchbay HOMECONNECT" width="420">
  </picture>
</p>

# Patchbay.HomeConnect.AspNetCore

Maps the Home Connect OAuth callback as an endpoint of your ASP.NET Core app, for [Patchbay.HomeConnect](https://www.nuget.org/packages/Patchbay.HomeConnect). Use it when the redirect from Home Connect has to reach your app, for example behind a reverse proxy or in a container.

Full documentation: [leberkas-org.github.io/Patchbay/homeconnect](https://leberkas-org.github.io/Patchbay/homeconnect/).

## Installation

```shell
dotnet add package Patchbay.HomeConnect.AspNetCore
```

## Usage

```csharp
using Patchbay.HomeConnect.AspNetCore;
using Patchbay.HomeConnect.OAuth;

var receiver = app.MapHomeConnectOAuthCallback("/oauth/callback");

using var oauth = new HomeConnectAuthorizationCodeFlow(new HomeConnectOAuthOptions
{
    ClientId = "...",
    RedirectUri = new Uri("https://my-app.example.com/oauth/callback"),
    CallbackReceiver = receiver,
});
```

## License

Apache-2.0
