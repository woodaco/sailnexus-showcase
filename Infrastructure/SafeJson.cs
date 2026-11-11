using System.Text.Json;

namespace SailNexus.Infrastructure;

/// <summary>
/// Tolerant JSON deserialization for <c>[NotMapped]</c> computed-property
/// getters on EF entities.
///
/// <para>
/// Several entity types expose <c>Xxx</c> / <c>XxxJson</c> property pairs
/// where the consumer reads <c>Xxx</c> as a <see cref="List{T}"/> /
/// <see cref="Dictionary{TKey,TValue}"/> and the backing
/// <c>XxxJson</c> column stores the serialized form. When that column
/// holds legacy/malformed data (wrong schema, non-numeric strings where
/// decimals were expected, truncated JSON from an old migration), raw
/// <see cref="JsonSerializer.Deserialize{T}(string,JsonSerializerOptions)"/>
/// throws <see cref="JsonException"/> / <see cref="FormatException"/>
/// inside the getter — and every downstream serialization (SignalR
/// responses, MVC view models, admin dashboards) bubbles that up as an
/// HTTP 500.
/// </para>
///
/// <para>
/// <see cref="TryDeserialize{T}(string)"/> returns <c>default(T)</c> on
/// any of the exception types EF + System.Text.Json can raise, so bad
/// rows produce empty collections instead of crashing. The raw column
/// stays intact so operators can inspect it.
/// </para>
///
/// <para>
/// This centralizes the pattern that <c>Models/Common/UserPreferences.cs</c>
/// implemented inline — every other <c>[NotMapped]</c> getter in
/// <c>Models/</c> should call this instead of <see cref="JsonSerializer"/>
/// directly.
/// </para>
/// </summary>
public static class SafeJson
{
    /// <summary>
    /// Attempts to deserialize <paramref name="raw"/> as <typeparamref name="T"/>.
    /// Returns <c>default(T)</c> on empty/null input or any recognized
    /// deserialization failure.
    /// </summary>
    /// <typeparam name="T">Target type for deserialization.</typeparam>
    /// <param name="raw">Raw JSON string from the database column.</param>
    /// <param name="options">Optional serializer options. Defaults to null.</param>
    public static T? TryDeserialize<T>(string? raw, JsonSerializerOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return default;
        }
        try
        {
            return JsonSerializer.Deserialize<T>(raw, options);
        }
        catch (JsonException)
        {
            return default;
        }
        catch (FormatException)
        {
            return default;
        }
        catch (NotSupportedException)
        {
            return default;
        }
    }

    /// <summary>
    /// Deserializes or returns a non-null fallback. Convenient for
    /// getters that want to expose an empty collection rather than
    /// <c>null</c>.
    /// </summary>
    public static T TryDeserializeOr<T>(string? raw, T fallback, JsonSerializerOptions? options = null)
    {
        var result = TryDeserialize<T>(raw, options);
        return result is null ? fallback : result;
    }

    /// <summary>
    /// Serialize a value to JSON. Thin wrapper kept here only so migrators
    /// have a single import point for the setter side of the getter/setter
    /// pair on JSON-backed properties.
    /// </summary>
    public static string Serialize<T>(T value, JsonSerializerOptions? options = null)
        => JsonSerializer.Serialize(value, options);
}
