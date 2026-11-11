namespace SailNexus.DTOs.Users;

public class RegisterResponse
{
    public string UserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public bool RequiresEmailVerification { get; set; }
    public string? VerificationToken { get; set; }
    public UserDto User { get; set; } = new();

    // Response metadata
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? ErrorCode { get; set; }
    public List<string>? Errors { get; set; }
}