using Patchbay.Eiscp.Generator.Enums;
using Patchbay.Eiscp.Generator.Reading;

namespace Patchbay.Eiscp.Generator.Tests.Enums;

public class EnumEmitterTests
{
    private static CommandSpec Spec(params ValueSpec[] values) => new()
    {
        Zone = "main",
        Code = "PWR",
        Name = "system-power",
        Description = "System Power Command",
        Aliases = [],
        Values = values
    };

    private static ValueSpec Value(string key, params string[] names) =>
        new() { Key = key, Names = names, Description = "d", ModelSet = "set1" };

    [Fact]
    public void FixedValuesAreAChoice()
    {
        var spec = Spec(Value("00", "standby", "off"), Value("01", "on"), Value("QSTN", "query"));

        Assert.Equal(CommandKind.Choice, CommandClassifier.Classify(spec));
    }

    [Fact]
    public void PlaceholderValuesAreText()
    {
        var spec = Spec(Value("B{xx}", "bass"), Value("UP", "up"));

        Assert.Equal(CommandKind.Text, CommandClassifier.Classify(spec));
    }

    [Fact]
    public void LowercasePlaceholdersAreText()
    {
        Assert.False(CommandClassifier.IsFixed("mm:ss"));
        Assert.False(CommandClassifier.IsFixed("nnnn"));
        Assert.True(CommandClassifier.IsFixed("P/P"));
        Assert.True(CommandClassifier.IsFixed("01"));
    }

    [Fact]
    public void EmitsEnumAndMapping()
    {
        var code = EnumEmitter.Emit(Spec(Value("00", "standby", "off"), Value("01", "on"), Value("QSTN", "query")));

        Assert.Contains("public enum SystemPower", code);
        Assert.Contains("    Standby,", code);
        Assert.Contains("    On,", code);
        Assert.Contains("SystemPower.Standby => \"00\",", code);
        Assert.Contains("\"01\" => SystemPower.On,", code);
        Assert.DoesNotContain("QSTN", code);
    }

    [Fact]
    public void DuplicateNamesGetDistinctMembers()
    {
        var members = CommandClassifier.Members(Spec(Value("29", "usb"), Value("2A", "usb"), Value("2B", "usb")))
            .Select(m => m.Member)
            .ToList();

        Assert.Equal(3, members.Distinct().Count());
        Assert.Equal("Usb", members[0]);
    }

    [Fact]
    public void ValuesWithoutNamesUseTheirCode()
    {
        var members = CommandClassifier.Members(Spec(Value("00"), Value("UP")))
            .Select(m => m.Member)
            .ToList();

        Assert.Equal(["_00", "UP"], members);
    }
}
