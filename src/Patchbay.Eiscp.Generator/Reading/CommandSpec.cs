namespace Patchbay.Eiscp.Generator.Reading;

internal sealed record CommandSpec
{
    public required string Zone { get; init; }
    public required string Code { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required IReadOnlyList<string> Aliases { get; init; }
    public required IReadOnlyList<ValueSpec> Values { get; init; }
}

internal sealed record ValueSpec
{
    public required string Key { get; init; }
    public required IReadOnlyList<string> Names { get; init; }
    public required string Description { get; init; }
    public required string ModelSet { get; init; }
    public bool IsQuery => Key == "QSTN";
    public bool IsRange => RangeMin.HasValue;
    public int? RangeMin { get; init; }
    public int? RangeMax { get; init; }
}
