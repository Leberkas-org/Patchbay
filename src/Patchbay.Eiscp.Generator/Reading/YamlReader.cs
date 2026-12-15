using YamlDotNet.RepresentationModel;

namespace Patchbay.Eiscp.Generator.Reading;

internal static class YamlReader
{
    private static readonly HashSet<string> ZoneKeys =
        ["main", "zone2", "zone3", "zone4", "net", "dock", "port", "blueray", "tv"];

    public static (IReadOnlyList<CommandSpec> Commands, IReadOnlyDictionary<string, IReadOnlyList<string>> ModelSets) ReadFromFile(string yamlPath)
    {
        using var reader = new StreamReader(yamlPath);
        var yaml = new YamlStream();
        yaml.Load(reader);

        var root = (YamlMappingNode)yaml.Documents[0].RootNode;
        var commands = new List<CommandSpec>();

        foreach (var (zoneKeyNode, zoneValueNode) in root.Children)
        {
            var zoneKey = ((YamlScalarNode)zoneKeyNode).Value!;
            if (!ZoneKeys.Contains(zoneKey))
                continue;

            if (zoneValueNode is not YamlMappingNode zoneMapping)
                continue;

            foreach (var (cmdKeyNode, cmdValueNode) in zoneMapping.Children)
            {
                var code = ((YamlScalarNode)cmdKeyNode).Value!;
                if (cmdValueNode is not YamlMappingNode cmdMapping)
                    continue;

                commands.Add(ParseCommand(zoneKey, code, cmdMapping));
            }
        }

        var modelSets = ParseModelSets(root);

        return (commands, modelSets);
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ParseModelSets(YamlMappingNode root)
    {
        var result = new Dictionary<string, IReadOnlyList<string>>();

        if (!root.Children.TryGetValue(new YamlScalarNode("modelsets"), out var node))
            return result;

        if (node is not YamlMappingNode setsMapping)
            return result;

        foreach (var (keyNode, valueNode) in setsMapping.Children)
        {
            var setName = ((YamlScalarNode)keyNode).Value!;
            if (valueNode is YamlSequenceNode seq)
            {
                var models = seq.Children
                    .OfType<YamlScalarNode>()
                    .Select(n => n.Value!)
                    .Where(v => v is not null)
                    .ToList();
                result[setName] = models;
            }
        }

        return result;
    }

    private static CommandSpec ParseCommand(string zone, string code, YamlMappingNode node)
    {
        var name = GetScalar(node, "name") ?? code.ToLowerInvariant();
        var description = GetScalar(node, "description") ?? "";
        var aliases = GetStringList(node, "aliases");
        var values = ParseValues(node);

        return new CommandSpec
        {
            Zone = zone,
            Code = code,
            Name = name,
            Description = description,
            Aliases = aliases,
            Values = values
        };
    }

    private static IReadOnlyList<ValueSpec> ParseValues(YamlMappingNode cmdNode)
    {
        if (!cmdNode.Children.TryGetValue(new YamlScalarNode("values"), out var valuesNode))
            return [];

        if (valuesNode is not YamlMappingNode valuesMapping)
            return [];

        var result = new List<ValueSpec>();

        foreach (var (keyNode, valueNode) in valuesMapping.Children)
        {
            if (valueNode is not YamlMappingNode valueMapping)
                continue;

            if (keyNode is YamlSequenceNode rangeSeq)
            {
                var rangeValues = rangeSeq.Children.OfType<YamlScalarNode>().Select(n => n.Value).ToList();
                if (rangeValues.Count == 2 &&
                    int.TryParse(rangeValues[0], out var min) &&
                    int.TryParse(rangeValues[1], out var max))
                {
                    result.Add(new ValueSpec
                    {
                        Key = $"{min}-{max}",
                        Names = [],
                        Description = GetScalar(valueMapping, "description") ?? "",
                        ModelSet = GetScalar(valueMapping, "models") ?? "",
                        RangeMin = min,
                        RangeMax = max
                    });
                }
            }
            else if (keyNode is YamlScalarNode scalarKey)
            {
                var key = scalarKey.Value ?? "";
                result.Add(new ValueSpec
                {
                    Key = key,
                    Names = GetValueNames(valueMapping),
                    Description = GetScalar(valueMapping, "description") ?? "",
                    ModelSet = GetScalar(valueMapping, "models") ?? ""
                });
            }
        }

        return result;
    }

    private static IReadOnlyList<string> GetValueNames(YamlMappingNode node)
    {
        if (!node.Children.TryGetValue(new YamlScalarNode("name"), out var nameNode))
            return [];

        return nameNode switch
        {
            YamlScalarNode scalar => scalar.Value is { } v ? [v] : [],
            YamlSequenceNode seq => seq.Children
                .OfType<YamlScalarNode>()
                .Select(n => n.Value!)
                .Where(v => v is not null)
                .ToList(),
            _ => []
        };
    }

    private static string? GetScalar(YamlMappingNode node, string key)
    {
        if (!node.Children.TryGetValue(new YamlScalarNode(key), out var valueNode))
            return null;

        return valueNode switch
        {
            YamlScalarNode scalar => scalar.Value,
            YamlSequenceNode seq => seq.Children.OfType<YamlScalarNode>().FirstOrDefault()?.Value,
            _ => null
        };
    }

    private static IReadOnlyList<string> GetStringList(YamlMappingNode node, string key)
    {
        if (!node.Children.TryGetValue(new YamlScalarNode(key), out var valueNode))
            return [];

        return valueNode switch
        {
            YamlScalarNode scalar => scalar.Value is { } v ? [v] : [],
            YamlSequenceNode seq => seq.Children
                .OfType<YamlScalarNode>()
                .Select(n => n.Value!)
                .Where(v => v is not null)
                .ToList(),
            _ => []
        };
    }
}
