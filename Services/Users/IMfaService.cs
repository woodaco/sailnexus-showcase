using SailNexus.Models.Security;

namespace SailNexus.Services.Users;

/// <summary>
/// Service interface for Multi-Factor Authentication (MFA) operations.
/// Implements TOTP (RFC 6238) with recovery codes for backup authentication.
/// </summary>
public interface IMfaService
{
    /// <summary>
    /// Generates MFA setup data for a user including QR code URI and manual entry key.
    /// The setup is stored temporarily until enabled via verification.
    /// </summary>
    /// <param name="userId">The ASP.NET Identity user ID</param>
    /// <returns>MFA setup response containing QR code URI and manual entry key</returns>
    Task<MfaSetupResponse> GenerateSetupCodeAsync(string userId);

    Task<MfaValidationResult> ValidateTotpCodeAsync(string userId, string code);

    Task<bool> EnableMfaAsync(string userId, string code);

    Task<bool> DisableMfaAsync(string userId, string code);

    /// <summary>
    /// W2-5: admin-only force-disable. Skips the TOTP-code requirement that
    /// <see cref="DisableMfaAsync"/> enforces for the user-driven path, deletes
    /// the <c>MfaSetup</c> row, and clears the Redis lockout counter so the
    /// user's next login proceeds without an MFA prompt. Callers MUST be in
    /// the Admin or SuperAdmin role.
    /// </summary>
    Task<bool> ForceDisableAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates new recovery codes for a user, replacing any existing codes.
    /// Recovery codes are one-time use backup codes for MFA.
    /// </summary>
    /// <param name="userId">The ASP.NET Identity user ID</param>
    /// <returns>Array of new recovery codes (10 codes)</returns>
    Task<string[]> GenerateRecoveryCodesAsync(string userId);

    Task<MfaValidationResult> ValidateRecoveryCodeAsync(string userId, string code);

    Task<bool> IsMfaEnabledAsync(string userId);

    Task<MfaStatusResponse> GetMfaStatusAsync(string userId);

    Task RecordSuccessfulVerificationAsync(string userId);

    /// <summary>
    /// Returns the cache-backed MFA lockout state for a user.
    /// IsLockedOut=true once <see cref="MfaLockoutThreshold"/> failed attempts
    /// have accumulated within <see cref="MfaLockoutWindow"/>; lockout itself
    /// lasts <see cref="MfaLockoutDuration"/>.
    /// </summary>
    Task<MfaLockoutState> GetMfaLockoutStateAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records a failed MFA verification attempt against the cache-backed lockout
    /// counter and applies a fresh lockout once the threshold is reached.
    /// Returns the post-increment lockout state.
    /// </summary>
    Task<MfaLockoutState> RegisterFailedMfaAttemptAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clears the cache-backed lockout counter and active lockout for a user.
    /// Called on successful MFA verification.
    /// </summary>
    Task ClearMfaLockoutAsync(string userId, CancellationToken cancellationToken = default);
}

public sealed class MfaLockoutState
{
    public bool IsLockedOut { get; init; }
    public DateTime? LockoutEndTime { get; init; }
    public int FailedAttempts { get; init; }
    public int RemainingAttempts { get; init; }
    public TimeSpan? RetryAfter { get; init; }
}
