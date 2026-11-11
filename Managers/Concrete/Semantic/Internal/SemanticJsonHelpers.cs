using System.Text.Json;

namespace SailNexus.Managers.Concrete.Semantic.Internal;

/// <summary>
/// JSON-extraction primitives shared by the narrow semantic-manager impls.
/// Extracted verbatim from SemanticIntelligenceManager.{AnalysisHelpers,
/// ProductionMapping}.cs as part of T-0688's god-class kill. The methods
/// are pure helpers — no DI, no state.
/// </summary>
internal static class SemanticJsonHelpers
{
    // ── JsonElement primitives ──────────────────────────────────────────

    public static string? ExtractStringField(JsonElement element, string fieldName)
    {
        if (element.TryGetProperty(fieldName, out var fieldElement))
            return fieldElement.GetString();
        return null;
    }

    public static int? ExtractIntField(JsonElement element, string fieldName)
    {
        if (element.TryGetProperty(fieldName, out var fieldElement) && fieldElement.ValueKind == JsonValueKind.Number)
            return fieldElement.GetInt32();
        return null;
    }

    public static float? ExtractFloatField(JsonElement element, string fieldName)
    {
        if (element.TryGetProperty(fieldName, out var fieldElement) && fieldElement.ValueKind == JsonValueKind.Number)
            return fieldElement.GetSingle();
        return null;
    }

    public static bool? ExtractBoolField(JsonElement element, string fieldName)
    {
        if (element.TryGetProperty(fieldName, out var fieldElement))
        {
            if (fieldElement.ValueKind == JsonValueKind.True || fieldElement.ValueKind == JsonValueKind.False)
                return fieldElement.GetBoolean();
        }
        return null;
    }

    public static List<string>? ExtractStringListField(JsonElement element, string fieldName)
    {
        if (element.TryGetProperty(fieldName, out var fieldElement) && fieldElement.ValueKind == JsonValueKind.Array)
        {
            var list = new List<string>();
            foreach (var item in fieldElement.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var s = item.GetString();
                    if (s != null) list.Add(s);
                }
            }
            return list;
        }
        return null;
    }

    public static DateTime? ExtractDateTimeField(JsonElement element, string fieldName)
    {
        if (element.TryGetProperty(fieldName, out var fieldElement) && fieldElement.ValueKind == JsonValueKind.String)
        {
            if (DateTime.TryParse(fieldElement.GetString(), out var dateValue))
                return dateValue;
        }
        return null;
    }

    public static string? ExtractJsonSection(JsonElement element, string sectionName)
    {
        if (element.TryGetProperty(sectionName, out var sectionElement))
            return JsonSerializer.Serialize(sectionElement);
        return null;
    }

    // ── Value-style accessors used by the production mapping path ──────

    public static bool ExtractBoolValue(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop))
        {
            return prop.ValueKind == JsonValueKind.True ||
                   (prop.ValueKind == JsonValueKind.String && bool.TryParse(prop.GetString(), out var boolValue) && boolValue);
        }
        return false;
    }

    public static double ExtractDoubleValue(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDouble(out var doubleValue))
                return doubleValue;
            if (prop.ValueKind == JsonValueKind.String && double.TryParse(prop.GetString(), out var parsedValue))
                return parsedValue;
        }
        return 0.0;
    }

    public static int ExtractIntValue(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out var intValue))
                return intValue;
            if (prop.ValueKind == JsonValueKind.String && int.TryParse(prop.GetString(), out var parsedValue))
                return parsedValue;
        }
        return 0;
    }

    public static DateTime ExtractDateTimeValue(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
        {
            if (DateTime.TryParse(prop.GetString(), out var dateValue))
                return dateValue;
        }
        return DateTime.UtcNow;
    }

    public static DateTime? ExtractNullableDateTimeValue(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.Null) return null;
            if (prop.ValueKind == JsonValueKind.String && DateTime.TryParse(prop.GetString(), out var dateValue))
                return dateValue;
        }
        return null;
    }

    public static string? ExtractStringValue(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
            return prop.GetString();
        return null;
    }

    public static string? ExtractStringValue(Dictionary<string, object> dict, string key)
        => dict.TryGetValue(key, out var value) ? value?.ToString() : null;

    public static double ExtractDoubleValue(Dictionary<string, object> dict, string key)
    {
        if (dict.TryGetValue(key, out var value))
        {
            if (value is JsonElement element && element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var doubleValue))
                return doubleValue;
            if (double.TryParse(value?.ToString(), out var parsedValue))
                return parsedValue;
        }
        return 0.0;
    }

    public static bool ExtractBoolValue(Dictionary<string, object> dict, string key)
    {
        if (dict.TryGetValue(key, out var value))
        {
            if (value is JsonElement element && element.ValueKind == JsonValueKind.True)
                return true;
            if (bool.TryParse(value?.ToString(), out var boolValue))
                return boolValue;
        }
        return false;
    }

    public static object? ExtractObjectValue(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop))
        {
            return prop.ValueKind switch
            {
                JsonValueKind.String => prop.GetString(),
                JsonValueKind.Number => prop.TryGetDouble(out var d) ? d : prop.TryGetInt32(out var i) ? i : null,
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Null => null,
                _ => prop.GetRawText()
            };
        }
        return null;
    }

    public static List<string> ExtractStringList(JsonElement element, string propertyName)
    {
        var result = new List<string>();
        if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in prop.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                    result.Add(item.GetString() ?? "");
            }
        }
        return result;
    }

    public static Dictionary<string, double> ExtractDictionaryDoubleValues(JsonElement element, string? propertyName = null)
    {
        var result = new Dictionary<string, double>();
        var targetElement = propertyName != null
            ? element.TryGetProperty(propertyName, out var prop) ? prop : default
            : element;

        if (targetElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in targetElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetDouble(out var doubleValue))
                    result[property.Name] = doubleValue;
                else if (property.Value.ValueKind == JsonValueKind.String && double.TryParse(property.Value.GetString(), out var parsedValue))
                    result[property.Name] = parsedValue;
            }
        }
        return result;
    }

    public static Dictionary<string, object> ExtractDictionaryObjectValues(JsonElement element, string? propertyName = null)
    {
        var result = new Dictionary<string, object>();
        var targetElement = propertyName != null
            ? element.TryGetProperty(propertyName, out var prop) ? prop : default
            : element;

        if (targetElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in targetElement.EnumerateObject())
            {
                result[property.Name] = ExtractObjectValue(targetElement, property.Name) ?? new object();
            }
        }
        return result;
    }

    public static Dictionary<string, Dictionary<string, object>> ExtractNestedDictionary(JsonElement element)
    {
        var result = new Dictionary<string, Dictionary<string, object>>();
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var outerProperty in element.EnumerateObject())
            {
                var innerDict = new Dictionary<string, object>();
                if (outerProperty.Value.ValueKind == JsonValueKind.Object)
                {
                    foreach (var innerProperty in outerProperty.Value.EnumerateObject())
                    {
                        innerDict[innerProperty.Name] = ExtractObjectValue(outerProperty.Value, innerProperty.Name) ?? new object();
                    }
                }
                result[outerProperty.Name] = innerDict;
            }
        }
        return result;
    }
}
