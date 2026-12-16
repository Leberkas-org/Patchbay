namespace Patchbay.Midea.Sample.Services;

using System.Text.Json;
using Patchbay.Midea.Cloud;
using CloudNetHomePlusClient = Patchbay.Midea.Cloud.NetHomePlusClient;

/// <summary>
/// Thin wrapper around <see cref="CloudNetHomePlusClient"/> that adds
/// file-based session caching for the sample app. It also caches the device
/// token and key, whichever cloud they came from.
/// </summary>
public sealed class NetHomePlusClient : IDisposable
{
    private static readonly string CacheDir = Path.Combine(
        Environment.GetEnvironmentVariable("MIDEA_DATA_DIR") ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Patchbay.Midea"));

    private readonly CloudNetHomePlusClient _inner;

    public bool IsLoggedIn => _inner.IsLoggedIn;
    public string? DiagInfo { get; private set; }
    public string? CachedEmail { get; private set; }
    public DeviceCredentials? CachedCredentials { get; private set; }
    public ulong CachedDeviceId { get; private set; }

    public NetHomePlusClient(CloudNetHomePlusClient inner)
    {
        _inner = inner;
    }

    public void TryRestoreSession()
    {
        try
        {
            var path = Path.Combine(CacheDir, "nethome-session.json");
            if (!File.Exists(path)) return;
            var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            _inner.RestoreSession(
                root.GetProperty("accessToken").GetString()!,
                root.GetProperty("sessionId").GetString()!,
                root.GetProperty("uid").GetString()!,
                root.GetProperty("cloudDeviceId").GetString() ?? "");
            CachedEmail = root.GetProperty("email").GetString();
            DiagInfo = "Restored cached session";
        }
        catch { /* ignore corrupt cache */ }

        try
        {
            var path = Path.Combine(CacheDir, "device-credentials.json");
            if (!File.Exists(path)) return;
            var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            CachedCredentials = new DeviceCredentials
            {
                Token = Convert.FromHexString(root.GetProperty("token").GetString()!),
                Key = Convert.FromHexString(root.GetProperty("key").GetString()!)
            };
            CachedDeviceId = root.GetProperty("deviceId").GetUInt64();
        }
        catch { CachedCredentials = null; }
    }

    private void SaveSession(string email)
    {
        Directory.CreateDirectory(CacheDir);
        File.WriteAllText(Path.Combine(CacheDir, "nethome-session.json"),
            JsonSerializer.Serialize(new
            {
                accessToken = _inner.AccessToken,
                sessionId = _inner.SessionId,
                uid = _inner.Uid,
                cloudDeviceId = _inner.CloudDeviceId,
                email
            }));
        CachedEmail = email;
    }

    public void SaveDeviceCredentials(ulong deviceId, DeviceCredentials creds)
    {
        Directory.CreateDirectory(CacheDir);
        File.WriteAllText(Path.Combine(CacheDir, "device-credentials.json"),
            JsonSerializer.Serialize(new
            {
                deviceId,
                token = Convert.ToHexString(creds.Token),
                key = Convert.ToHexString(creds.Key)
            }));
        CachedCredentials = creds;
        CachedDeviceId = deviceId;
    }

    public async Task LoginAsync(string email, string password)
    {
        await _inner.LoginAsync(email, password);
        DiagInfo = $"Logged in, uid={_inner.Uid}";
        SaveSession(email);
    }

    public Task<List<CloudDevice>> GetDevicesAsync() => _inner.GetDevicesAsync();

    public Task<DeviceCredentials> GetTokenAsync(CloudDevice device) => _inner.GetTokenAsync(device);

    public void Logout()
    {
        _inner.Logout();
        try { File.Delete(Path.Combine(CacheDir, "nethome-session.json")); } catch { }
    }

    public void Dispose() => _inner.Dispose();
}
