using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Patchbay.Eiscp.Generator.Fetching;

internal sealed record EiscpLockfile(
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("commit")] string Commit,
    [property: JsonPropertyName("sha256")] string Sha256,
    [property: JsonPropertyName("fetched")] string Fetched)
{
    public string ResolvedUrl => Source.Replace("{commit}", Commit);

    public static async Task<EiscpLockfile> LoadAsync(string path, CancellationToken ct = default)
    {
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<EiscpLockfile>(stream, cancellationToken: ct)
               ?? throw new InvalidOperationException($"Failed to deserialize lockfile at {path}");
    }

    public async Task SaveAsync(string path, CancellationToken ct = default)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, this, options, ct);
    }

    public static string ComputeSha256(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        var hash = SHA256.HashData(stream);
        return Convert.ToHexString(hash);
    }

    public bool VerifySha256(string filePath)
    {
        var actual = ComputeSha256(filePath);
        return string.Equals(actual, Sha256, StringComparison.OrdinalIgnoreCase);
    }
}
