using Patchbay.E3dc.Messages;
using Patchbay.E3dc.Protocol;
using Patchbay.E3dc.Tags;
using Patchbay.E3dc;
using Xunit;

namespace Patchbay.E3dc.Tests;

public class RscpResponseExtensionsTests
{
    [Fact]
    public void ToEmsPowerSnapshot_parses_ems_items()
    {
        var items = new[]
        {
            MakeInt32Item(RscpTag.EMS_POWER_PV, 3500),
            MakeInt32Item(RscpTag.EMS_POWER_BAT, -1200),
            MakeInt32Item(RscpTag.EMS_POWER_GRID, 0),
            MakeInt32Item(RscpTag.EMS_POWER_HOME, 2300),
            MakeInt32Item(RscpTag.EMS_POWER_ADD, 0),
            MakeFloatItem(RscpTag.EMS_BAT_SOC, 85.5f),
            MakeFloatItem(RscpTag.EMS_AUTARKY, 92.3f),
            MakeFloatItem(RscpTag.EMS_SELF_CONSUMPTION, 78.1f),
        };
        var response = new RscpDataResponse(items, default);

        var snapshot = response.ToEmsPowerSnapshot();

        Assert.NotNull(snapshot);
        Assert.Equal(3500, snapshot!.PvWatts);
        Assert.Equal(-1200, snapshot.BatteryWatts);
        Assert.Equal(85.5f, snapshot.Soc, 0.01f);
    }

    [Fact]
    public void ToEmsPowerSnapshot_rounds_percentages_to_one_decimal()
    {
        var items = new[]
        {
            MakeFloatItem(RscpTag.EMS_BAT_SOC, 85.5f),
            MakeFloatItem(RscpTag.EMS_AUTARKY, BitConverter.UInt32BitsToSingle(0x00000258)),
            MakeFloatItem(RscpTag.EMS_SELF_CONSUMPTION, BitConverter.UInt32BitsToSingle(0x42C7FFFB)),
        };
        var response = new RscpDataResponse(items, default);

        var snapshot = response.ToEmsPowerSnapshot();

        Assert.NotNull(snapshot);
        Assert.Equal(85.5f, snapshot!.Soc);
        Assert.Equal(0f, snapshot.Autarky);
        Assert.Equal(100f, snapshot.SelfConsumption);
    }

    [Fact]
    public void ToEmsPowerSnapshot_returns_null_when_no_ems_tags()
    {
        var response = new RscpDataResponse([], default);
        Assert.Null(response.ToEmsPowerSnapshot());
    }

    [Fact]
    public void ToBatterySnapshot_parses_bat_items()
    {
        var items = new[]
        {
            MakeFloatItem(RscpTag.BAT_RSOC, 90.0f),
            MakeFloatItem(RscpTag.BAT_MODULE_VOLTAGE, 48.2f),
            MakeFloatItem(RscpTag.BAT_CURRENT, -5.1f),
            MakeInt32Item(RscpTag.BAT_CHARGE_CYCLES, 312),
            MakeInt32Item(RscpTag.BAT_STATUS_CODE, 0),
            MakeInt32Item(RscpTag.BAT_ERROR_CODE, 0),
        };
        var response = new RscpDataResponse(items, default);

        var snapshot = response.ToBatterySnapshot();

        Assert.NotNull(snapshot);
        Assert.Equal(90.0f, snapshot!.Rsoc, 0.01f);
        Assert.Equal(312, snapshot.ChargeCycles);
    }

    private static RscpDataItem MakeInt32Item(RscpTag tag, int value)
        => new((uint)tag, RscpDataType.Int32, BitConverter.GetBytes(value));

    private static RscpDataItem MakeFloatItem(RscpTag tag, float value)
        => new((uint)tag, RscpDataType.Float32, BitConverter.GetBytes(value));
}
