using Patchbay.Eiscp.Generator.Commands;
using Patchbay.Eiscp.Generator.Reading;

namespace Patchbay.Eiscp.Generator.Tests.Commands;

public class CommandEmitterTests
{
    [Fact]
    public void EmitsRangeCommand()
    {
        var spec = new CommandSpec
        {
            Zone = "main",
            Code = "MVL",
            Name = "master-volume",
            Description = "Master Volume Command",
            Aliases = ["volume"],
            Values =
            [
                new ValueSpec { Key = "0-200", Names = [], Description = "Volume 0-200", ModelSet = "set14", RangeMin = 0, RangeMax = 200 },
                new ValueSpec { Key = "QSTN", Names = ["query"], Description = "gets volume", ModelSet = "set1" }
            ]
        };

        var code = CommandEmitter.Emit(spec);

        Assert.Contains("public sealed record SetMasterVolume(int Level) : IEiscpCommand", code);
        Assert.Contains("public string Code => \"MVL\";", code);
        Assert.Contains("Level.ToString(\"X2\", CultureInfo.InvariantCulture)", code);
        Assert.Contains("public sealed record MasterVolumeQuery()", code);
        Assert.Contains("public string Parameter => \"QSTN\";", code);
    }

    [Fact]
    public void EmitsEnumCommandForFixedValues()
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
                new ValueSpec { Key = "00", Names = ["standby", "off"], Description = "standby", ModelSet = "set1" },
                new ValueSpec { Key = "01", Names = ["on"], Description = "on", ModelSet = "set1" },
                new ValueSpec { Key = "QSTN", Names = ["query"], Description = "query", ModelSet = "set1" }
            ]
        };

        var code = CommandEmitter.Emit(spec);

        Assert.Contains("public sealed record SetSystemPower(SystemPower Value) : IEiscpCommand", code);
        Assert.Contains("public string Code => \"PWR\";", code);
        Assert.Contains("public string Parameter => SystemPowerCodes.ToCode(Value);", code);
        Assert.Contains("public sealed record SystemPowerQuery()", code);
    }

    [Fact]
    public void EmitsZonePrefixedType()
    {
        var spec = new CommandSpec
        {
            Zone = "zone2",
            Code = "ZPW",
            Name = "power",
            Description = "Zone2 Power",
            Aliases = [],
            Values =
            [
                new ValueSpec { Key = "01", Names = ["on"], Description = "on", ModelSet = "set217" },
                new ValueSpec { Key = "QSTN", Names = ["query"], Description = "query", ModelSet = "set217" }
            ]
        };

        var code = CommandEmitter.Emit(spec);

        Assert.Contains("SetZone2Power", code);
        Assert.Contains("Zone2PowerQuery", code);
    }

    [Fact]
    public void HandlesDigitPrefixedNames()
    {
        var spec = new CommandSpec
        {
            Zone = "main",
            Code = "TGA",
            Name = "12v-trigger-a",
            Description = "12V Trigger A",
            Aliases = [],
            Values =
            [
                new ValueSpec { Key = "00", Names = ["off"], Description = "off", ModelSet = "set1" },
                new ValueSpec { Key = "QSTN", Names = ["query"], Description = "query", ModelSet = "set1" }
            ]
        };

        var code = CommandEmitter.Emit(spec);

        Assert.Contains("Set_12vTriggerA", code);
        Assert.Contains("_12vTriggerAQuery", code);
    }
}
