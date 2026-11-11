namespace SailNexus.DTOs.Users;

/// <summary>
/// W2-7: request body for POST /api/auth/oauth/exchange.
/// </summary>
public sealed class OAuthExchangeRequest
{
    /// <summary>The one-time code the OAuth callback put in the URL fragment.</summary>
    public string Code { get; set; } = string.Empty;
}

/// <summary>
/// W2-7: response body for POST /api/auth/oauth/exchange.
/// </summary>
public sealed class OAuthExchangeResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string ReturnTo { get; set; } = string.Empty;
    public bool IsNewUser { get; set; }
    public bool IsNewLink { get; set; }

    /// <summary>
    /// S14 / FIND-081: the user has MFA enrolled. <see cref="AccessToken"/> and
    /// <see cref="RefreshToken"/> are empty; the SPA sends <see cref="MfaToken"/>
    /// to the MFA page exactly like a password login's MFA-pending response.
    /// </summary>
    public bool RequiresMfa { get; set; }
    public string? MfaToken { get; set; }

    /// <summary>The account email, shown on the MFA page. Set only when <see cref="RequiresMfa"/>.</summary>
    public string? Email { get; set; }
}
