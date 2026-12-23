using Patchbay.E3dc.Messages;
using Patchbay.E3dc.Protocol;
using Patchbay.E3dc.Tags;
using Xunit;
using D = Patchbay.E3dc.Descriptors;

namespace Patchbay.E3dc.Tests;

public class RscpRequestTests
{
    [Fact]
    public void Read_single_tag_creates_one_item_with_None_type()
    {
        var request = RscpRequest.Create()
            .Read(D.Ems.PowerPv);

        var items = request.BuildItems();
        Assert.Single(items);
        Assert.Equal((uint)RscpTag.EMS_REQ_POWER_PV, items[0].Tag);
        Assert.Equal(RscpDataType.None, items[0].DataType);
        Assert.Equal(0, items[0].Value.Length);
    }

    [Fact]
    public void Read_multiple_tags_via_params()
    {
        var request = RscpRequest.Create()
            .Read(D.Ems.PowerPv, D.Ems.PowerBat, D.Ems.BatSoc);

        var items = request.BuildItems();
        Assert.Equal(3, items.Count());
        Assert.Equal((uint)RscpTag.EMS_REQ_POWER_PV, items[0].Tag);
        Assert.Equal((uint)RscpTag.EMS_REQ_POWER_BAT, items[1].Tag);
        Assert.Equal((uint)RscpTag.EMS_REQ_BAT_SOC, items[2].Tag);
    }

    [Fact]
    public void Write_int_creates_Int32_item()
    {
        var request = RscpRequest.Create()
            .Write(D.Ems.SetPowerValue, 1500);

        var items = request.BuildItems();
        Assert.Single(items);
        Assert.Equal((uint)RscpTag.EMS_REQ_SET_POWER_VALUE, items[0].Tag);
        Assert.Equal(RscpDataType.Int32, items[0].DataType);
        Assert.Equal(1500, BitConverter.ToInt32(items[0].Value.Span));
    }

    [Fact]
    public void Write_byte_creates_UChar8_item()
    {
        var request = RscpRequest.Create()
            .Write(D.Ems.SetPowerMode, (byte)3);

        var items = request.BuildItems();
        Assert.Equal(RscpDataType.UChar8, items[0].DataType);
        Assert.Equal(3, items[0].Value.Span[0]);
    }

    [Fact]
    public void Write_string_creates_CString_item()
    {
        var descriptor = new TagDescriptor(RscpTag.RSCP_AUTHENTICATION_USER);
        var request = RscpRequest.Create()
            .Write(descriptor, "testuser");

        var items = request.BuildItems();
        Assert.Equal(RscpDataType.CString, items[0].DataType);
        Assert.Equal("testuser", System.Text.Encoding.UTF8.GetString(items[0].Value.Span));
    }

    [Fact]
    public void Write_float_creates_Float32_item()
    {
        var descriptor = new TagDescriptor(RscpTag.EMS_REQ_SET_POWER_VALUE, RscpDataType.Float32);
        var request = RscpRequest.Create()
            .Write(descriptor, 42.5f);

        var items = request.BuildItems();
        Assert.Equal(RscpDataType.Float32, items[0].DataType);
        Assert.Equal(42.5f, BitConverter.ToSingle(items[0].Value.Span), 0.01f);
    }

    [Fact]
    public void FromDevice_creates_container_with_index_and_sub_tags()
    {
        var request = RscpRequest.Create()
            .FromDevice(D.Pvi.Device, 0, b => b
                .Read(D.Pvi.AcPower)
                .Read(D.Pvi.DcPower));

        var items = request.BuildItems();
        Assert.Single(items);
        Assert.Equal((uint)RscpTag.PVI_REQ_DATA, items[0].Tag);
        Assert.Equal(RscpDataType.Container, items[0].DataType);

        var children = items[0].ParseContainerChildren();
        Assert.Equal(3, children.Count());
        Assert.Equal((uint)RscpTag.PVI_INDEX, children[0].Tag);
        Assert.Equal(0, BitConverter.ToUInt16(children[0].Value.Span));
        Assert.Equal((uint)RscpTag.PVI_REQ_AC_POWER, children[1].Tag);
        Assert.Equal((uint)RscpTag.PVI_REQ_DC_POWER, children[2].Tag);
    }

    [Fact]
    public void FromDevice_with_nonzero_index()
    {
        var request = RscpRequest.Create()
            .FromDevice(D.Bat.Device, 1, b => b
                .Read(D.Bat.Rsoc, D.Bat.ChargeCycles));

        var items = request.BuildItems();
        var children = items[0].ParseContainerChildren();
        Assert.Equal((uint)RscpTag.BAT_INDEX, children[0].Tag);
        Assert.Equal(1, BitConverter.ToUInt16(children[0].Value.Span));
        Assert.Equal(3, children.Count());
    }

    [Fact]
    public void Chaining_reads_and_writes_preserves_order()
    {
        var request = RscpRequest.Create()
            .Read(D.Ems.PowerPv)
            .Read(D.Ems.PowerBat)
            .Write(D.Ems.SetPowerMode, (byte)1)
            .Read(D.Ems.BatSoc);

        var items = request.BuildItems();
        Assert.Equal(4, items.Count());
        Assert.Equal((uint)RscpTag.EMS_REQ_POWER_PV, items[0].Tag);
        Assert.Equal((uint)RscpTag.EMS_REQ_SET_POWER_MODE, items[2].Tag);
        Assert.Equal((uint)RscpTag.EMS_REQ_BAT_SOC, items[3].Tag);
    }

    [Fact]
    public void Request_is_a_command_that_sends_its_items()
    {
        var request = RscpRequest.Create()
            .Read(D.Ems.PowerPv);

        var cmd = (IRscpCommand)request;
        Assert.Same(request.BuildItems(), cmd.BuildItems());
    }

    [Fact]
    public void Nested_containers()
    {
        var request = RscpRequest.Create()
            .Container(D.Ems.SetPower, outer => outer
                .Write(D.Ems.SetPowerMode, (byte)2)
                .Write(D.Ems.SetPowerValue, 3000));

        var items = request.BuildItems();
        var children = items[0].ParseContainerChildren();
        Assert.Equal(2, children.Count());
        Assert.Equal(2, children[0].Value.Span[0]);
        Assert.Equal(3000, BitConverter.ToInt32(children[1].Value.Span));
    }
}
