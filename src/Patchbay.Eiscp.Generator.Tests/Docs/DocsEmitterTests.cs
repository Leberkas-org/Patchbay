using System.Text;
using Patchbay.Eiscp.Generator.Docs;
using Patchbay.Eiscp.Generator.Reading;

namespace Patchbay.Eiscp.Generator.Tests.Docs;

public class DocsEmitterTests
{
    [Fact]
    public void ChoiceCommandListsEnumMembers()
    {
        var spec = new CommandSpec
        {
            Zone = "main",
            Code = "PWR",
            Name = "system-power",
            Description = "System Power Command",
            Aliases = [],
            Values =
            [
                new ValueSpec { Key = "00", Names = ["standby"], Description = "sets System Standby", ModelSet = "set1" },
                new ValueSpec { Key = "01", Names = ["on"], Description = "sets System On", ModelSet = "set1" },
                new ValueSpec { Key = "QSTN", Names = ["query"], Description = "gets the status", ModelSet = "set1" }
            ]
        };

        var sb = new StringBuilder();
        DocsEmitter.EmitCommand(sb, spec);
        var md = sb.ToString();

        Assert.Contains("## System Power `PWR` {#pwr}", md);
        Assert.Contains("Send `SetSystemPower(SystemPower)`, ask with `SystemPowerQuery()`, receive `SystemPowerChanged`.", md);
        Assert.Contains("| `SystemPower.On` | sets System On |", md);
        Assert.DoesNotContain("QSTN", md);
        Assert.DoesNotContain("System Power Command", md);
    }

    [Fact]
    public void RangeCommandUsesLevelAndRawForOtherValues()
    {
        var spec = new CommandSpec
        {
            Zone = "zone2",
            Code = "ZVL",
            Name = "volume",
            Description = "Zone2 Volume Command",
            Aliases = [],
            Values =
            [
                new ValueSpec { Key = "0-100", Names = [], Description = "Volume 0 - 100", ModelSet = "set1", RangeMin = 0, RangeMax = 100 },
                new ValueSpec { Key = "UP", Names = ["up"], Description = "sets Volume Up", ModelSet = "set1" }
            ]
        };

        var sb = new StringBuilder();
        DocsEmitter.EmitCommand(sb, spec);
        var md = sb.ToString();

        Assert.Contains("Send `SetZone2Volume(int)`", md);
        Assert.Contains("receive `Zone2VolumeChanged`", md);
        Assert.Contains("| `0` to `100` | Volume 0 - 100 |", md);
        Assert.Contains("`RawEiscpCommand(\"ZVL\", \"UP\")`", md);
        Assert.Contains("Zone2 Volume Command", md);
    }

    [Fact]
    public void EscapesTableCharacters()
    {
        var spec = new CommandSpec
        {
            Zone = "main",
            Code = "XYZ",
            Name = "test",
            Description = "",
            Aliases = [],
            Values = [new ValueSpec { Key = "A{xx}", Names = [], Description = "a | b <c>", ModelSet = "set1" }]
        };

        var sb = new StringBuilder();
        DocsEmitter.EmitCommand(sb, spec);

        Assert.Contains("a \\| b &lt;c&gt;", sb.ToString());
    }
}
