using Xunit;
using Patchbay.Eiscp.Commands;
using Patchbay.Eiscp.Events;
using Patchbay.Eiscp.Framing;

namespace Patchbay.Eiscp.Tests.Events;

public class TypedValueTests
{
    [Fact]
    public void EnumCommandSendsTheWireCode()
    {
        IEiscpCommand command = new SetSystemPower(SystemPower.On);

        Assert.Equal("PWR", command.Code);
        Assert.Equal("01", command.Parameter);
    }

    [Fact]
    public void InputSelectorSendsTheWireCode()
    {
        Assert.Equal("10", new SetInputSelector(InputSelector.Dvd).Parameter);
    }

    [Fact]
    public void KnownCodeBecomesEnumValue()
    {
        var evt = EiscpEventParser.Parse(new EiscpMessage("PWR", "00"));

        var power = Assert.IsType<SystemPowerChanged>(evt);
        Assert.Equal(SystemPower.Standby, power.Value);
        Assert.Equal("00", power.Raw);
    }

    [Fact]
    public void UnknownCodeKeepsTheRawValue()
    {
        var evt = EiscpEventParser.Parse(new EiscpMessage("PWR", "7F"));

        var power = Assert.IsType<SystemPowerChanged>(evt);
        Assert.Null(power.Value);
        Assert.Equal("7F", power.Raw);
        Assert.Equal("7F", power.Parameter);
    }

    [Fact]
    public void LevelCommandsStayNumbers()
    {
        var evt = EiscpEventParser.Parse(new EiscpMessage("MVL", "1E"));

        Assert.Equal(30, Assert.IsType<MasterVolumeChanged>(evt).Level);
    }
}
