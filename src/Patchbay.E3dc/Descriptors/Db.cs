using Patchbay.E3dc.Messages;
using Patchbay.E3dc.Protocol;
using Patchbay.E3dc.Tags;

namespace Patchbay.E3dc.Descriptors;

public static class Db
{
    public static readonly TagDescriptor HistoryDay = new(RscpTag.DB_REQ_HISTORY_DATA_DAY, RscpDataType.Container);
    public static readonly TagDescriptor HistoryWeek = new(RscpTag.DB_REQ_HISTORY_DATA_WEEK, RscpDataType.Container);
    public static readonly TagDescriptor HistoryMonth = new(RscpTag.DB_REQ_HISTORY_DATA_MONTH, RscpDataType.Container);
    public static readonly TagDescriptor HistoryYear = new(RscpTag.DB_REQ_HISTORY_DATA_YEAR, RscpDataType.Container);
}
