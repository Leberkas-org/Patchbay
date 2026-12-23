using System.Buffers.Binary;
using System.Text;
using Patchbay.E3dc.Protocol;
using Patchbay.E3dc.Tags;

namespace Patchbay.E3dc.Connection;

/// <summary>The RSCP login exchange.</summary>
internal static class RscpAuthentication
{
    public static RscpFrame BuildRequest(string user, string password, DateTimeOffset now)
    {
        var container = RscpDataItem.CreateContainer((uint)RscpTag.RSCP_REQ_AUTHENTICATION,
        [
            new RscpDataItem((uint)RscpTag.RSCP_AUTHENTICATION_USER, RscpDataType.CString, Encoding.UTF8.GetBytes(user)),
            new RscpDataItem((uint)RscpTag.RSCP_AUTHENTICATION_PASSWORD, RscpDataType.CString, Encoding.UTF8.GetBytes(password))
        ]);
        return new RscpFrame(now, [container]);
    }

    /// <summary>The access level the device granted; 0 means the login was rejected.</summary>
    public static int ParseLevel(RscpFrame frame)
    {
        foreach (var item in frame.Items)
        {
            if (item.Tag == (uint)RscpTag.RSCP_AUTHENTICATION)
            {
                return item.DataType switch
                {
                    RscpDataType.UChar8 => item.Value.Span[0],
                    RscpDataType.Int32 => BinaryPrimitives.ReadInt32LittleEndian(item.Value.Span),
                    _ => 0
                };
            }
        }

        return 0;
    }
}
