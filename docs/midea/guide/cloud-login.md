# Cloud Login

To communicate with a Midea AC over LAN, you need three pieces of information from the Midea cloud: **device ID**, **token**, and **key**. Patchbay.Midea includes clients for the two main Midea cloud platforms.

## MSmartHome (Recommended)

The MSmartHome app is the most common Midea cloud platform. Use `MSmartHomeClient`:

```csharp
using Patchbay.Midea.Cloud;

using var cloud = new MSmartHomeClient();
await cloud.LoginAsync("you@example.com", "your-password");

var devices = await cloud.GetDevicesAsync();
foreach (var d in devices)
    Console.WriteLine($"{d.Name}, ID: {d.Id}, Type: {d.Type}, Online: {d.Online}");

var creds = await cloud.GetTokenAsync(devices[0]);
// creds.Token and creds.Key are the byte arrays you need
```

::: warning Password Length
MSmartHome silently truncates passwords to 20 characters. If your password is longer than 20 characters, only the first 20 are used during authentication.
:::

## NetHome Plus

If you use the NetHome Plus (Midea Air) app:

```csharp
using Patchbay.Midea.Cloud;

using var cloud = new NetHomePlusClient();
await cloud.LoginAsync("you@example.com", "your-password");

var devices = await cloud.GetDevicesAsync();
var creds = await cloud.GetTokenAsync(devices[0]);
```

## Logging

Both cloud clients accept an optional `ILoggerFactory` to see API request/response details:

```csharp
var cloud = new MSmartHomeClient(loggerFactory: myLoggerFactory);
```

## Session Persistence

The cloud clients are stateless. They don't cache sessions to disk. If you want to avoid logging in on every app start, save `AccessToken`, `Uid`, `ApiUrl`, and `CloudDeviceId` after login and call `RestoreSession()` on the next start:

```csharp
// After login, save these values
var token = cloud.AccessToken;
var uid = cloud.Uid;

// On the next app start, restore without logging in
cloud.RestoreSession(savedAccessToken, savedUid, savedApiUrl, savedCloudDeviceId);
```

## Finding the Device IP

The cloud API gives you the device ID, token, and key, but not the local IP address. You need to find the AC on your network. Common approaches:

- Check your router's DHCP lease table
- Use a network scanner like `nmap -sP 192.168.1.0/24`
- The device typically listens on port **6444**
