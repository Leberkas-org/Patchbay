using Patchbay.Eiscp.Generator.Reading;

namespace Patchbay.Eiscp.Generator.Tests.Reading;

public class FullYamlParseTest
{
    private static string? FindYamlPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "tmp", "eiscp-commands.yaml");
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }
        return null;
    }

    [Fact]
    public void ParsesFullYamlWithoutErrors()
    {
        var yamlPath = FindYamlPath();
        if (yamlPath is null)
            return; // YAML not fetched yet — skip silently

        var (commands, _) = YamlReader.ReadFromFile(yamlPath);

        Assert.True(commands.Count > 200, $"Expected 200+ commands, got {commands.Count}");

        var zones = commands.Select(c => c.Zone).Distinct().ToList();
        Assert.Contains("main", zones);
        Assert.Contains("zone2", zones);

        foreach (var cmd in commands)
        {
            Assert.NotNull(cmd.Code);
            Assert.NotEmpty(cmd.Code);
            Assert.NotNull(cmd.Zone);
        }
    }
}
