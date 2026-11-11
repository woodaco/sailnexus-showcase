namespace SailNexus.Infrastructure;

/// <summary>
/// Helper for parsing boolean values from Dictionary&lt;string, object&gt; entries,
/// replacing fragile .ToString() == "true" patterns.
/// </summary>
public static class BoolParsingHelper
{
    /// <summary>
    /// Parses a boolean value from an object that may be a bool, string, or null.
    /// Handles "true", "True", "TRUE", "false", "False", "FALSE", and actual bool values.
    /// </summary>
    public static bool ParseBool(object? value, bool defaultValue = false)
    {
        if (value is null)
            return defaultValue;

        if (value is bool b)
            return b;

        if (value is System.Text.Json.JsonElement jsonElement)
        {
            if (jsonElement.ValueKind == System.Text.Json.JsonValueKind.True)
                return true;
            if (jsonElement.ValueKind == System.Text.Json.JsonValueKind.False)
                return false;
            if (jsonElement.ValueKind == System.Text.Json.JsonValueKind.String)
                return bool.TryParse(jsonElement.GetString(), out var parsed) && parsed;
            return defaultValue;
        }

        var str = value.ToString();
        if (bool.TryParse(str, out var result))
            return result;

        return defaultValue;
    }

    /// <summary>
    /// Parses an integer value from an object that may be an int, string, or null.
    /// </summary>
    public static int ParseInt(object? value, int defaultValue = 0)
    {
        if (value is null)
            return defaultValue;

        if (value is int i)
            return i;

        if (value is long l)
            return (int)l;

        if (value is double d)
            return (int)d;

        if (value is System.Text.Json.JsonElement jsonElement)
        {
            if (jsonElement.ValueKind == System.Text.Json.JsonValueKind.Number)
                return jsonElement.TryGetInt32(out var jsonInt) ? jsonInt : defaultValue;
            if (jsonElement.ValueKind == System.Text.Json.JsonValueKind.String)
                return int.TryParse(jsonElement.GetString(), out var parsed) ? parsed : defaultValue;
            return defaultValue;
        }

        var str = value.ToString();
        if (int.TryParse(str, out var result))
            return result;

        return defaultValue;
    }
}
