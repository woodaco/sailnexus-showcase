using System.Text.Json;
using System.Text.Json.Nodes;

namespace SailNexus.Infrastructure;

/// <summary>
/// Converts snake_case keys in a JSON tree to camelCase. Used by .NET admin
/// endpoints that proxy raw responses from the Python scraper service, so the
/// wire shape stays camelCase end-to-end (matches the project-wide
/// JsonNamingPolicy.CamelCase contract).
/// </summary>
public static class JsonKeyCaseConverter
{
    public static JsonNode? ToCamelCase(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => ConvertObject(element),
            JsonValueKind.Array => ConvertArray(element),
            JsonValueKind.String => JsonValue.Create(element.GetString()),
            JsonValueKind.Number => element.TryGetInt64(out var l)
                ? JsonValue.Create(l)
                : JsonValue.Create(element.GetDouble()),
            JsonValueKind.True => JsonValue.Create(true),
            JsonValueKind.False => JsonValue.Create(false),
            JsonValueKind.Null => null,
            JsonValueKind.Undefined => null,
            _ => null,
        };
    }

    public static JsonNode? ToCamelCase(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return ToCamelCase(doc.RootElement);
    }

    private static JsonObject ConvertObject(JsonElement obj)
    {
        var result = new JsonObject();
        foreach (var prop in obj.EnumerateObject())
        {
            result[SnakeToCamel(prop.Name)] = ToCamelCase(prop.Value);
        }
        return result;
    }

    private static JsonArray ConvertArray(JsonElement arr)
    {
        var result = new JsonArray();
        foreach (var item in arr.EnumerateArray())
        {
            result.Add(ToCamelCase(item));
        }
        return result;
    }

    private static string SnakeToCamel(string name)
    {
        if (string.IsNullOrEmpty(name) || !name.Contains('_'))
        {
            return name;
        }

        var parts = name.Split('_');
        var sb = new System.Text.StringBuilder(parts[0].Length + name.Length);
        sb.Append(parts[0]);
        for (var i = 1; i < parts.Length; i++)
        {
            if (parts[i].Length == 0)
            {
                continue;
            }
            sb.Append(char.ToUpperInvariant(parts[i][0]));
            if (parts[i].Length > 1)
            {
                sb.Append(parts[i].AsSpan(1));
            }
        }
        return sb.ToString();
    }
}
