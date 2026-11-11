namespace SailNexus.DTOs.Users;

public class LoginResponse
{
    public string Token { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public UserDto User { get; set; } = new();
    public List<string> Roles { get; set; } = new();
    public bool RequiresTwoFactor { get; set; }
    public bool RequiresPasswordChange { get; set; }

    /// <summary>
    /// Short-lived MFA-pending token for 2FA verification flow.
    /// Only set when RequiresTwoFactor is true. Does NOT grant full access.
    /// </summary>
    public string? MfaToken { get; set; }

    // Response metadata
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? ErrorCode { get; set; }
}