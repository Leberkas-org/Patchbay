# Cloud API

Cloud clients retrieve the device credentials (token + key) needed for local LAN communication. You only need to use these once — save the credentials for future use.

## `MSmartHomeClient`

Client for the MSmartHome cloud platform (most common).

```csharp
public sealed class MSmartHomeClient : IDisposable
{
    public MSmartHomeClient(ILoggerFactory? loggerFactory = null, HttpClient? httpClient = null);

    public bool IsLoggedIn { get; }
    public string? AccessToken { get; }
    public string? Uid { get; }
    public string ApiUrl { get; }
    public string CloudDeviceId { get; }

    public Task LoginAsync(string email, string password);
    public Task<List<CloudDevice>> GetDevicesAsync();
    public Task<DeviceCredentials> GetTokenAsync(CloudDevice device);
    public void RestoreSession(string accessToken, string uid, string apiUrl, string cloudDeviceId);
    public void Logout();
}
```

## `NetHomePlusClient`

Client for the NetHome Plus / Midea Air cloud platform.

```csharp
public sealed class NetHomePlusClient : IDisposable
{
    public NetHomePlusClient(ILoggerFactory? loggerFactory = null, HttpClient? httpClient = null);

    public bool IsLoggedIn { get; }
    public string? AccessToken { get; }
    public string? SessionId { get; }
    public string? Uid { get; }
    public string CloudDeviceId { get; }

    public Task LoginAsync(string email, string password);
    public Task<List<CloudDevice>> GetDevicesAsync();
    public Task<DeviceCredentials> GetTokenAsync(CloudDevice device);
    public void RestoreSession(string accessToken, string sessionId, string uid, string cloudDeviceId);
    public void Logout();
}
```

## `CloudDevice`

Represents a device registered in the Midea cloud.

```csharp
public sealed record CloudDevice
{
    public ulong Id { get; init; }
    public string Name { get; init; }
    public string Type { get; init; }
    public string ModelNumber { get; init; }
    public string Sn { get; init; }
    public bool Online { get; init; }
}
```

## `DeviceCredentials`

Token and key needed for local LAN authentication.

```csharp
public sealed record DeviceCredentials
{
    public byte[] Token { get; init; }
    public byte[] Key { get; init; }
}
```
