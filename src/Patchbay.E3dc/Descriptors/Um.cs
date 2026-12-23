using Patchbay.E3dc.Messages;
using Patchbay.E3dc.Tags;

namespace Patchbay.E3dc.Descriptors;

public static class Um
{
    public static readonly TagDescriptor UpdateStatus = new(RscpTag.UM_REQ_UPDATE_STATUS);
    public static readonly TagDescriptor CheckForUpdates = new(RscpTag.UM_REQ_CHECK_FOR_UPDATES);

    public static readonly TagDescriptor[] All = [UpdateStatus];
}
