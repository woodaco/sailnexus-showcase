using System.Globalization;
using System.Text.Json;

namespace SailNexus.Services.Integration;

/// <summary>
/// Shared JSON-element helpers used by the narrow PythonLlmClient
/// implementations (LlmGenerationClient, LlmMarketAndValueClient,
/// LlmRouterClient, LlmSearchAndExtractClient). Extracted out of the old
/// PythonLlmClient partial-class god-class so the four narrow impls can
/// share parsing utilities without re-introducing partial classes.
/// </summary>
internal static class PythonLlmJsonHelpers
{
    public static string Truncate(string s, int max)
        => string.IsNullOrEmpty(s) ? s : (s.Length <= max ? s : s.Substring(0, max));

    public static int ReadInt(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : 0;

    public static decimal? ReadDecimal(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Number)
        {
            return null;
        }
        return v.TryGetDecimal(out var d) ? d : (decimal?)null;
    }

    public static string? ReadString(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public static DateTime? ReadDateTime(JsonElement el, string name)
    {
        var s = ReadString(el, name);
        if (string.IsNullOrEmpty(s)) return null;
        return DateTime.TryParse(s, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
            out var dt) ? dt : null;
    }

    public static string? TryGetString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var prop)) return null;
        return prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString(),
            JsonValueKind.Null => null,
            _ => null,
        };
    }

    public static decimal? TryGetDecimal(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var prop)) return null;
        return prop.ValueKind switch
        {
            JsonValueKind.Number => prop.TryGetDecimal(out var d) ? d : null,
            _ => null,
        };
    }

    public static IReadOnlyList<string> ReadStringArray(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.Array)
            return Array.Empty<string>();
        return prop.EnumerateArray()
            .Where(e => e.ValueKind == JsonValueKind.String)
            .Select(e => e.GetString()!)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToArray();
    }
}
