namespace Patchbay.Midea.Cloud;

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// Client for the NetHome Plus (Midea Air) cloud API.
/// Authenticates, lists devices, and retrieves the token/key credentials
/// needed for local LAN communication via <see cref="MideaClientBuilder"/>.
/// </summary>
public sealed class NetHomePlusClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly ILogger<NetHomePlusClient> _logger;

    private const string BaseUrl = "https://mapp.appsmb.com";
    private const string AppId = "1017";
    private const string AppKey = "3742e9e5842d4ad59c2db887e12449f9";

    private string? _accessToken;
    private string? _sessionId;
    private string? _uid;
    private string _cloudDeviceId = "";

    public bool IsLoggedIn => _accessToken != null;
    public string? AccessToken => _accessToken;
    public string? SessionId => _sessionId;
    public string? Uid => _uid;
    public string CloudDeviceId => _cloudDeviceId;

    public NetHomePlusClient(ILoggerFactory? loggerFactory = null, HttpClient? httpClient = null)
    {
        _logger = loggerFactory?.CreateLogger<NetHomePlusClient>() ?? NullLogger<NetHomePlusClient>.Instance;
        _http = httpClient ?? new HttpClient();
    }

    /// <summary>
    /// Restore a previously saved session instead of logging in again.
    /// </summary>
    public void RestoreSession(string accessToken, string sessionId, string uid, string cloudDeviceId)
    {
        _accessToken = accessToken;
        _sessionId = sessionId;
        _uid = uid;
        _cloudDeviceId = cloudDeviceId;
    }

    public async Task LoginAsync(string email, string password)
    {
        _cloudDeviceId = MSmartHomeClient.ComputeCloudDeviceId(email);

        var loginIdBody = MakeBody();
        loginIdBody["loginAccount"] = email;
        var loginIdResult = await PostAsync("/v1/user/login/id/get", loginIdBody);
        var loginId = loginIdResult.GetProperty("loginId").GetString()!;

        var loginBody = MakeBody();
        loginBody["loginAccount"] = email;
        loginBody["password"] = EncryptPassword(loginId, password);
        var loginResult = await PostAsync("/v1/user/login", loginBody);

        _accessToken = loginResult.GetProperty("accessToken").GetString();
        _uid = loginResult.TryGetProperty("userId", out var uid) ? uid.GetString() : null;
        _sessionId = loginResult.TryGetProperty("sessionId", out var sid) ? sid.GetString() : null;

        _logger.LogInformation("Login successful for {Email}, uid={Uid}", email, _uid);
    }

    public async Task<List<CloudDevice>> GetDevicesAsync()
    {
        var body = MakeBody();
        var result = await PostAsync("/v1/appliance/user/list/get", body);

        var devices = new List<CloudDevice>();
        foreach (var item in result.GetProperty("list").EnumerateArray())
        {
            var idStr = item.GetProperty("id").GetString() ?? item.GetProperty("id").GetRawText();
            devices.Add(new CloudDevice
            {
                Id = ulong.Parse(idStr),
                Name = item.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                Type = item.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "",
                ModelNumber = item.TryGetProperty("modelNumber", out var m) ? m.GetString() ?? "" : "",
                Sn = item.TryGetProperty("sn", out var s) ? s.GetString() ?? "" : "",
                Online = item.TryGetProperty("onlineCode", out var o) && o.GetString() == "1"
            });
        }

        _logger.LogInformation("Found {Count} devices", devices.Count);
        return devices;
    }

    public async Task<DeviceCredentials> GetTokenAsync(CloudDevice device)
    {
        var errors = new List<string>();

        foreach (var bigEndian in new[] { true, false })
        {
            var udpId = MSmartHomeClient.ComputeUdpId(device.Id, byteCount: 6, bigEndian: bigEndian);
            var body = MakeBody();
            body["udpid"] = udpId;
            body["applianceCodes"] = device.Id.ToString();

            try
            {
                var result = await PostAsync("/v1/iot/secure/getToken", body);
                if (!result.TryGetProperty("tokenlist", out var tokenList))
                {
                    errors.Add($"{(bigEndian ? "BE" : "LE")}: no tokenlist");
                    continue;
                }

                if (MSmartHomeClient.FindToken(tokenList, udpId) is { } token)
                {
                    _logger.LogInformation("Retrieved token for device {DeviceId}", device.Id);
                    return MSmartHomeClient.ParseCredentials(token);
                }

                errors.Add($"{(bigEndian ? "BE" : "LE")}: no token for this udpid");
            }
            catch (Exception ex)
            {
                errors.Add($"{(bigEndian ? "BE" : "LE")}: {ex.Message}");
            }
        }

        throw new MideaException($"Could not retrieve token: {string.Join(" | ", errors)}");
    }

    public void Logout()
    {
        _accessToken = null;
        _sessionId = null;
        _uid = null;
    }

    // ── Internals ──────────────────────────────────────────

    private Dictionary<string, string> MakeBody()
    {
        var body = new Dictionary<string, string>
        {
            ["src"] = AppId,
            ["format"] = "2",
            ["stamp"] = DateTime.UtcNow.ToString("yyyyMMddHHmmss"),
            ["deviceId"] = _cloudDeviceId,
            ["reqId"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(),
            ["clientType"] = "1",
            ["appId"] = AppId,
        };

        if (_sessionId != null)
            body["sessionId"] = _sessionId;

        return body;
    }

    private async Task<JsonElement> PostAsync(string endpoint, Dictionary<string, string> body)
    {
        var sign = ComputeSign(endpoint, body);
        body["sign"] = sign;

        var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl + endpoint);
        request.Content = new FormUrlEncodedContent(body);

        if (_uid != null) request.Headers.Add("uid", _uid);
        if (_accessToken != null) request.Headers.Add("accessToken", _accessToken);

        _logger.LogDebug("POST {Endpoint}", endpoint);

        var response = await _http.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var responseBody = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseBody);
        var root = doc.RootElement.Clone();

        var errorCode = root.TryGetProperty("errorCode", out var ec)
            ? (ec.ValueKind == JsonValueKind.String ? int.Parse(ec.GetString()!) : ec.GetInt32())
            : root.TryGetProperty("code", out var c)
                ? (c.ValueKind == JsonValueKind.String ? int.Parse(c.GetString()!) : c.GetInt32())
                : -1;

        if (errorCode != 0)
        {
            var msg = root.TryGetProperty("msg", out var m) ? m.GetString() : "Unknown error";
            throw new MideaException($"NetHome Plus error {errorCode}: {msg}");
        }

        return root.TryGetProperty("result", out var result)
            ? result
            : root.TryGetProperty("data", out var data)
                ? data
                : root;
    }

    private static string ComputeSign(string endpoint, Dictionary<string, string> body)
    {
        var payload = string.Join("&", body.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value}"));
        return Convert.ToHexString(SHA256.HashData(
            Encoding.ASCII.GetBytes(endpoint + payload + AppKey))).ToLowerInvariant();
    }

    private static string EncryptPassword(string loginId, string password)
    {
        var pwHex = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(password))).ToLowerInvariant();
        return Convert.ToHexString(SHA256.HashData(
            Encoding.ASCII.GetBytes(loginId + pwHex + AppKey))).ToLowerInvariant();
    }

    public void Dispose() => _http.Dispose();
}
