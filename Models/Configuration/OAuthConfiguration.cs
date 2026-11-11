namespace SailNexus.Models.Configuration;

/// <summary>
/// Single-row DB-driven configuration for external OAuth providers
/// (Google + Apple). Secrets are stored encrypted at rest via
/// IDataProtectionProvider — callers must decrypt before handing the
/// values to the authentication handlers.
/// </summary>
public class OAuthConfiguration
{
    public int Id { get; set; }

    // ---- Google ----

    /// <summary>Google OAuth client ID (public). Empty/null = Google disabled.</summary>
    public string? GoogleClientId { get; set; }

    /// <summary>
    /// Google OAuth client secret, encrypted via IDataProtector with purpose
    /// "SailNexus.OAuth.Secret.v1". Never stored or transmitted in plaintext.
    /// </summary>
    public string? GoogleClientSecretEncrypted { get; set; }

    /// <summary>Operator toggle — when false the Google scheme is not registered at startup.</summary>
    public bool GoogleEnabled { get; set; }

    // ---- Apple ----

    /// <summary>Apple Services ID (the "client id" for Sign in with Apple).</summary>
    public string? AppleClientId { get; set; }

    /// <summary>Apple Developer Team ID (10-char alphanumeric).</summary>
    public string? AppleTeamId { get; set; }

    /// <summary>Apple Key ID from the Sign in with Apple private key.</summary>
    public string? AppleKeyId { get; set; }

    /// <summary>
    /// PEM-encoded Apple private key (.p8) contents, encrypted via
    /// IDataProtector with purpose "SailNexus.OAuth.Secret.v1".
    /// </summary>
    public string? ApplePrivateKeyEncrypted { get; set; }

    /// <summary>Operator toggle — when false the Apple scheme is not registered at startup.</summary>
    public bool AppleEnabled { get; set; }

    // ---- Shared ----

    /// <summary>
    /// Public base URL used to build OAuth redirect URIs (e.g. "https://sailnexus.com").
    /// Must match exactly what is registered with Google/Apple. Leave empty to use the
    /// current request's scheme+host (useful for local dev).
    /// </summary>
    public string CallbackBaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Relative frontend path the OAuth callback redirects the browser to after
    /// issuing the JWT+refresh pair. Tokens are attached as URL fragments.
    /// </summary>
    public string FrontendCallbackPath { get; set; } = "/auth/oauth/callback";

    public DateTime? UpdatedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
