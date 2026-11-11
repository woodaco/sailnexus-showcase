namespace SailNexus.DTOs.Users;

public class TokenRefreshResponse
{
    /// <summary>
    /// JWT access token. Null if MFA verification is required.
    /// </summary>
    public string? Token { get; set; }

    /// <summary>
    /// Refresh token for obtaining new access tokens. Null if MFA verification is required.
    /// </summary>
    public string? RefreshToken { get; set; }

    public UserDto? User { get; set; }

    /// <summary>
    /// Indicates whether MFA verification is required before full authentication
    /// </summary>
    public bool RequiresMfa { get; set; }

    /// <summary>
    /// Temporary token used for MFA verification. Only set when RequiresMfa is true.
    /// This token should be passed to the MFA validation endpoint.
    /// </summary>
    public string? MfaToken { get; set; }

    /// <summary>
    /// S18: the session (refresh-token family) the tokens belong to — the access
    /// token's <c>sid</c>. Server-side only: the refresh endpoint uses it to touch
    /// the session row; it is never serialized.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Guid? SessionId { get; set; }

    // Response metadata
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? ErrorCode { get; set; }
}
