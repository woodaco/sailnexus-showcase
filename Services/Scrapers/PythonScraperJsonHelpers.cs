using System.Text.Json;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// JSON-element helpers shared by the narrow Python-scraper client implementations
/// (Health, Workers, Crawl4Ai sessions, etc.). Previously lived as private static
/// helpers on the god <c>PythonScraperService</c> partial class — extracted to an
/// internal static class during the T-0688 Wave D split so each narrow impl can
/// call them without inheriting from a shared base partial.
/// </summary>
internal static class PythonScraperJsonHelpers
{
    /// <summary>
    /// Safely extract an integer from an object that may be JsonElement, int, long, or string.
    /// This is necessary because deserialized JSON contains JsonElement objects, not primitive types.
    /// </summary>
    internal static int GetIntFromObject(object? value, int defaultValue = 0)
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

    /// <summary>
    /// Safely extract a boolean from an object that may be JsonElement, bool, or string.
    /// </summary>
    internal static bool GetBoolFromObject(object? value, bool defaultValue = false)
    {
        if (value == null) return defaultValue;

        if (value is JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.True)
                return true;
            if (element.ValueKind == JsonValueKind.False)
                return false;
            if (element.ValueKind == JsonValueKind.String)
            {
                var str = element.GetString();
                if (bool.TryParse(str, out var boolResult))
                    return boolResult;
                if (str == "1") return true;
                if (str == "0") return false;
            }
            return defaultValue;
        }

        if (value is bool boolValue)
            return boolValue;
        if (value is string strValue)
        {
            if (bool.TryParse(strValue, out var parsed))
                return parsed;
            if (strValue == "1") return true;
            if (strValue == "0") return false;
        }

        try
        {
            return Convert.ToBoolean(value);
        }
        catch
        {
            return defaultValue;
        }
    }

    internal static double CalculateSessionProgress(Dictionary<string, object> session)
    {
        var completed = session.TryGetValue("completed", out var c) ? GetIntFromObject(c) : 0;
        var total = session.TryGetValue("total", out var t) ? GetIntFromObject(t) : 0;

        if (total > 0 && completed >= 0)
            return Math.Min(100.0, (double)completed / total * 100.0);

        return 0.0;
    }

    internal static double CalculateSessionSuccessRate(Dictionary<string, object> session)
    {
        var completed = session.TryGetValue("completed", out var c) ? GetIntFromObject(c) : 0;
        var failed = session.TryGetValue("failed", out var f) ? GetIntFromObject(f) : 0;
        var total = completed + failed;

        if (total > 0)
            return Math.Round((double)completed / total * 100.0, 1);

        return 0.0;
    }
}
