using System.Buffers.Binary;
using System.Text;
using Akka.Actor;
using Patchbay.E3dc;
using Patchbay.E3dc.Messages;
using Patchbay.E3dc.Protocol;
using Patchbay.E3dc.Tags;
using Generated = Patchbay.E3dc.Dashboard.Controllers.Generated;
using D = Patchbay.E3dc.Descriptors;

namespace Patchbay.E3dc.Dashboard.Actors;

public sealed class RscpGatewayActor : ReceiveActor
{
    private readonly IActorRef _snapshotActor;
    private readonly IE3dcConnection _connection;

    public RscpGatewayActor(IE3dcConnection connection, IActorRef snapshotActor)
    {
        _connection = connection;
        _snapshotActor = snapshotActor;

        // Answers nobody waited for: the connect-time reads (device info, emergency power, ...)
        var self = Self;
        _ = Task.Run(async () =>
        {
            await foreach (var response in connection.Events.ReadAllAsync())
                self.Tell(new ResponseReceived(response));
        });

        Receive<ResponseReceived>(msg => HandleResponse(msg.Data));
        Receive<SendTagsRequest>(HandleSendTagsRequest);
        Receive<HistoryQueryMessage>(HandleHistoryQueryMessage);
    }

    // ── Message handlers ────────────────────────────────────────────────────

    private void HandleResponse(RscpDataResponse data)
    {
        _snapshotActor.Tell(new UpdateRawDump(DumpItems(data.Items)));
        _snapshotActor.Tell(new UpdateRawItems(ItemsToJson(data.Items)));

        var info = data.ToDeviceInfo();
        if (info is not null) _snapshotActor.Tell(new UpdateDeviceInfo(info));

        var ems = data.ToEmsPowerSnapshot();
        if (ems is not null) _snapshotActor.Tell(new UpdateEms(ems));

        var bat = data.ToBatterySnapshot();
        if (bat is not null) _snapshotActor.Tell(new UpdateBat(bat));

        var pvi = data.ToInverterSnapshot();
        if (pvi is not null) _snapshotActor.Tell(new UpdatePvi(pvi));

        var pm = data.ToPowerMeterSnapshot();
        if (pm is not null) _snapshotActor.Tell(new UpdatePm(pm));

        var dcdc = data.ToDcdcSnapshot();
        if (dcdc is not null) _snapshotActor.Tell(new UpdateDcdc(dcdc));

        var ep = data.ToEmergencyPowerSnapshot();
        if (ep is not null) _snapshotActor.Tell(new UpdateEp(ep));

        var wb = data.ToWallboxSnapshot();
        if (wb is not null) _snapshotActor.Tell(new UpdateWb(wb));
    }

    private void HandleSendTagsRequest(SendTagsRequest msg)
    {
        var body = msg.Request;
        if (body?.Tags is null || body.Tags.Count == 0)
        {
            Sender.Tell(new SendTagsResponse(null, "tags required"));
            return;
        }

        var request = RscpRequest.Create();
        var hasDevice = body.DeviceNamespace is not null && body.DeviceIndex is not null;
        var tagCount = 0;

        if (hasDevice)
        {
            var device = body.DeviceNamespace!.ToUpperInvariant() switch
            {
                "BAT" => D.Bat.Device,
                "PVI" => D.Pvi.Device,
                "PM"  => D.Pm.Device,
                "WB"  => D.Wb.Device,
                _     => (DeviceDescriptor?)null
            };

            if (device is null)
            {
                Sender.Tell(new SendTagsResponse(null, $"Unknown device namespace: {body.DeviceNamespace}"));
                return;
            }

            request.FromDevice(device.Value, body.DeviceIndex!.Value, b =>
            {
                foreach (var tagStr in body.Tags)
                {
                    if (TryParseTag(tagStr, out var tag))
                    {
                        b.Read(new IndexedTag(tag));
                        tagCount++;
                    }
                }
            });
        }
        else
        {
            foreach (var tagStr in body.Tags)
            {
                if (TryParseTag(tagStr, out var tag))
                {
                    request.Read(new TagDescriptor(tag));
                    tagCount++;
                }
            }
        }

        if (tagCount == 0)
        {
            Sender.Tell(new SendTagsResponse(null, "No valid tags found"));
            return;
        }

        _connection.SendAsync(request).PipeTo(Sender,
            success: data => new SendTagsResponse(new Generated.SendResponse { Items = ItemsToJson(data.Items) }, null),
            failure: ex => new SendTagsResponse(null, ex.Message));
    }

