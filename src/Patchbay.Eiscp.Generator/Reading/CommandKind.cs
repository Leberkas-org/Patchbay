using System.Text.RegularExpressions;

namespace Patchbay.Eiscp.Generator.Reading;

internal enum CommandKind
{
    /// <summary>Only a query, nothing to send.</summary>
    QueryOnly,

    /// <summary>A number in a range, sent as <c>int Level</c>.</summary>
    Level,

    /// <summary>A fixed list of values, sent as a generated enum.</summary>
    Choice,

    /// <summary>Free-form text such as times or titles, sent as <c>string Value</c>.</summary>
    Text,
}

internal static partial class CommandClassifier
{
    public static CommandKind Classify(CommandSpec spec)
    {
        if (spec.Values.Any(v => v.IsRange))
            return CommandKind.Level;

        var actions = Actions(spec);
        if (actions.Count == 0)
            return CommandKind.QueryOnly;

        return actions.All(v => IsFixed(v.Key)) ? CommandKind.Choice : CommandKind.Text;
    }

    /// <summary>The values that can be sent, without the query.</summary>
    public static IReadOnlyList<ValueSpec> Actions(CommandSpec spec) =>
        spec.Values.Where(v => !v.IsQuery && !v.IsRange).ToList();

    /// <summary>
    /// A fixed value is a literal code such as <c>01</c>, <c>UP</c> or <c>P/P</c>. Placeholders in the catalog use
    /// lowercase letters or braces (<c>nnnn</c>, <c>B{xx}</c>, <c>mm:ss</c>).
    /// </summary>
    public static bool IsFixed(string key) => FixedKey().IsMatch(key);

    /// <summary>Enum member names for the values of a <see cref="CommandKind.Choice"/> command, in catalog order.</summary>
    public static IReadOnlyList<(ValueSpec Value, string Member)> Members(CommandSpec spec)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<(ValueSpec, string)>();

        foreach (var value in Actions(spec))
        {
            var candidates = value.Names
                .Select(Naming.ToEnumMemberName)
                .Where(n => n.Length > 0)
                .ToList();

            var member = candidates.FirstOrDefault(used.Add);
            if (member is null)
            {
                var fromKey = Naming.ToEnumMemberName(value.Key.Replace('/', '-').Replace('+', 'P').Replace('.', '-'));
                var baseName = candidates.FirstOrDefault() is { } first ? first + "_" + fromKey.TrimStart('_') : fromKey;
                member = baseName;
                for (var i = 2; !used.Add(member); i++)
                    member = baseName + i;
            }

            result.Add((value, member));
        }

        return result;
    }

    [GeneratedRegex("^[A-Z0-9+./-]+$")]
    private static partial Regex FixedKey();
}
