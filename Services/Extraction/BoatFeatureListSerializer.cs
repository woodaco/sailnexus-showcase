using System.Text.Json;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Serialization helpers for boat listing equipment / electronics / safety fields.
///
/// These are stored in a single <c>nvarchar(max)</c> column as a JSON array of
/// plain strings, e.g. <c>["Windlass", "Bimini"]</c>. The deserializer is
/// intentionally tolerant of legacy shapes that exist in the DB today:
///
/// <list type="bullet">
///   <item><description><c>["a","b"]</c> — canonical.</description></item>
///   <item><description><c>[{"description":"a"},...]</c> — the buggy shape produced
///     by the old Python normalizer; extracts <c>description</c> / <c>name</c> /
///     <c>item</c> / first string value.</description></item>
///   <item><description>Plain CSV / semicolon / newline separated text — user
///     submitted or older scrapes.</description></item>
///   <item><description>A single non-JSON scalar — wrapped as a one-item list.</description></item>
///   <item><description>Empty / whitespace — <c>null</c>.</description></item>
/// </list>
/// </summary>
public static class BoatFeatureListSerializer
{
    private static readonly char[] CsvSeparators = { ',', ';', '\n' };

    private static readonly string[] DescriptionKeys =
        { "description", "name", "item", "value", "title", "label" };

    /// <summary>Serialize a list to canonical JSON array form. Returns <c>null</c> for null/empty input.</summary>
    public static string? Serialize(List<string>? value)
    {
        if (value is null || value.Count == 0)
        {
            return null;
        }

        return JsonSerializer.Serialize(value);
    }

    /// <summary>
    /// Deserialize a stored feature list, tolerating every legacy shape documented
    /// on the class. Returns <c>null</c> for null/empty input or unparseable garbage.
    /// </summary>
    public static List<string>? Deserialize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();

        // JSON path (array or object)
        if (trimmed.StartsWith('[') || trimmed.StartsWith('{'))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                var result = new List<string>();
                AppendFromElement(doc.RootElement, result);
                return DedupeOrNull(result);
            }
            catch (JsonException)
            {
                // Fall through to CSV handling below
            }
        }

        // CSV / semicolon / newline split
        var parts = trimmed.Split(CsvSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length > 0)
        {
            return DedupeOrNull(parts);
        }

        // Single scalar
        return new List<string> { trimmed };
    }

    private static void AppendFromElement(JsonElement element, List<string> target)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    AppendFromElement(item, target);
                }
                break;

            case JsonValueKind.Object:
                // Look for a description-like key
                foreach (var key in DescriptionKeys)
                {
                    if (element.TryGetProperty(key, out var prop) && prop.ValueKind == JsonValueKind.String)
                    {
                        var text = prop.GetString()?.Trim();
                        if (!string.IsNullOrEmpty(text))
                        {
                            target.Add(text);
                            return;
                        }
                    }
                }
                // Fallback: first string-valued property
                foreach (var prop in element.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.String)
                    {
                        var text = prop.Value.GetString()?.Trim();
                        if (!string.IsNullOrEmpty(text))
                        {
                            target.Add(text);
                            return;
                        }
                    }
                }
                break;

            case JsonValueKind.String:
                var s = element.GetString()?.Trim();
                if (!string.IsNullOrEmpty(s))
                {
                    target.Add(s);
                }
                break;

            case JsonValueKind.Number:
                target.Add(element.GetRawText());
                break;
        }
    }

    private static List<string>? DedupeOrNull(IEnumerable<string> items)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>();
        foreach (var item in items)
        {
            if (!string.IsNullOrWhiteSpace(item) && seen.Add(item))
            {
                result.Add(item);
            }
        }

        return result.Count == 0 ? null : result;
    }
}
