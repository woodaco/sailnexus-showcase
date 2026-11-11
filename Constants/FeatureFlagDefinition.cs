namespace SailNexus.Constants;

public enum FeatureFlagValueKind
{
    Bool,
    String,
}

/// <summary>
/// Declarative metadata for a single feature flag. The registry is the
/// single source of truth — DB rows in <c>FeatureFlagStates</c> only carry
/// overridden values, never metadata.
/// </summary>
/// <param name="Key">Strongly-typed identifier.</param>
/// <param name="Category">Used for grouping in the admin UI ("Alerts", "Scraping", ...).</param>
/// <param name="Kind">Value kind. <see cref="FeatureFlagValueKind.Bool"/> or <see cref="FeatureFlagValueKind.String"/>.</param>
/// <param name="Default">Default value (bool for Bool flags, string? for String flags).</param>
/// <param name="Description">Operator-facing description rendered in the admin UI.</param>
/// <param name="RequiresFlag">Optional dependency surfaced in the UI; toggling this flag on when its parent is off raises a warning.</param>
/// <param name="Validate">Optional validator for String flags. Returns null on success or an error message.</param>
/// <param name="Normalize">Optional normaliser for String flags. Runs after Validate; canonicalises stored form (e.g. dedup + sort CSV).</param>
public sealed record FeatureFlagDefinition(
    FeatureFlagKey Key,
    string Category,
    FeatureFlagValueKind Kind,
    object? Default,
    string Description,
    FeatureFlagKey? RequiresFlag = null,
    Func<string?, string?>? Validate = null,
    Func<string?, string?>? Normalize = null)
{
    public string Name => Key.ToString();
}
