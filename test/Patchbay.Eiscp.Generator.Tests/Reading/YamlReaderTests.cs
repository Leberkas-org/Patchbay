using Patchbay.Eiscp.Generator.Reading;

namespace Patchbay.Eiscp.Generator.Tests.Reading;

public class YamlReaderTests
{
    [Fact]
    public void ParsesSimpleCommand()
    {
        var yaml = """
            main:
              PWR:
                name: system-power
                description: System Power Command
                values:
                  '00':
                    name:
                    - standby
                    - 'off'
                    description: sets System Standby
                    models: set1
                  '01':
                    name: 'on'
                    description: sets System On
                    models: set1
                  QSTN:
                    name: query
                    description: gets the System Power Status
                    models: set1
                aliases:
                - power
            """;

        var commands = ParseYaml(yaml);

        Assert.Single(commands);
        var cmd = commands[0];
        Assert.Equal("main", cmd.Zone);
        Assert.Equal("PWR", cmd.Code);
        Assert.Equal("system-power", cmd.Name);
        Assert.Equal("System Power Command", cmd.Description);
        Assert.Equal(["power"], cmd.Aliases);
        Assert.Equal(3, cmd.Values.Count);
    }

    [Fact]
    public void ParsesEnumValues()
    {
        var yaml = """
            main:
              PWR:
                name: system-power
                description: System Power Command
                values:
                  '00':
                    name:
                    - standby
                    - 'off'
                    description: sets System Standby
                    models: set1
                  '01':
                    name: 'on'
                    description: sets System On
                    models: set1
                  QSTN:
                    name: query
                    description: gets the System Power Status
                    models: set1
            """;

        var commands = ParseYaml(yaml);
        var values = commands[0].Values;

        var standby = values[0];
        Assert.Equal("00", standby.Key);
        Assert.Equal(["standby", "off"], standby.Names);
        Assert.False(standby.IsRange);
        Assert.False(standby.IsQuery);

        var on = values[1];
        Assert.Equal("01", on.Key);
        Assert.Equal(["on"], on.Names);

        var query = values[2];
        Assert.Equal("QSTN", query.Key);
        Assert.True(query.IsQuery);
    }

    [Fact]
    public void ParsesRangeValues()
    {
        var yaml = """
            main:
              MVL:
                name: master-volume
                description: Master Volume Command
                values:
                  ? - 0
                    - 200
                  : description: Volume Level 0.0 - 100.0
                    models: set14
                  ? - 0
                    - 80
                  : description: Volume Level 0 - 80
                    models: set16
                  UP:
                    name: up
                    description: sets Volume Level Up
                    models: set1
                  QSTN:
                    name: query
                    description: gets the Volume Level
                    models: set1
                aliases:
                - volume
            """;

        var commands = ParseYaml(yaml);
        var values = commands[0].Values;

        var range200 = values[0];
        Assert.True(range200.IsRange);
        Assert.Equal(0, range200.RangeMin);
        Assert.Equal(200, range200.RangeMax);
        Assert.Equal("0-200", range200.Key);

        var range80 = values[1];
        Assert.True(range80.IsRange);
        Assert.Equal(0, range80.RangeMin);
        Assert.Equal(80, range80.RangeMax);
    }

    [Fact]
    public void ParsesMultipleZones()
    {
        var yaml = """
            main:
              PWR:
                name: system-power
                description: System Power Command
                values:
                  '01':
                    name: 'on'
                    description: sets System On
                    models: set1
            zone2:
              ZPW:
                name: power
                description: Zone2 Power Command
                values:
                  '01':
                    name: 'on'
                    description: sets Zone2 On
                    models: set217
            """;

        var commands = ParseYaml(yaml);

        Assert.Equal(2, commands.Count);
        Assert.Equal("main", commands[0].Zone);
        Assert.Equal("PWR", commands[0].Code);
        Assert.Equal("zone2", commands[1].Zone);
        Assert.Equal("ZPW", commands[1].Code);
    }

    [Fact]
    public void SkipsModelsets()
    {
        var yaml = """
            main:
              PWR:
                name: system-power
                description: System Power Command
                values:
                  '01':
                    name: 'on'
                    description: sets System On
                    models: set1
            modelsets:
              set1:
              - DHC-40.1
              - TX-NR818
            """;

        var commands = ParseYaml(yaml);

        Assert.Single(commands);
        Assert.Equal("PWR", commands[0].Code);
    }

    [Fact]
    public void ParsesMultiAliasNames()
    {
        var yaml = """
            main:
              SLI:
                name: input-selector
                description: Input Selector Command
                values:
                  '00':
                    name: [video1, vcr, dvr]
                    description: sets VIDEO1
                    models: set54
            """;

        var commands = ParseYaml(yaml);
        var value = commands[0].Values[0];

        Assert.Equal(["video1", "vcr", "dvr"], value.Names);
    }

    private static IReadOnlyList<CommandSpec> ParseYaml(string yaml)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, yaml);
            return YamlReader.ReadFromFile(path).Commands;
        }
        finally
        {
            File.Delete(path);
        }
    }
}
