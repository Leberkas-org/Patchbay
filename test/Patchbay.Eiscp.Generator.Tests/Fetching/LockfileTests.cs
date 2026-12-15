using Patchbay.Eiscp.Generator.Fetching;

namespace Patchbay.Eiscp.Generator.Tests.Fetching;

public class LockfileTests
{
    [Fact]
    public async Task LoadAsync_DeserializesAllFields()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, """
                {
                  "source": "https://example.com/{commit}/file.yaml",
                  "commit": "abc123",
                  "sha256": "DEADBEEF",
                  "fetched": "2026-05-24"
                }
                """);

            var lockfile = await EiscpLockfile.LoadAsync(path);

            Assert.Equal("https://example.com/{commit}/file.yaml", lockfile.Source);
            Assert.Equal("abc123", lockfile.Commit);
            Assert.Equal("DEADBEEF", lockfile.Sha256);
            Assert.Equal("2026-05-24", lockfile.Fetched);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task SaveAsync_Roundtrips()
    {
        var original = new EiscpLockfile(
            Source: "https://example.com/{commit}/file.yaml",
            Commit: "abc123",
            Sha256: "CAFEBABE",
            Fetched: "2026-01-01");

        var path = Path.GetTempFileName();
        try
        {
            await original.SaveAsync(path);
            var loaded = await EiscpLockfile.LoadAsync(path);

            Assert.Equal(original.Source, loaded.Source);
            Assert.Equal(original.Commit, loaded.Commit);
            Assert.Equal(original.Sha256, loaded.Sha256);
            Assert.Equal(original.Fetched, loaded.Fetched);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ResolvedUrl_SubstitutesCommit()
    {
        var lockfile = new EiscpLockfile(
            Source: "https://raw.githubusercontent.com/owner/repo/{commit}/file.yaml",
            Commit: "abc123def",
            Sha256: "",
            Fetched: "");

        Assert.Equal(
            "https://raw.githubusercontent.com/owner/repo/abc123def/file.yaml",
            lockfile.ResolvedUrl);
    }

    [Fact]
    public void VerifySha256_ReturnsTrueForMatchingFile()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "hello world");
            var expectedHash = EiscpLockfile.ComputeSha256(path);

            var lockfile = new EiscpLockfile("", "", expectedHash, "");

            Assert.True(lockfile.VerifySha256(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void VerifySha256_ReturnsFalseForMismatch()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "hello world");
            var lockfile = new EiscpLockfile("", "", "WRONG_HASH", "");

            Assert.False(lockfile.VerifySha256(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
