using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Security;

/// <summary>
/// Represents the MFA setup configuration for a user.
/// Stores the encrypted TOTP secret, recovery codes, and MFA status.
/// </summary>
public class MfaSetup
{
    /// <summary>
    /// Primary key for the MFA setup record
    /// </summary>
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// The ASP.NET Identity user ID this MFA setup belongs to
    /// </summary>
    [Required]
    [MaxLength(450)]
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// The encrypted TOTP secret key used for generating codes.
    /// This is Base32 encoded and encrypted at rest.
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string EncryptedSecretKey { get; set; } = string.Empty;

    /// <summary>
    /// JSON array of hashed recovery codes.
    /// Each code can only be used once and is removed after use.
    /// </summary>
    [MaxLength(2000)]
    public string? RecoveryCodesJson { get; set; }

    /// <summary>
    /// The number of remaining unused recovery codes
    /// </summary>
    public int RemainingRecoveryCodes { get; set; }

    /// <summary>
    /// Indicates whether MFA is currently enabled for this user
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// The date and time when MFA was enabled
    /// </summary>
    public DateTime? EnabledAt { get; set; }

    /// <summary>
    /// The date and time when MFA was last successfully used for authentication
    /// </summary>
    public DateTime? LastUsedAt { get; set; }

    /// <summary>
    /// The date and time when this MFA setup was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// The date and time when this MFA setup was last updated
    /// </summary>
    public DateTime? UpdatedAt { get; set; }

    // W2-12: FailedAttempts + LockoutEndTime removed. MFA lockout state lives
    // exclusively in Redis (see MfaService.GetMfaLockoutStateAsync /
    // RegisterFailedMfaAttemptAsync), which is the path MfaController actually
    // calls. The DB columns were a dead parallel system written by
    // ValidateTotpCodeAsync but never consulted by the validate endpoints.

    /// <summary>
    /// The type of authenticator app configured (for display purposes)
    /// </summary>
    [MaxLength(100)]
    public string? AuthenticatorType { get; set; }
}

/// <summary>
/// DTO for returning MFA setup information to the client
/// </summary>
public class MfaSetupResponse
{
    /// <summary>
    /// The otpauth:// URI for QR code generation
    /// </summary>
    public string QrCodeUri { get; set; } = string.Empty;

    /// <summary>
    /// The secret key formatted for manual entry (Base32)
    /// </summary>
    public string ManualEntryKey { get; set; } = string.Empty;

    /// <summary>
    /// The account name displayed in the authenticator app
    /// </summary>
    public string AccountName { get; set; } = string.Empty;

    /// <summary>
    /// The issuer name displayed in the authenticator app
    /// </summary>
    public string Issuer { get; set; } = string.Empty;
}

/// <summary>
/// DTO for enabling MFA with verification code
/// </summary>
public class EnableMfaRequest
{
    /// <summary>
    /// The 6-digit TOTP code from the authenticator app
    /// </summary>
    [Required]
    [StringLength(6, MinimumLength = 6)]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "Code must be exactly 6 digits")]
    public string Code { get; set; } = string.Empty;
}

/// <summary>
/// DTO for disabling MFA with verification
/// </summary>
public class DisableMfaRequest
{
    /// <summary>
    /// The 6-digit TOTP code from the authenticator app OR a recovery code
    /// </summary>
    [Required]
    public string Code { get; set; } = string.Empty;
}

/// <summary>
/// DTO for validating MFA during login
/// </summary>
public class ValidateMfaRequest
{
    /// <summary>
    /// The 6-digit TOTP code from the authenticator app
    /// </summary>
    [Required]
    [StringLength(6, MinimumLength = 6)]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "Code must be exactly 6 digits")]
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// When true, the server registers a trusted-device cookie so this
    /// browser can skip the MFA challenge on future logins for the
    /// duration of the cookie (default 30 days).
    /// </summary>
    public bool RememberDevice { get; set; }
}

/// <summary>
/// DTO for validating a recovery code
/// </summary>
public class ValidateRecoveryCodeRequest
{
    /// <summary>
    /// The recovery code in format XXXXX-XXXXX
    /// </summary>
    [Required]
    [RegularExpression(@"^\d{5}-\d{5}$", ErrorMessage = "Recovery code must be in format XXXXX-XXXXX")]
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// When true, the server registers a trusted-device cookie so this
    /// browser can skip the MFA challenge on future logins.
    /// </summary>
    public bool RememberDevice { get; set; }
}

/// <summary>
/// DTO for returning recovery codes to the user
/// </summary>
public class RecoveryCodesResponse
{
    /// <summary>
    /// Array of new recovery codes
    /// </summary>
    public string[] RecoveryCodes { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Message indicating these codes should be stored securely
    /// </summary>
    public string Message { get; set; } = "Store these recovery codes in a safe place. Each code can only be used once.";
}

/// <summary>
/// DTO for MFA status check response
/// </summary>
public class MfaStatusResponse
{
    /// <summary>
    /// Whether MFA is currently enabled
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// When MFA was enabled (if enabled)
    /// </summary>
    public DateTime? EnabledAt { get; set; }

    /// <summary>
    /// When MFA was last used (if enabled)
    /// </summary>
    public DateTime? LastUsedAt { get; set; }

    /// <summary>
    /// Number of remaining recovery codes
    /// </summary>
    public int RemainingRecoveryCodes { get; set; }

    /// <summary>
    /// Type of authenticator configured
    /// </summary>
    public string? AuthenticatorType { get; set; }
}

public class MfaValidationResult
{
    /// <summary>
    /// Whether the validation was successful
    /// </summary>
    public bool IsValid { get; set; }

    /// <summary>
    /// Error message if validation failed
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Whether the user is locked out due to too many failed attempts
    /// </summary>
    public bool IsLockedOut { get; set; }

    /// <summary>
    /// When the lockout ends (if locked out)
    /// </summary>
    public DateTime? LockoutEndTime { get; set; }

    /// <summary>
    /// Number of remaining attempts before lockout
    /// </summary>
    public int? RemainingAttempts { get; set; }
}
