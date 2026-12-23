using Patchbay.E3dc.Protocol;
using Patchbay.E3dc.Tags;

namespace Patchbay.E3dc.Messages;

/// <summary>Something that can be sent to the device as one RSCP frame.</summary>
public interface IRscpCommand
{
    /// <summary>The items of the frame.</summary>
    IReadOnlyList<RscpDataItem> BuildItems();
}

/// <summary>Reads the given tags.</summary>
/// <param name="Tags">The request tags to read.</param>
public sealed record ReadTagsCommand(params RscpTag[] Tags) : IRscpCommand
{
    /// <inheritdoc />
    public IReadOnlyList<RscpDataItem> BuildItems() =>
        Tags.Select(t => new RscpDataItem((uint)t, RscpDataType.None, ReadOnlyMemory<byte>.Empty)).ToList();
}

/// <summary>Writes one tag with a raw value.</summary>
/// <param name="Tag">The tag.</param>
/// <param name="DataType">The type of <paramref name="Value"/>.</param>
/// <param name="Value">The value, little-endian.</param>
public sealed record WriteTagCommand(RscpTag Tag, RscpDataType DataType, byte[] Value) : IRscpCommand
{
    /// <inheritdoc />
    public IReadOnlyList<RscpDataItem> BuildItems() => [new RscpDataItem((uint)Tag, DataType, Value)];
}

/// <summary>Sends prepared items as they are, for requests the builder does not cover.</summary>
/// <param name="Items">The items.</param>
public sealed record RawItemsCommand(IReadOnlyList<RscpDataItem> Items) : IRscpCommand
{
    /// <inheritdoc />
    public IReadOnlyList<RscpDataItem> BuildItems() => Items;
}

/// <summary>A frame received from the device: the answer to a request, or an answer nobody waited for.</summary>
/// <param name="Items">The items of the frame. Tags the device could not serve carry <see cref="RscpDataType.Error"/>.</param>
/// <param name="Timestamp">The time the device put into the frame.</param>
public sealed record RscpDataResponse(IReadOnlyList<RscpDataItem> Items, DateTimeOffset Timestamp);
