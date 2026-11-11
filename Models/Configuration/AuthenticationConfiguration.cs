namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration for authentication, MFA, and JWT token settings.
/// All auth-related settings should be defined here, not hardcoded.
/// </summary>
public class AuthenticationConfiguration
{
    public int Id { get; set; }

    #region JWT Token Settings

    /// <summary>
    /// Access token expiration in minutes.
    /// Default: 30 minutes.
    /// </summary>
    public int AccessTokenExpirationMinutes { get; set; } = 30;

    /// <summary>
    /// Refresh token expiration in days.
    /// Default: 7 days.
    /// </summary>
    public int RefreshTokenExpirationDays { get; set; } = 7;

    /// <summary>
    /// Remember me token expiration in days.
    /// Default: 30 days.
    /// </summary>
    public int RememberMeTokenExpirationDays { get; set; } = 30;

    /// <summary>
    /// Clock skew allowance in minutes for token validation.
    /// Default: 5 minutes.
    /// </summary>
    public int TokenClockSkewMinutes { get; set; } = 5;

    /// <summary>
    /// Hours for token time window validation (prevent replay attacks).
    /// Default: 1 hour.
    /// </summary>
    public int TokenTimeWindowHours { get; set; } = 1;

    /// <summary>
    /// Hours for extended token validation window.
    /// Default: 24 hours.
    /// </summary>
    public int ExtendedTokenWindowHours { get; set; } = 24;

    #endregion

    #region MFA Settings

    /// <summary>
    /// TOTP step duration in seconds (time window for codes).
    /// Default: 30 seconds.
    /// </summary>
    public int TotpStepSeconds { get; set; } = 30;

    /// <summary>
    /// Number of digits in TOTP codes.
    /// Default: 6 digits.
    /// </summary>
    public int TotpDigits { get; set; } = 6;

    /// <summary>
    /// Number of recovery codes to generate.
    /// Default: 10 codes.
    /// </summary>
    public int RecoveryCodeCount { get; set; } = 10;

    /// <summary>
    /// Maximum failed MFA attempts before lockout.
    /// Default: 5 attempts.
    /// </summary>
    public int MaxMfaFailedAttempts { get; set; } = 5;

    /// <summary>
    /// MFA lockout duration in minutes.
    /// Default: 15 minutes.
    /// </summary>
    public int MfaLockoutMinutes { get; set; } = 15;

    /// <summary>
    /// MFA code validity in minutes.
    /// Default: 5 minutes.
    /// </summary>
    public int MfaCodeValidityMinutes { get; set; } = 5;

    /// <summary>
    /// Maximum MFA verification attempts per code.
    /// Default: 3 attempts.
    /// </summary>
    public int MaxMfaVerificationAttempts { get; set; } = 3;

    #endregion

    #region Account Lockout

    /// <summary>
    /// Default account lockout duration in minutes.
    /// Default: 30 minutes.
    /// </summary>
    public int DefaultLockoutMinutes { get; set; } = 30;

    /// <summary>
    /// Maximum failed login attempts before lockout.
    /// Default: 5 attempts.
    /// </summary>
    public int MaxFailedAccessAttempts { get; set; } = 5;

    /// <summary>
    /// Hours to retain login history.
    /// Default: 720 hours (30 days).
    /// </summary>
    public int LoginHistoryRetentionHours { get; set; } = 720;

    #endregion

    #region Security Monitoring

    /// <summary>
    /// Minutes window for suspicious activity detection.
    /// Default: 1 minute.
    /// </summary>
    public int SuspiciousActivityWindowMinutes { get; set; } = 1;

    /// <summary>
    /// Minutes window for failed attempt monitoring.
    /// Default: 15 minutes.
    /// </summary>
    public int FailedAttemptWindowMinutes { get; set; } = 15;

    /// <summary>
    /// Minutes window for IP-based rate limiting.
    /// Default: 5 minutes.
    /// </summary>
    public int IpRateLimitWindowMinutes { get; set; } = 5;

    /// <summary>
    /// Hours lookback for security dashboard.
    /// Default: 1 hour.
    /// </summary>
    public int SecurityDashboardLookbackHours { get; set; } = 1;

    /// <summary>
    /// Hours for security event aggregation.
    /// Default: 1 hour.
    /// </summary>
    public int SecurityEventAggregationHours { get; set; } = 1;

    /// <summary>
    /// Maximum reasonable travel speed for geolocation anomaly detection (km/h).
    /// Default: 1200 km/h.
    /// </summary>
    public double MaxReasonableTravelSpeedKmh { get; set; } = 1200.0;

    #endregion

    #region Rate Limiting

    /// <summary>
    /// Maximum rate limit violations before IP blocking.
    /// Default: 5 violations.
    /// </summary>
    public int MaxRateLimitViolations { get; set; } = 5;

    /// <summary>
    /// Default requests per minute for rate limiting.
    /// Default: 1000 requests.
    /// </summary>
    public int DefaultRequestsPerMinute { get; set; } = 1000;

    #endregion

    #region Audit Fields

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #endregion
}
