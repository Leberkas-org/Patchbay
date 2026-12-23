using Patchbay.E3dc.Connection;
using Patchbay.E3dc.Messages;
using Patchbay.E3dc.Protocol;
using Patchbay.E3dc.Tags;
using Xunit;
using D = Patchbay.E3dc.Descriptors;

namespace Patchbay.E3dc.Tests;

public sealed class RscpFrameReaderTests
{
    private static byte[] Frame(RscpCrypt crypt, params RscpDataItem[] items) =>
        crypt.Encrypt(new RscpFrame(DateTimeOffset.UtcNow, items).ToBytes());

    [Fact]
    public void Two_frames_in_one_read_are_both_returned()
    {
        var device = new RscpCrypt("key");
        var bytes = Frame(device, SimulatedE3dc.Int32(RscpTag.EMS_POWER_PV, 1))
            .Concat(Frame(device, SimulatedE3dc.Text(RscpTag.INFO_SW_RELEASE, new string('x', 40))))
            .ToArray();

        var frames = new RscpFrameReader(new RscpCrypt("key")).Feed(bytes);

        Assert.Equal(2, frames.Count);
        Assert.Equal((uint)RscpTag.EMS_POWER_PV, frames[0].Items[0].Tag);
        Assert.Equal((uint)RscpTag.INFO_SW_RELEASE, frames[1].Items[0].Tag);
    }

    [Fact]
    public void A_frame_arriving_byte_by_byte_is_returned_once_complete()
    {
        var bytes = Frame(new RscpCrypt("key"), SimulatedE3dc.Int32(RscpTag.EMS_POWER_PV, 42));
        var reader = new RscpFrameReader(new RscpCrypt("key"));

        for (var i = 0; i < bytes.Length - 1; i++)
        {
            Assert.Empty(reader.Feed(bytes.AsSpan(i, 1)));
        }

        Assert.Single(reader.Feed(bytes.AsSpan(bytes.Length - 1)));
    }

    [Fact]
    public void A_frame_encrypted_with_another_key_is_rejected()
    {
        var bytes = Frame(new RscpCrypt("other key"), SimulatedE3dc.Int32(RscpTag.EMS_POWER_PV, 42));

        Assert.Throws<InvalidDataException>(() => new RscpFrameReader(new RscpCrypt("key")).Feed(bytes));
    }

    [Fact]
    public void Reads_of_several_devices_go_out_as_one_frame()
    {
        var request = RscpRequest.Create()
            .FromDevice(D.Bat.Device, 0, b => b.Read(D.Bat.Rsoc))
            .FromDevice(D.Pvi.Device, 0, b => b.Read(D.Pvi.AcPower))
            .FromDevice(D.Pm.Device, 6, b => b.Read(D.Pm.PowerL1));
        var crypt = new RscpCrypt("key");

        var frames = new RscpFrameReader(new RscpCrypt("key")).Feed(Frame(crypt, request.BuildItems().ToArray()));

        var frame = Assert.Single(frames);
        Assert.Equal(
            [(uint)RscpTag.BAT_REQ_DATA, (uint)RscpTag.PVI_REQ_DATA, (uint)RscpTag.PM_REQ_DATA],
            frame.Items.Select(i => i.Tag).ToArray());
        Assert.Equal(6, BitConverter.ToUInt16(frame.Items[2].ParseContainerChildren()[0].Value.Span));
    }
}
