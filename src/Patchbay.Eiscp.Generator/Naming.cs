using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Patchbay.Eiscp.Generator;

internal static partial class Naming
{
    private static readonly Dictionary<string, string> ZonePrefixes = new()
    {
        ["main"] = "",
        ["zone2"] = "Zone2",
        ["zone3"] = "Zone3",
        ["zone4"] = "Zone4",
        ["net"] = "Net",
        ["dock"] = "Dock",
        ["port"] = "Port",
        ["blueray"] = "BluRay",
        ["tv"] = "Tv"
    };

    public static string ToPascalCase(string kebab)
    {
        if (string.IsNullOrEmpty(kebab))
            return kebab;

        var sb = new StringBuilder();
        var capitalizeNext = true;

        foreach (var c in kebab)
        {
            if (c is '-' or '_' or ' ')
            {
                capitalizeNext = true;
                continue;
            }

            sb.Append(capitalizeNext ? char.ToUpperInvariant(c) : c);
            capitalizeNext = false;
        }

        return sb.ToString();
    }

    public static string GetZonePrefix(string zone) =>
        ZonePrefixes.GetValueOrDefault(zone, ToPascalCase(zone));

    public static string GetTypeName(string name, string zone)
    {
        var prefix = GetZonePrefix(zone);
        var pascal = ToPascalCase(name);
        var result = prefix + pascal;

        if (result.Length > 0 && char.IsDigit(result[0]))
            result = "_" + result;

        return result;
    }

    public static string ToEnumMemberName(string name)
    {
        var pascal = ToPascalCase(name);

        if (pascal.Length > 0 && char.IsDigit(pascal[0]))
            pascal = "_" + pascal;

        pascal = InvalidIdentifierChars().Replace(pascal, "");

        return pascal;
    }

    [GeneratedRegex("[^a-zA-Z0-9_]")]
    private static partial Regex InvalidIdentifierChars();

    public static string SanitizeForXmlDoc(string text) =>
        text.Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;");
}
