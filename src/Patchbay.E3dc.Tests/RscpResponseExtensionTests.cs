using System.Buffers.Binary;
using Patchbay.E3dc.Messages;
using Patchbay.E3dc.Protocol;
using Patchbay.E3dc.Tags;
using Patchbay.E3dc;
using Xunit;

namespace Patchbay.E3dc.Tests;

public class RscpResponseExtensionTests
{
    private static RscpDataItem FloatItem(RscpTag tag, float value)
    {
        var buf = new byte[4];
        BinaryPrimitives.WriteSingleLittleEndian(buf, value);
        return new RscpDataItem((uint)tag, RscpDataType.Float32, buf);
    }

    private static RscpDataItem DoubleItem(RscpTag tag, double value)
    {
        var buf = new byte[8];
        BinaryPrimitives.WriteDoubleLittleEndian(buf, value);
        return new RscpDataItem((uint)tag, RscpDataType.Double64, buf);
    }

    private static RscpDataItem Int32Item(RscpTag tag, int value)
    {
        var buf = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(buf, value);
        return new RscpDataItem((uint)tag, RscpDataType.Int32, buf);
    }

    private static RscpDataItem BoolItem(RscpTag tag, bool value)
        => new((uint)tag, RscpDataType.Bool, new[] { (byte)(value ? 1 : 0) });

    [Fact]
    public void ToInverterSnapshot_parses_flat_PVI_response()
    {
        var response = new RscpDataResponse([
            FloatItem(RscpTag.PVI_AC_POWER, 983f),
            FloatItem(RscpTag.PVI_AC_VOLTAGE, 232.4f),
            FloatItem(RscpTag.PVI_DC_POWER, 2920f),
            FloatItem(RscpTag.PVI_DC_VOLTAGE, 380.5f),
            FloatItem(RscpTag.PVI_DC_CURRENT, 7.68f),
            FloatItem(RscpTag.PVI_AC_FREQUENCY, 50.01f),
        ], default);

        var snap = response.ToInverterSnapshot();
        Assert.NotNull(snap);
        Assert.Equal(983f, snap!.AcPowerL1, 0.1f);
        Assert.Equal(232.4f, snap.AcVoltageL1, 0.1f);
        Assert.Equal(2920f, snap.DcPower, 0.1f);
        Assert.Equal(380.5f, snap.DcVoltage, 0.1f);
        Assert.Equal(7.68f, snap.DcCurrent, 0.1f);
        Assert.Equal(50.01f, snap.Frequency, 0.01f);
    }

    [Fact]
    public void ToInverterSnapshot_returns_null_when_no_PVI_tags()
    {
        var response = new RscpDataResponse([
            FloatItem(RscpTag.EMS_POWER_PV, 1000f),
        ], default);
        Assert.Null(response.ToInverterSnapshot());
    }

    [Fact]
    public void ToPowerMeterSnapshot_parses_flat_PM_response()
    {
        var response = new RscpDataResponse([
            FloatItem(RscpTag.PM_POWER_L1, -12f),
            FloatItem(RscpTag.PM_POWER_L2, 3f),
            FloatItem(RscpTag.PM_POWER_L3, 9f),
            FloatItem(RscpTag.PM_VOLTAGE_L1, 232.1f),
            FloatItem(RscpTag.PM_VOLTAGE_L2, 231.5f),
            FloatItem(RscpTag.PM_VOLTAGE_L3, 232.8f),
            DoubleItem(RscpTag.PM_ENERGY_L1, 1247.3),
            DoubleItem(RscpTag.PM_ENERGY_L2, 1189.7),
            DoubleItem(RscpTag.PM_ENERGY_L3, 1203.1),
        ], default);

        var snap = response.ToPowerMeterSnapshot();
        Assert.NotNull(snap);
        Assert.Equal(-12f, snap!.PowerL1, 0.1f);
        Assert.Equal(3f, snap.PowerL2, 0.1f);
        Assert.Equal(9f, snap.PowerL3, 0.1f);
        Assert.Equal(232.1f, snap.VoltageL1, 0.1f);
        Assert.Equal(1247.3, snap.EnergyL1, 0.1);
        Assert.Equal(1189.7, snap.EnergyL2, 0.1);
    }

    [Fact]
    public void ToPowerMeterSnapshot_returns_null_when_no_PM_tags()
    {
        var response = new RscpDataResponse([
            FloatItem(RscpTag.EMS_POWER_PV, 1000f),
        ], default);
        Assert.Null(response.ToPowerMeterSnapshot());
    }

