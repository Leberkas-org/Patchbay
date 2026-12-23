# Getting started

## Set up RSCP on the device

RSCP is off until you give it a key, and you set it on the device's touchscreen, not in the portal. On the E3DC display, go to **Main Page**, **Personalize**, **User Profile**, find **RSCP Password** and set a key of at least 6 characters. That key encrypts every frame, so the library needs the same one. It is not your portal password.

You also log in with your [E3DC portal](https://s10.e3dc.com/) user name and password. The device checks them against the portal, so it needs internet access.

## Connect

```csharp
using Akka.Actor;
using Patchbay.E3dc;
using Patchbay.E3dc.Descriptors;
using Patchbay.E3dc.Messages;

var actorSystem = ActorSystem.Create("home");

await using var e3dc = new E3dcClientFactory(actorSystem).Connect("192.168.1.100", new E3dcConnectionOptions
{
    User = "you@example.com",
    Password = "your portal password",
    RscpKey = "the key set on the device"
});

var answer = await e3dc.SendAsync(RscpRequest.Create().Read(Ems.PowerPv, Ems.PowerHome));
```

`Connect` returns at once. Connecting and logging in happen in the background, and requests sent before that wait until the login is done.

## Settings

| Setting | Default | Meaning |
|---|---|---|
| `User`, `Password` | empty | The RSCP login. |
| `RscpKey` | empty | The key set on the device. |
| `ConnectReads` | none | Requests sent after every login, see [Polling](./polling#values-that-rarely-change). |
| `RequestTimeout` | 5 s | How long `SendAsync` waits for an answer. |
| `ReplyTimeout` | 15 s | After this the library stops waiting for an answer and moves on. |
| `Connection` | defaults | Reconnect and buffer settings, see [Connections](../guide/connections). |

The port is 5033. Pass another one as the last argument of `Connect` if your setup differs.

## When something is wrong

- **Wrong user or password.** The device rejects the login. The connection closes with an `E3dcAuthenticationException` as the inner exception and does not retry.
- **Wrong RSCP key.** The device's answers cannot be decrypted. The connection closes with an `E3dcProtocolException` that tells you to check the key, and does not retry.
- **Device unreachable or restarting.** The connection keeps reconnecting and logs in again once the device is back.

Both errors end the `Events` reader with a `PatchbayConnectionException`, so you see them where you read events.
