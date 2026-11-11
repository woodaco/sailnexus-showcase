using System.Collections.Frozen;

namespace SailNexus.Constants;

/// <summary>
/// The canonical list of active feature flags. Currently empty — see
/// <see cref="FeatureFlagKey"/>.
///
/// Add a flag by adding an enum member to <see cref="FeatureFlagKey"/> and
/// a definition here.
/// </summary>
public static class FeatureFlagRegistry
{
    public static readonly IReadOnlyList<FeatureFlagDefinition> All = [];

    private static readonly FrozenDictionary<FeatureFlagKey, FeatureFlagDefinition> _byKey =
        All.ToFrozenDictionary(d => d.Key);

    private static readonly FrozenDictionary<string, FeatureFlagDefinition> _byName =
        All.ToFrozenDictionary(d => d.Name, StringComparer.OrdinalIgnoreCase);

    public static FeatureFlagDefinition Get(FeatureFlagKey key) => _byKey[key];

    public static bool TryGet(string name, out FeatureFlagDefinition definition) =>
        _byName.TryGetValue(name, out definition!);

    /// <summary>
    /// Validates that the raw value matches the flag's declared kind, then
    /// normalises it to the canonical persisted string form. Returns the
    /// normalised string on success or throws <see cref="ArgumentException"/>
    /// with a human-readable message on failure.
    /// </summary>
    public static string ValidateAndNormalize(FeatureFlagDefinition definition, object? rawValue)
    {
        switch (definition.Kind)
        {
            case FeatureFlagValueKind.Bool:
            {
                bool parsed = rawValue switch
                {
                    bool b => b,
                    string s when bool.TryParse(s, out var b) => b,
                    System.Text.Json.JsonElement je when je.ValueKind == System.Text.Json.JsonValueKind.True => true,
                    System.Text.Json.JsonElement je when je.ValueKind == System.Text.Json.JsonValueKind.False => false,
                    _ => throw new ArgumentException($"Flag '{definition.Name}' requires a boolean value.")
                };
                return parsed ? "true" : "false";
            }

            case FeatureFlagValueKind.String:
            {
                string? str = rawValue switch
                {
                    null => null,
                    string s => s,
                    System.Text.Json.JsonElement je when je.ValueKind == System.Text.Json.JsonValueKind.Null => null,
                    System.Text.Json.JsonElement je when je.ValueKind == System.Text.Json.JsonValueKind.String => je.GetString(),
                    _ => throw new ArgumentException($"Flag '{definition.Name}' requires a string value.")
                };

                if (definition.Validate is not null)
                {
                    var error = definition.Validate(str);
                    if (error is not null)
                        throw new ArgumentException($"Flag '{definition.Name}': {error}");
                }

                if (definition.Normalize is not null)
                    str = definition.Normalize(str);

                return str ?? string.Empty;
            }

            default:
                throw new InvalidOperationException($"Unsupported flag kind {definition.Kind}.");
        }
    }

    /// <summary>
    /// Parses a stored string back into a typed value. Used when hydrating
    /// the in-memory cache from DB rows and when returning snapshots.
    /// </summary>
    public static object? Parse(FeatureFlagDefinition definition, string? stored)
    {
        if (stored is null) return definition.Default;

        return definition.Kind switch
        {
            FeatureFlagValueKind.Bool => bool.TryParse(stored, out var b) ? b : definition.Default,
            FeatureFlagValueKind.String => string.IsNullOrEmpty(stored) ? null : stored,
            _ => definition.Default,
        };
    }
}
