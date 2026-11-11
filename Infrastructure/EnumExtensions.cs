using System.Text;

namespace SailNexus.Infrastructure;

/// <summary>
/// Extension methods for enum types to provide consistent string conversion.
/// </summary>
public static class EnumExtensions
{
    /// <summary>
    /// Converts an enum value to its lowercase string representation.
    /// </summary>
    public static string ToLowerString<T>(this T value) where T : struct, Enum
    {
        return value.ToString().ToLowerInvariant();
    }

    /// <summary>
    /// Converts an enum value to its snake_case string representation.
    /// </summary>
    public static string ToSnakeCaseString<T>(this T value) where T : struct, Enum
    {
        var input = value.ToString();
        if (string.IsNullOrEmpty(input))
            return input;

        var sb = new StringBuilder();
        for (int i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (char.IsUpper(c) && i > 0)
                sb.Append('_');
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    /// <summary>
    /// Attempts to parse a string to an enum value using case-insensitive matching.
    /// </summary>
    public static bool TryParseInsensitive<T>(string? value, out T result) where T : struct, Enum
    {
        if (string.IsNullOrEmpty(value))
        {
            result = default;
            return false;
        }

        return Enum.TryParse(value, ignoreCase: true, out result);
    }
}
