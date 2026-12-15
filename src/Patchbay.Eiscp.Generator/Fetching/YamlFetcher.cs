namespace Patchbay.Eiscp.Generator.Fetching;

internal static class YamlFetcher
{
    public static async Task FetchAsync(string lockfilePath, string outputPath, CancellationToken ct = default)
    {
        var lockfile = await EiscpLockfile.LoadAsync(lockfilePath, ct);

        if (File.Exists(outputPath) && lockfile.VerifySha256(outputPath))
        {
            Console.WriteLine("YAML already exists and matches lockfile SHA256 — skipping download.");
            return;
        }

        var url = lockfile.ResolvedUrl;
        Console.WriteLine($"Downloading {url}...");

        using var http = new HttpClient();
        http.Timeout = TimeSpan.FromSeconds(30);

        byte[] data;
        try
        {
            data = await http.GetByteArrayAsync(url, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException(
                $"Failed to download eiscp-commands.yaml — are you offline? ({ex.Message})", ex);
        }

        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        await File.WriteAllBytesAsync(outputPath, data, ct);

        if (!lockfile.VerifySha256(outputPath))
        {
            var actual = EiscpLockfile.ComputeSha256(outputPath);
            File.Delete(outputPath);
            throw new InvalidOperationException(
                $"SHA256 mismatch! Expected {lockfile.Sha256} but got {actual}. " +
                "Either the lockfile is wrong or the download was tampered with.");
        }

        Console.WriteLine($"Downloaded and verified ({data.Length:N0} bytes).");
    }
}