    private void HandleHistoryQueryMessage(HistoryQueryMessage msg)
    {
        var body = msg.Request;
        var raw = body.Start ?? DateTimeOffset.UtcNow.Date;
        var periodStr = body.Period?.ToString()?.ToUpperInvariant() ?? "DAY";

        // Snap start to beginning of period
        var start = periodStr switch
        {
            "WEEK"  => raw.AddDays(-(((int)raw.DayOfWeek + 6) % 7)),
            "MONTH" => new DateTimeOffset(raw.Year, raw.Month, 1, 0, 0, 0, raw.Offset),
            "YEAR"  => new DateTimeOffset(raw.Year, 1, 1, 0, 0, 0, raw.Offset),
            _       => raw,
        };

        var daysInMonth = DateTime.DaysInMonth(start.Year, start.Month);
        var (reqTag, span, interval) = periodStr switch
        {
            "WEEK"  => (RscpTag.DB_REQ_HISTORY_DATA_WEEK,  TimeSpan.FromDays(7), TimeSpan.FromDays(1)),
            "MONTH" => (RscpTag.DB_REQ_HISTORY_DATA_MONTH, TimeSpan.FromDays(daysInMonth), TimeSpan.FromDays(1)),
            "YEAR"  => (RscpTag.DB_REQ_HISTORY_DATA_YEAR,  TimeSpan.FromDays(365), TimeSpan.FromDays(31)),
            _       => (RscpTag.DB_REQ_HISTORY_DATA_DAY,   TimeSpan.FromDays(1), TimeSpan.FromMinutes(15)),
        };

        var container = RscpDataItem.CreateContainer((uint)reqTag, [
            MakeUInt64((uint)RscpTag.DB_REQ_HISTORY_TIME_START,    (ulong)start.ToUnixTimeSeconds()),
            MakeUInt64((uint)RscpTag.DB_REQ_HISTORY_TIME_INTERVAL, (ulong)interval.TotalSeconds),
            MakeUInt64((uint)RscpTag.DB_REQ_HISTORY_TIME_SPAN,     (ulong)span.TotalSeconds),
        ]);

        var startStr = start.ToString("yyyy-MM-dd");
        var periodOut = body.Period?.ToString() ?? "Day";
        _connection.SendAsync(new RawItemsCommand([container]), TimeSpan.FromSeconds(10)).PipeTo(Sender,
            success: data => ToHistoryResult(data, periodOut, startStr),
            failure: ex => new HistoryQueryResult(null, ex.Message));
    }

    private static HistoryQueryResult ToHistoryResult(RscpDataResponse data, string period, string start)
    {
        Generated.HistoryDataPoint? summary = null;
        var dataPoints = new List<Generated.HistoryDataPoint>();
        foreach (var item in data.Items)
        {
            if (item.DataType != RscpDataType.Container) continue;
            foreach (var child in item.ParseContainerChildren())
            {
                if (child.DataType != RscpDataType.Container) continue;
                var tag = (RscpTag)child.Tag;
                if (tag == RscpTag.DB_SUM_CONTAINER)
                    summary = ParseDbValueContainer(child);
                else if (tag == RscpTag.DB_VALUE_CONTAINER)
                {
                    var dp = ParseDbValueContainer(child);
                    if (dp is not null) dataPoints.Add(dp);
                }
            }
        }

        return new HistoryQueryResult(new Generated.HistoryQueryResponse
        {
            Period = period,
            Start = start,
            Summary = summary,
            DataPoints = dataPoints,
            Count = dataPoints.Count,
        }, null);
    }

    // ── Helpers ─────────────────────────────────────────────────────────────

    private static bool TryParseTag(string tagStr, out RscpTag tag)
    {
        if (Enum.TryParse(tagStr, true, out tag))
            return true;

        if (tagStr.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && uint.TryParse(tagStr[2..], System.Globalization.NumberStyles.HexNumber, null, out var hex))
        {
            tag = (RscpTag)hex;
            return true;
        }

        tag = default;
        return false;
    }

    private static string DumpItems(IReadOnlyList<RscpDataItem> items, int indent = 0)
    {
        var sb = new StringBuilder();
        var pad = new string(' ', indent * 2);
        foreach (var item in items)
        {
            var tagName = Enum.IsDefined(typeof(RscpTag), item.Tag)
                ? ((RscpTag)item.Tag).ToString()
                : $"0x{item.Tag:X8}";
            var hex = BitConverter.ToString(item.Value.ToArray()).Replace("-", " ");
            sb.AppendLine($"{pad}{tagName}  Type={item.DataType}  Len={item.Value.Length}  Val=[{hex}]");
            if (item.DataType == RscpDataType.Container)
                sb.Append(DumpItems(item.ParseContainerChildren(), indent + 1));
        }
        return sb.ToString();
    }

