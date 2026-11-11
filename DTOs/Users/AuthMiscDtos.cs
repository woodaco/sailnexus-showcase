namespace SailNexus.DTOs.Users;

/// <summary>
/// Lightweight provider entry for the /api/auth/oauth/providers payload.
/// </summary>
public class OAuthProviderInfoDto
{
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}

/// <summary>
/// One row in the active-sessions / device-management list (T-0132).
/// </summary>
public class SessionInfoDto
{
    public Guid Id { get; set; }
    public string DeviceLabel { get; set; } = string.Empty;
    public string? UserAgent { get; set; }
    public string? IpAddress { get; set; }
    public string? Location { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime LastActivity { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsCurrent { get; set; }
}

/// <summary>
/// CSRF token returned to the SPA on app boot. The SPA stores the
/// <see cref="Token"/> and echoes it back in the <see cref="HeaderName"/>
/// header for every state-changing request; the matching
/// <see cref="CookieName"/> cookie is set as a side effect of the GET.
/// </summary>
public class CsrfTokenResponse
{
    public string Token { get; set; } = string.Empty;

    public string HeaderName { get; set; } = "X-XSRF-TOKEN";

    public string CookieName { get; set; } = "XSRF-TOKEN";
}
