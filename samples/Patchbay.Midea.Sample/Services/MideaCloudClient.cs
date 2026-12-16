namespace Patchbay.Midea.Sample.Services;

using System.Text.Json;
using Patchbay.Midea.Cloud;

/// <summary>
/// Thin wrapper around <see cref="MSmartHomeClient"/> that adds
/// file-based session caching for the sample app.
/// </summary>
public sealed class MideaCloudClient : IDisposable
{
    private static readonly string CachePath = Path.Combine(
        Environment.GetEnvironmentVariable("MIDEA_DATA_DIR") ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Patchbay.Midea"),
        "session.json");

    private readonly MSmartHomeClient _inner;

    public bool IsLoggedIn => _inner.IsLoggedIn;
    public string? DiagInfo { get; private set; }

    public MideaCloudClient(MSmartHomeClient inner)
    {
        _inner = inner;
    }

    public void TryRestoreSession()
    {
        try
        {
            if (!File.Exists(CachePath)) return;
            var doc = JsonDocument.Parse(File.ReadAllText(CachePath));
            var root = doc.RootElement;
            _inner.RestoreSession(
                root.GetProperty("accessToken").GetString()!,
                root.GetProperty("uid").GetString()!,
                root.GetProperty("apiUrl").GetString() ?? "",
                root.GetProperty("cloudDeviceId").GetString() ?? "");
            DiagInfo = "Restored cached session";
        }
        catch
        {
            // Ignore corrupt cache
        }
    }

    private void SaveSession()
    {
        var dir = Path.GetDirectoryName(CachePath)!;
        Directory.CreateDirectory(dir);
        File.WriteAllText(CachePath, JsonSerializer.Serialize(new
        {
            accessToken = _inner.AccessToken,
            uid = _inner.Uid,
            apiUrl = _inner.ApiUrl,
            cloudDeviceId = _inner.CloudDeviceId
        }));
    }

    public async Task LoginAsync(string email, string password)
    {
        await _inner.LoginAsync(email, password);
        DiagInfo = $"Logged in, uid={_inner.Uid}";
        SaveSession();
    }

    public Task<List<CloudDevice>> GetDevicesAsync() => _inner.GetDevicesAsync();

    public Task<DeviceCredentials> GetTokenAsync(CloudDevice device) => _inner.GetTokenAsync(device);

    public void Logout()
    {
        _inner.Logout();
        try { File.Delete(CachePath); } catch { }
    }

    public void Dispose() => _inner.Dispose();
}
