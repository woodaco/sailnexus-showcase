using System.Globalization;

namespace SailNexus.Infrastructure;

/// <summary>
/// Strict env-var parser for bootstrap code. If the var is unset, returns the
/// documented default. If it IS set but malformed, logs a warning to
/// <see cref="Console.Error"/> (Serilog isn't guaranteed wired yet at this
/// point) and falls back to the default — so typos surface in the boot log
/// instead of silently becoming zero (the old TryParse-without-warning bug
/// class this task is closing).
/// </summary>
public static class EnvVarStrict
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static int GetInt(string name, int defaultValue)
    {
        var raw = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(raw)) return defaultValue;
        if (int.TryParse(raw.Trim(), NumberStyles.Integer, Inv, out var v)) return v;
        Warn(name, raw, "integer", defaultValue);
        return defaultValue;
    }

    public static long GetLong(string name, long defaultValue)
    {
        var raw = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(raw)) return defaultValue;
        if (long.TryParse(raw.Trim(), NumberStyles.Integer, Inv, out var v)) return v;
        Warn(name, raw, "long", defaultValue);
        return defaultValue;
    }

    public static double GetDouble(string name, double defaultValue)
    {
        var raw = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(raw)) return defaultValue;
        if (double.TryParse(raw.Trim(), NumberStyles.Float, Inv, out var v)) return v;
        Warn(name, raw, "double", defaultValue);
        return defaultValue;
    }

    public static bool GetBool(string name, bool defaultValue)
    {
        var raw = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(raw)) return defaultValue;
        var t = raw.Trim();
        if (t.Equals("true", StringComparison.OrdinalIgnoreCase) || t == "1" ||
            t.Equals("yes", StringComparison.OrdinalIgnoreCase)) return true;
        if (t.Equals("false", StringComparison.OrdinalIgnoreCase) || t == "0" ||
            t.Equals("no", StringComparison.OrdinalIgnoreCase)) return false;
        Warn(name, raw, "bool (true/false/1/0/yes/no)", defaultValue);
        return defaultValue;
    }

    public static int GetIntInRange(string name, int defaultValue, int min, int max)
    {
        var raw = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(raw)) return defaultValue;
        if (int.TryParse(raw.Trim(), NumberStyles.Integer, Inv, out var v) && v >= min && v <= max)
            return v;
        Warn(name, raw, $"integer in [{min}..{max}]", defaultValue);
        return defaultValue;
    }

    private static void Warn(string name, string raw, string expected, object def) =>
        Console.Error.WriteLine(
            $"[EnvVarStrict] WARN env var {name}=\"{raw}\" is not a valid {expected}; using default {def}");
}
