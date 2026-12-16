namespace Patchbay.Midea.Cloud;

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// Client for the MSmartHome / MideaAir cloud API.
/// Authenticates, lists devices, and retrieves the token/key credentials
/// needed for local LAN communication via <see cref="MideaClientBuilder"/>.
/// </summary>
public sealed class MSmartHomeClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly ILogger<MSmartHomeClient> _logger;

    private const string DefaultApiUrl = "https://mp-prod.appsmb.com/mas/v5/app/proxy?alias=";
    private const string AppId = "1010";
    private const string AppKey = "ac21b9f9cbfe4ca5a88562ef25e2b768";
    private const string IotKey = "meicloud";
    private const string HmacKey = "PROD_VnoClJI9aikS8dyy";

    private static readonly string AuthBase = Convert.ToBase64String(
        Encoding.UTF8.GetBytes($"{AppKey}:{IotKey}"));

    private string _apiUrl = DefaultApiUrl;
    private string? _accessToken;
    private string? _uid;
    private string _cloudDeviceId = "";
    private byte[]? _aesKey;
    private byte[]? _aesIv;

    public bool IsLoggedIn => _accessToken != null;
    public string? AccessToken => _accessToken;
    public string? Uid => _uid;
    public string ApiUrl => _apiUrl;
    public string CloudDeviceId => _cloudDeviceId;

    public MSmartHomeClient(ILoggerFactory? loggerFactory = null, HttpClient? httpClient = null)
    {
        _logger = loggerFactory?.CreateLogger<MSmartHomeClient>() ?? NullLogger<MSmartHomeClient>.Instance;
        _http = httpClient ?? new HttpClient();
    }

    /// <summary>
    /// Restore a previously saved session instead of logging in again.
    /// </summary>
    public void RestoreSession(string accessToken, string uid, string apiUrl, string cloudDeviceId)
    {
        _accessToken = accessToken;
        _uid = uid;
        _apiUrl = apiUrl;
        _cloudDeviceId = cloudDeviceId;
    }

    public async Task LoginAsync(string email, string password)
    {
        _cloudDeviceId = ComputeCloudDeviceId(email);
        _apiUrl = DefaultApiUrl;

        try
        {
            var routeBody = MakeBody();
            routeBody["userType"] = "0";
            routeBody["userName"] = email;
            var routeResult = await PostAsync("/v1/multicloud/platform/user/route", routeBody);
            if (routeResult.TryGetProperty("masUrl", out var masUrl) && masUrl.GetString() is { } url)
                _apiUrl = url;
            _logger.LogDebug("Route resolved to {ApiUrl}", _apiUrl);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Route lookup failed, using default API URL");
        }

        var loginIdBody = MakeBody();
        loginIdBody["loginAccount"] = email;
        var loginIdResult = await PostAsync("/v1/user/login/id/get", loginIdBody);
        var loginId = loginIdResult.GetProperty("loginId").GetString()!;

        var iotData = MakeBody();
        iotData["loginAccount"] = email;
        iotData["loginId"] = loginId;
        iotData["password"] = EncryptPassword(loginId, password);
        iotData["iampwd"] = EncryptIamPassword(loginId, password);

        var loginBody = new JsonObject
        {
            ["iotData"] = iotData,
            ["data"] = new JsonObject
            {
                ["appKey"] = AppKey,
                ["deviceId"] = _cloudDeviceId,
                ["platform"] = "2"
            },
            ["stamp"] = DateTime.UtcNow.ToString("yyyyMMddHHmmss")
        };

        var loginResult = await PostAsync("/mj/user/login", loginBody);

        _uid = GetJsonString(loginResult, "uid");
        _accessToken = loginResult.TryGetProperty("mdata", out var mdata)
            ? GetJsonString(mdata, "accessToken")
            : GetJsonString(loginResult, "accessToken");

        var rootAccessToken = GetJsonString(loginResult, "accessToken");
        var randomData = GetJsonString(loginResult, "randomData");
        if (rootAccessToken != null && randomData != null)
            DeriveAesKeys(rootAccessToken, randomData);

        _logger.LogInformation("Login successful for {Email}, uid={Uid}", email, _uid);
    }

    public async Task<List<CloudDevice>> GetDevicesAsync()
    {
        var body = MakeBody();
        body["homegroupId"] = "";
        var result = await PostAsync("/v1/appliance/user/list/get", body);

        var devices = new List<CloudDevice>();
        foreach (var item in result.GetProperty("list").EnumerateArray())
        {
            var idProp = item.GetProperty("id");
            var id = idProp.ValueKind == JsonValueKind.String
                ? ulong.Parse(idProp.GetString()!)
                : idProp.GetUInt64();
            devices.Add(new CloudDevice
            {
                Id = id,
                Name = item.GetProperty("name").GetString() ?? "",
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

        var udpIds = new List<(string label, string udpId)>
        {
            ("6B-BE", ComputeUdpId(device.Id, byteCount: 6, bigEndian: true)),
            ("6B-LE", ComputeUdpId(device.Id, byteCount: 6, bigEndian: false)),
            ("8B-LE", ComputeUdpId(device.Id, byteCount: 8, bigEndian: false)),
        };

        if (!string.IsNullOrEmpty(device.Sn) && _aesKey != null && _aesIv != null)
        {
            try
            {
                var decryptedSn = AesDecryptToString(device.Sn, _aesKey, _aesIv);
                _logger.LogDebug("Decrypted device SN: {Sn}", decryptedSn);
                var snHash = SHA256.HashData(Encoding.ASCII.GetBytes(decryptedSn));
                var snXor = new byte[16];
                for (int i = 0; i < 16; i++) snXor[i] = (byte)(snHash[i] ^ snHash[i + 16]);
                udpIds.Add(("sn-dec", Convert.ToHexString(snXor).ToLowerInvariant()));
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "SN decryption failed");
            }
        }

        foreach (var (label, udpId) in udpIds)
        {
            var body = MakeBody();
            body["udpid"] = udpId;
            // The cloud answers 3004 "value is illegal" unless the appliance ID is sent along
            body["applianceCodes"] = device.Id.ToString();

            try
            {
                var result = await PostAsync("/v1/iot/secure/getToken", body);
                if (!result.TryGetProperty("tokenlist", out var tokenList))
                {
                    errors.Add($"{label}: no tokenlist");
                    continue;
                }

                if (FindToken(tokenList, udpId) is { } token)
                {
                    _logger.LogInformation("Retrieved token for device {DeviceId} via {Method}", device.Id, label);
                    return ParseCredentials(token);
                }

                errors.Add($"{label}: no token for this udpid");
            }
            catch (Exception ex)
            {
                errors.Add($"{label}: {ex.Message}");
            }
        }

        throw new MideaException($"Could not retrieve token: {string.Join(" | ", errors)}");
    }

    public void Logout()
    {
        _accessToken = null;
        _uid = null;
        _aesKey = null;
        _aesIv = null;
        _apiUrl = DefaultApiUrl;
    }

    // ── Internals ──────────────────────────────────────────

    private void DeriveAesKeys(string encryptedKey, string encryptedIv)
    {
        try
        {
            var keyDigest = Convert.ToHexString(
                SHA256.HashData(Encoding.ASCII.GetBytes(AppKey))).ToLowerInvariant();
            var tmpKey = Encoding.ASCII.GetBytes(keyDigest[..16]);
            var tmpIv = Encoding.ASCII.GetBytes(keyDigest[16..32]);

            _aesKey = Encoding.ASCII.GetBytes(AesDecryptToString(encryptedKey, tmpKey, tmpIv));
            _aesIv = Encoding.ASCII.GetBytes(AesDecryptToString(encryptedIv, tmpKey, tmpIv));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AES key derivation failed");
        }
    }

    private static string AesDecryptToString(string hexData, byte[] key, byte[] iv)
    {
        var data = Convert.FromHexString(hexData);
        using var aes = Aes.Create();
        aes.Key = key;
        return Encoding.ASCII.GetString(aes.DecryptCbc(data, iv, PaddingMode.PKCS7));
    }

    internal static JsonElement? FindToken(JsonElement tokenList, string udpId)
    {
        foreach (var token in tokenList.EnumerateArray())
        {
            if (token.TryGetProperty("udpId", out var id)
                && string.Equals(id.GetString(), udpId, StringComparison.OrdinalIgnoreCase))
                return token;
        }

        return null;
    }

    internal static DeviceCredentials ParseCredentials(JsonElement token) => new()
    {
        Token = Convert.FromHexString(token.GetProperty("token").GetString()!),
        Key = Convert.FromHexString(token.GetProperty("key").GetString()!)
    };

    private JsonObject MakeBody()
    {
        return new JsonObject
        {
            ["src"] = AppId,
            ["format"] = "2",
            ["stamp"] = DateTime.UtcNow.ToString("yyyyMMddHHmmss"),
            ["platformId"] = "1",
            ["deviceId"] = _cloudDeviceId,
            ["reqId"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(),
            ["uid"] = _uid != null ? JsonValue.Create(_uid) : null,
            ["clientType"] = "1",
            ["appId"] = AppId,
            ["language"] = "en_US"
        };
    }

    private async Task<JsonElement> PostAsync(string endpoint, JsonObject body)
    {
        var json = body.ToJsonString();
        var random = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var sign = ComputeSign(json, random);

        var request = new HttpRequestMessage(HttpMethod.Post, _apiUrl + endpoint);
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        request.Headers.Add("secretVersion", "1");
        request.Headers.Add("sign", sign);
        request.Headers.Add("random", random);
        request.Headers.Add("x-recipe-app", AppId);
        request.Headers.TryAddWithoutValidation("authorization", $"Basic {AuthBase}");

        if (_uid != null) request.Headers.Add("uid", _uid);
        if (_accessToken != null) request.Headers.Add("accessToken", _accessToken);

        _logger.LogDebug("POST {Endpoint}", endpoint);

        var response = await _http.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var responseBody = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseBody);
        var root = doc.RootElement.Clone();

        var codeProp = root.GetProperty("code");
        var code = codeProp.ValueKind == JsonValueKind.String
            ? int.Parse(codeProp.GetString()!)
            : codeProp.GetInt32();
        if (code != 0)
        {
            var msg = root.TryGetProperty("msg", out var m) ? m.GetString() : "Unknown error";
            throw new MideaException($"MSmartHome API error {code}: {msg}");
        }

        return root.TryGetProperty("data", out var data) ? data : root;
    }

    private static string ComputeSign(string bodyJson, string random)
    {
        var message = IotKey + bodyJson + random;
        return Convert.ToHexString(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(HmacKey),
            Encoding.UTF8.GetBytes(message))).ToLowerInvariant();
    }

    private static string EncryptPassword(string loginId, string password)
    {
        var pwHex = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password))).ToLowerInvariant();
        return Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(loginId + pwHex + AppKey))).ToLowerInvariant();
    }

    private static string EncryptIamPassword(string loginId, string password)
    {
        var md5Hex = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(password))).ToLowerInvariant();
        var md5Hex2 = Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(md5Hex))).ToLowerInvariant();
        return Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(loginId + md5Hex2 + AppKey))).ToLowerInvariant();
    }

    internal static string ComputeCloudDeviceId(string email)
    {
        return Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes($"Hello, {email}!"))).ToLowerInvariant()[..16];
    }

    internal static string ComputeUdpId(ulong deviceId, int byteCount, bool bigEndian)
    {
        var buf = new byte[8];
        if (bigEndian)
            BinaryPrimitives.WriteUInt64BigEndian(buf, deviceId);
        else
            BinaryPrimitives.WriteUInt64LittleEndian(buf, deviceId);

        var bytesId = bigEndian ? buf[(8 - byteCount)..] : buf[..byteCount];
        var digest = SHA256.HashData(bytesId);
        for (var i = 0; i < 16; i++)
            digest[i] ^= digest[i + 16];

        return Convert.ToHexString(digest.AsSpan(0, 16)).ToLowerInvariant();
    }

    private static string? GetJsonString(JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var val)) return null;
        return val.ValueKind == JsonValueKind.String ? val.GetString() : val.GetRawText();
    }

    public void Dispose() => _http.Dispose();
}