    [Fact]
    public void ToInverterSnapshot_handles_container_wrapped_values()
    {
        // Real E3DC wraps each PVI value in a container: {PVI_INDEX, VALUE_TAG(Float32)}
        var acPower = RscpDataItem.CreateContainer((uint)RscpTag.PVI_AC_POWER, [
            new RscpDataItem((uint)RscpTag.PVI_INDEX, RscpDataType.UInt16, BitConverter.GetBytes((ushort)0)),
            FloatItem((RscpTag)0x02040005, 965f),
        ]);
        var dcPower = RscpDataItem.CreateContainer((uint)RscpTag.PVI_DC_POWER, [
            new RscpDataItem((uint)RscpTag.PVI_INDEX, RscpDataType.UInt16, BitConverter.GetBytes((ushort)0)),
            FloatItem((RscpTag)0x02040005, 1756f),
        ]);
        var freq = RscpDataItem.CreateContainer((uint)RscpTag.PVI_AC_FREQUENCY, [
            new RscpDataItem((uint)RscpTag.PVI_INDEX, RscpDataType.UInt16, BitConverter.GetBytes((ushort)0)),
            FloatItem((RscpTag)0x02040005, 50.05f),
        ]);

        var pviData = RscpDataItem.CreateContainer((uint)RscpTag.PVI_DATA, [
            new RscpDataItem((uint)RscpTag.PVI_INDEX, RscpDataType.UInt16, BitConverter.GetBytes((ushort)0)),
            acPower, dcPower, freq,
        ]);

        var response = new RscpDataResponse([pviData], default);
        var snap = response.ToInverterSnapshot();
        Assert.NotNull(snap);
        Assert.Equal(965f, snap!.AcPowerL1, 0.1f);
        Assert.Equal(1756f, snap.DcPower, 0.1f);
        Assert.Equal(50.05f, snap.Frequency, 0.01f);
    }

    [Fact]
    public void ToDcdcSnapshot_parses_flat_DCDC_response()
    {
        var response = new RscpDataResponse([
            FloatItem(RscpTag.DCDC_I_BAT, 12.5f),
            FloatItem(RscpTag.DCDC_U_BAT, 48.2f),
            FloatItem(RscpTag.DCDC_P_BAT, 603f),
        ], default);

        var snap = response.ToDcdcSnapshot();
        Assert.NotNull(snap);
        Assert.Equal(12.5f, snap!.BatteryCurrent, 0.1f);
        Assert.Equal(48.2f, snap.BatteryVoltage, 0.1f);
        Assert.Equal(603f, snap.BatteryPower, 0.1f);
    }

    [Fact]
    public void ToDcdcSnapshot_returns_null_when_no_DCDC_tags()
    {
        var response = new RscpDataResponse([
            FloatItem(RscpTag.EMS_POWER_PV, 1000f),
        ], default);
        Assert.Null(response.ToDcdcSnapshot());
    }

    [Fact]
    public void ToEmergencyPowerSnapshot_parses_EP_response()
    {
        var response = new RscpDataResponse([
            BoolItem(RscpTag.EP_IS_READY_FOR_SWITCH, true),
            BoolItem(RscpTag.EP_IS_GRID_CONNECTED, true),
            BoolItem(RscpTag.EP_IS_ISLAND_GRID, false),
        ], default);

        var snap = response.ToEmergencyPowerSnapshot();
        Assert.NotNull(snap);
        Assert.True(snap!.IsReadyForSwitch);
        Assert.True(snap.IsGridConnected);
        Assert.False(snap.IsIslandGrid);
    }

    [Fact]
    public void ToEmergencyPowerSnapshot_returns_null_when_no_EP_tags()
    {
        var response = new RscpDataResponse([
            FloatItem(RscpTag.EMS_POWER_PV, 1000f),
        ], default);
        Assert.Null(response.ToEmergencyPowerSnapshot());
    }

    [Fact]
    public void ToWallboxSnapshot_parses_WB_response()
    {
        var response = new RscpDataResponse([
            DoubleItem(RscpTag.WB_ENERGY_ALL, 12345.6),
            DoubleItem(RscpTag.WB_ENERGY_SOLAR, 9876.5),
            Int32Item(RscpTag.WB_STATUS, 1),
            Int32Item(RscpTag.WB_ERROR_CODE, 0),
            Int32Item(RscpTag.WB_MODE, 4),
            FloatItem(RscpTag.WB_PM_POWER_L1, 3680f),
            FloatItem(RscpTag.WB_PM_POWER_L2, 3650f),
            FloatItem(RscpTag.WB_PM_POWER_L3, 3700f),
        ], default);

        var snap = response.ToWallboxSnapshot();
        Assert.NotNull(snap);
        Assert.Equal(12345.6, snap!.EnergyAll, 0.1);
        Assert.Equal(9876.5, snap.EnergySolar, 0.1);
        Assert.Equal(1, snap.Status);
        Assert.Equal(0, snap.ErrorCode);
        Assert.Equal(4, snap.Mode);
        Assert.Equal(3680f, snap.PowerL1, 0.1f);
        Assert.Equal(3650f, snap.PowerL2, 0.1f);
        Assert.Equal(3700f, snap.PowerL3, 0.1f);
    }

    [Fact]
    public void ToWallboxSnapshot_returns_null_when_no_WB_tags()
    {
        var response = new RscpDataResponse([
            FloatItem(RscpTag.EMS_POWER_PV, 1000f),
        ], default);
        Assert.Null(response.ToWallboxSnapshot());
    }
}
