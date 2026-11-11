using SailNexus.Models.Configuration;

namespace SailNexus.Services.Users;

/// <summary>
/// Reads, decrypts, and persists the single-row <see cref="OAuthConfiguration"/>.
/// The raw entity stores secrets encrypted via IDataProtector — callers should
/// use <see cref="ResolvedOAuthConfiguration"/> (decrypted, runtime-ready) for
/// anything that actually needs the secret value.
/// </summary>
public interface IOAuthConfigurationService
{
    /// <summary>Load the current configuration, creating a disabled default row if none exists.</summary>
    Task<OAuthConfiguration> GetRawAsync(CancellationToken cancellationToken = default);

    /// <summary>Load + decrypt for runtime use (auth handlers, startup scheme registration).</summary>
    Task<ResolvedOAuthConfiguration> GetResolvedAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Persist an admin update. Any plaintext secrets supplied in
    /// <paramref name="plaintextGoogleSecret"/> / <paramref name="plaintextApplePrivateKey"/>
    /// are encrypted before persistence. Null values mean "leave unchanged";
    /// empty strings explicitly clear the stored secret.
    /// </summary>
    Task<OAuthConfiguration> UpdateAsync(
        OAuthConfigurationUpdateInput input,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Runtime, decrypted view of the OAuth configuration. Only created via
/// <see cref="IOAuthConfigurationService.GetResolvedAsync"/>.
/// </summary>
public sealed class ResolvedOAuthConfiguration
{
    public bool GoogleEnabled { get; init; }
    public string? GoogleClientId { get; init; }
    public string? GoogleClientSecret { get; init; }

    public bool AppleEnabled { get; init; }
    public string? AppleClientId { get; init; }
    public string? AppleTeamId { get; init; }
    public string? AppleKeyId { get; init; }
    public string? ApplePrivateKeyPem { get; init; }

    public string CallbackBaseUrl { get; init; } = string.Empty;
    public string FrontendCallbackPath { get; init; } = "/auth/oauth/callback";

    /// <summary>True if Google is both toggled on and has the minimum fields populated.</summary>
    public bool IsGoogleReady =>
        GoogleEnabled
        && !string.IsNullOrWhiteSpace(GoogleClientId)
        && !string.IsNullOrWhiteSpace(GoogleClientSecret);

    /// <summary>True if Apple is both toggled on and has the minimum fields populated.</summary>
    public bool IsAppleReady =>
        AppleEnabled
        && !string.IsNullOrWhiteSpace(AppleClientId)
        && !string.IsNullOrWhiteSpace(AppleTeamId)
        && !string.IsNullOrWhiteSpace(AppleKeyId)
        && !string.IsNullOrWhiteSpace(ApplePrivateKeyPem);
}

/// <summary>
/// Admin update payload. <c>null</c> values mean "do not change this field".
/// For the two secret fields, <c>""</c> (empty string) means "clear the stored secret".
/// </summary>
public sealed class OAuthConfigurationUpdateInput
{
    public bool? GoogleEnabled { get; set; }
    public string? GoogleClientId { get; set; }
    public string? GoogleClientSecretPlaintext { get; set; }

    public bool? AppleEnabled { get; set; }
    public string? AppleClientId { get; set; }
    public string? AppleTeamId { get; set; }
    public string? AppleKeyId { get; set; }
    public string? ApplePrivateKeyPemPlaintext { get; set; }

    public string? CallbackBaseUrl { get; set; }
    public string? FrontendCallbackPath { get; set; }
}