    public static List<Generated.RscpItem> ItemsToJson(IReadOnlyList<RscpDataItem> items)
    {
        var result = new List<Generated.RscpItem>();
        foreach (var item in items)
        {
            var tagName = Enum.IsDefined(typeof(RscpTag), item.Tag)
                ? ((RscpTag)item.Tag).ToString()
                : $"0x{item.Tag:X8}";
            var hex = BitConverter.ToString(item.Value.ToArray()).Replace("-", " ");
            object? parsed = item.DataType switch
            {
                RscpDataType.Bool      => item.Value.Span[0] != 0,
                RscpDataType.UChar8    => item.Value.Span[0],
                RscpDataType.Char8     => (sbyte)item.Value.Span[0],
                RscpDataType.Int16     => BinaryPrimitives.ReadInt16LittleEndian(item.Value.Span),
                RscpDataType.UInt16    => BinaryPrimitives.ReadUInt16LittleEndian(item.Value.Span),
                RscpDataType.Int32     => BinaryPrimitives.ReadInt32LittleEndian(item.Value.Span),
                RscpDataType.UInt32    => BinaryPrimitives.ReadUInt32LittleEndian(item.Value.Span),
                RscpDataType.Float32   => BinaryPrimitives.ReadSingleLittleEndian(item.Value.Span),
                RscpDataType.Double64  => BinaryPrimitives.ReadDoubleLittleEndian(item.Value.Span),
                RscpDataType.CString   => Encoding.UTF8.GetString(item.Value.Span),
                RscpDataType.Timestamp when item.Value.Length >= 12 => item.ToTimestamp().ToString("o"),
                _ => null,
            };

            var entry = new Generated.RscpItem
            {
                Tag  = tagName,
                Type = item.DataType.ToString(),
                Hex  = hex,
            };
            if (parsed is not null) entry.Value = parsed;
            if (item.DataType == RscpDataType.Container)
                entry.Children = ItemsToJson(item.ParseContainerChildren());
            result.Add(entry);
        }
        return result;
    }

    public static Generated.HistoryDataPoint? ParseDbValueContainer(RscpDataItem container)
    {
        int idx = 0;
        double batIn = 0, batOut = 0, gridIn = 0, gridOut = 0, dcPow = 0, cons = 0;
        var found = false;
        foreach (var child in container.ParseContainerChildren())
        {
            switch ((RscpTag)child.Tag)
            {
                case RscpTag.DB_GRAPH_INDEX:    idx = (int)Math.Round(ReadDbDouble(child)); break;
                case RscpTag.DB_BAT_POWER_IN:   batIn = ReadDbDouble(child); found = true; break;
                case RscpTag.DB_BAT_POWER_OUT:  batOut = ReadDbDouble(child); found = true; break;
                case RscpTag.DB_DC_POWER:       dcPow = ReadDbDouble(child); found = true; break;
                case RscpTag.DB_GRID_POWER_IN:  gridIn = ReadDbDouble(child); found = true; break;
                case RscpTag.DB_GRID_POWER_OUT: gridOut = ReadDbDouble(child); found = true; break;
                case RscpTag.DB_CONSUMPTION:    cons = ReadDbDouble(child); found = true; break;
            }
        }
        if (!found) return null;
        return new Generated.HistoryDataPoint
        {
            Index       = idx,
            BatIn       = batIn,
            BatOut      = batOut,
            GridIn      = gridIn,
            GridOut     = gridOut,
            Solar       = dcPow,
            Consumption = cons,
        };
    }

    private static RscpDataItem MakeUInt64(uint tag, ulong value)
    {
        var buf = new byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(buf, value);
        return new RscpDataItem(tag, RscpDataType.UInt64, buf);
    }

    private static double ReadDbDouble(RscpDataItem item) => item.DataType switch
    {
        RscpDataType.Double64 => BinaryPrimitives.ReadDoubleLittleEndian(item.Value.Span),
        RscpDataType.Float32  => BinaryPrimitives.ReadSingleLittleEndian(item.Value.Span),
        _                     => 0,
    };

    // ── Factory ──────────────────────────────────────────────────────────────

    public static Props Props(IE3dcConnection connection, IActorRef snapshotActor)
        => Akka.Actor.Props.Create(() => new RscpGatewayActor(connection, snapshotActor));
}
