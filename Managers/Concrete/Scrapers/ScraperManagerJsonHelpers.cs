using System.Text.Json;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// Stateless JSON-element shims shared across the narrow scraper-manager
/// impls. Carved from the private statics on the pre-split god-class
/// (T-0688 sub-slice 3). Not exposed as an interface — every method is a
/// pure mapping over inputs with no DI surface.
/// </summary>
internal static class ScraperManagerJsonHelpers
{
    public static int GetIntFromObject(object? value, int defaultValue = 0)
    {
        if (value == null) return defaultValue;

        if (value is JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Number)
                return element.GetInt32();
            if (element.ValueKind == JsonValueKind.String && int.TryParse(element.GetString(), out var strParsed))
                return strParsed;
            return defaultValue;
        }

        if (value is int intValue)
            return intValue;
        if (value is long longValue)
            return (int)longValue;
        if (value is double doubleValue)
            return (int)doubleValue;
        if (value is string strValue && int.TryParse(strValue, out var parsed))
            return parsed;

        try
        {
            return Convert.ToInt32(value);
        }
        catch
        {
            return defaultValue;
        }
    }

    public static int GetSafeInt(Dictionary<string, object> dict, string key, int defaultValue = 0)
    {
        if (dict.TryGetValue(key, out var value))
        {
            return GetIntFromObject(value, defaultValue);
        }
        return defaultValue;
    }

    public static double GetSafeDouble(Dictionary<string, object> dict, string key, double defaultValue = 0.0)
    {
        if (dict.TryGetValue(key, out var value))
        {
            if (value is JsonElement element && element.ValueKind == JsonValueKind.Number)
                return element.GetDouble();
            if (value is double doubleValue)
                return doubleValue;
            if (value is float floatValue)
                return floatValue;
            if (value is int intValue)
                return intValue;
            if (value is string strValue && double.TryParse(strValue, out var parsed))
                return parsed;
        }
        return defaultValue;
    }
}
