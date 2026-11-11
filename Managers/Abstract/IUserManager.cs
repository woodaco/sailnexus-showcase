using SailNexus.DTOs.Users;

namespace SailNexus.Managers.Abstract;

public interface IUserManager
{
    Task<LoginResponse> LoginAsync(UserLoginRequest request);
    Task<RegisterResponse> RegisterAsync(UserRegistrationRequest request, CancellationToken cancellationToken = default);
    Task<TokenRefreshResponse> RefreshTokenAsync(RefreshTokenRequest request);
    /// <summary>
    /// Changes the password, ends every session of the user and starts the caller a new one
    /// (S19). Returns the new session's token pair. <paramref name="callerTokenLifetime"/> (the
    /// caller's access token exp - iat) keeps a "remember me" sign-in remembered.
    /// </summary>
    Task<SessionTokensDto> ChangePasswordAsync(string userId, PasswordChangeRequest request, TimeSpan? callerTokenLifetime = null, string? ipAddress = null);
    Task<UserDto> GetUserProfileAsync(string userId);
    Task UpdateUserProfileAsync(string userId, UserDto userDto, CancellationToken cancellationToken = default);
    Task SendPasswordResetEmailAsync(string email);
    Task<bool> ResetPasswordAsync(string userId, string token, string newPassword);
    Task<bool> VerifyEmailAsync(string userId, string token);
    Task ResendEmailVerificationAsync(string email);
    Task<bool> EnableTwoFactorAuthAsync(string userId);
}
