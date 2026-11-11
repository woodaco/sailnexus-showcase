using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OtpNet;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Auth;
using SailNexus.Models.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SailNexus.Services.Users;

/// <summary>
/// MFA service implementation using TOTP (RFC 6238) with OtpNet library.
/// Provides secure secret storage with data protection API encryption.
/// </summary>
public class MfaService : IMfaService
{
    private readonly IdentityContext _identityContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IDataProtector _protector;
    private readonly IMemoryCache _cache;
    private readonly ICacheService _distributedCache;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MfaService> _logger;

    private const int TotpStepSeconds = 30;
    private const int TotpDigits = 6;
    private const int TotpTimeWindowSteps = 1; // Allow 1 step before/after for clock drift
    private const int RecoveryCodeCount = 10;
    private const string CacheKeyPrefix = "mfa_setup:";

    // Cache-backed (Redis) per-user MFA lockout for the validate endpoints.
    // Threshold = 5 failed attempts within a 15-minute rolling window.
    // Lockout duration = 15 minutes once threshold is reached.
    public const int MfaLockoutThreshold = 5;
    public static readonly TimeSpan MfaLockoutWindow = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan MfaLockoutDuration = TimeSpan.FromMinutes(15);
    private const string MfaLockoutKeyPrefix = "mfa-lockout:";

    public MfaService(
        IdentityContext identityContext,
        UserManager<ApplicationUser> userManager,
        IDataProtectionProvider dataProtectionProvider,
        IMemoryCache cache,
        ICacheService distributedCache,
        IConfiguration configuration,
        ILogger<MfaService> logger)
    {
        _identityContext = identityContext;
        _userManager = userManager;
        _protector = dataProtectionProvider.CreateProtector("SailNexus.MFA.SecretKey.v1");
        _cache = cache;
        _distributedCache = distributedCache;
        _configuration = configuration;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<MfaSetupResponse> GenerateSetupCodeAsync(string userId)
    {
        ArgumentNullException.ThrowIfNull(userId);

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            throw new ArgumentException("User not found", nameof(userId));
        }

        // Generate a new TOTP secret key (160 bits as per RFC 4226)
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        // Encrypt the secret for temporary storage
        var encryptedSecret = _protector.Protect(secretBase32);

        // Store in cache temporarily (10 minutes to complete setup)
        var cacheKey = $"{CacheKeyPrefix}{userId}";
        _cache.Set(cacheKey, encryptedSecret, TimeSpan.FromMinutes(10));

        var issuer = _configuration["Authentication:Totp:Issuer"] ?? "SailNexus";
        var accountName = user.Email ?? user.UserName ?? userId;

        // Generate otpauth URI for QR code
        var qrCodeUri = GenerateOtpAuthUri(secretBase32, accountName, issuer);

        // Format secret for manual entry (groups of 4)
        var manualEntryKey = FormatSecretForManualEntry(secretBase32);

        _logger.LogInformation("MFA setup initiated for user {UserId}", userId);

        return new MfaSetupResponse
        {
            QrCodeUri = qrCodeUri,
            ManualEntryKey = manualEntryKey,
            AccountName = accountName,
            Issuer = issuer
        };
    }

    /// <inheritdoc />
    public async Task<MfaValidationResult> ValidateTotpCodeAsync(string userId, string code)
    {
        ArgumentNullException.ThrowIfNull(userId);

        if (string.IsNullOrWhiteSpace(code) || code.Length != TotpDigits || !code.All(char.IsDigit))
        {
            return new MfaValidationResult
            {
                IsValid = false,
                ErrorMessage = "Invalid code format. Code must be exactly 6 digits."
            };
        }

        // W2-12: row-state lockout columns dropped. MfaController.Validate
        // gates this method through GetMfaLockoutStateAsync before calling.
        var mfaSetup = await GetMfaSetupAsync(userId);

        string? secretBase32 = null;

        // First check if this is during setup (secret in cache)
        var cacheKey = $"{CacheKeyPrefix}{userId}";
        if (_cache.TryGetValue(cacheKey, out string? cachedEncryptedSecret) && !string.IsNullOrEmpty(cachedEncryptedSecret))
        {
            secretBase32 = _protector.Unprotect(cachedEncryptedSecret);
        }
        else if (mfaSetup != null && !string.IsNullOrEmpty(mfaSetup.EncryptedSecretKey))
        {
            // Use stored secret
            secretBase32 = _protector.Unprotect(mfaSetup.EncryptedSecretKey);
        }

        if (string.IsNullOrEmpty(secretBase32))
        {
            return new MfaValidationResult
            {
                IsValid = false,
                ErrorMessage = "MFA not configured for this user."
            };
        }

        // Validate TOTP code
        var secretBytes = Base32Encoding.ToBytes(secretBase32);
        var totp = new Totp(secretBytes, step: TotpStepSeconds, totpSize: TotpDigits);

        var isValid = totp.VerifyTotp(code, out _, VerificationWindow.RfcSpecifiedNetworkDelay);

        if (isValid)
        {
            _logger.LogInformation("TOTP verification successful for user {UserId}", userId);
            return new MfaValidationResult { IsValid = true };
        }

        // W2-12: lockout accounting lives in the Redis-backed
        // MfaLockoutCacheEntry path (RegisterFailedMfaAttemptAsync) — the
        // MfaController calls it on every failed validate. The DB row-state
        // columns are gone.
        _logger.LogWarning("TOTP verification failed for user {UserId}", userId);
        return new MfaValidationResult
        {
            IsValid = false,
            ErrorMessage = "Invalid verification code."
        };
    }

    /// <inheritdoc />
    public async Task<bool> EnableMfaAsync(string userId, string code)
    {
        ArgumentNullException.ThrowIfNull(userId);

        // First validate the code
        var validationResult = await ValidateTotpCodeAsync(userId, code);
        if (!validationResult.IsValid)
        {
            return false;
        }

        var cacheKey = $"{CacheKeyPrefix}{userId}";
        if (!_cache.TryGetValue(cacheKey, out string? encryptedSecret) || string.IsNullOrEmpty(encryptedSecret))
        {
            _logger.LogWarning("MFA enable failed - no setup found in cache for user {UserId}", userId);
            return false;
        }

        // Generate recovery codes
        var recoveryCodes = GenerateRecoveryCodes();
        var hashedCodes = recoveryCodes.Select(HashRecoveryCode).ToArray();
        var recoveryCodesJson = JsonSerializer.Serialize(hashedCodes);

        // Create or update MFA setup
        var mfaSetup = await GetMfaSetupAsync(userId);
        if (mfaSetup == null)
        {
            mfaSetup = new MfaSetup
            {
                UserId = userId,
                CreatedAt = DateTime.UtcNow
            };
            _identityContext.Set<MfaSetup>().Add(mfaSetup);
        }

        mfaSetup.EncryptedSecretKey = encryptedSecret;
        mfaSetup.RecoveryCodesJson = recoveryCodesJson;
        mfaSetup.RemainingRecoveryCodes = RecoveryCodeCount;
        mfaSetup.IsEnabled = true;
        mfaSetup.EnabledAt = DateTime.UtcNow;
        mfaSetup.UpdatedAt = DateTime.UtcNow;
        // W2-12: row-state lockout fields removed.
        mfaSetup.AuthenticatorType = "TOTP";

        await _identityContext.SaveChangesAsync();

        _cache.Remove(cacheKey);

        _logger.LogInformation("MFA enabled for user {UserId}", userId);

        return true;
    }

    /// <inheritdoc />
    public async Task<bool> DisableMfaAsync(string userId, string code)
    {
        ArgumentNullException.ThrowIfNull(userId);

        // Check if code is a TOTP code or recovery code
        bool isValid;
        if (code.Contains('-'))
        {
            // Recovery code format
            var result = await ValidateRecoveryCodeAsync(userId, code);
            isValid = result.IsValid;
        }
        else
        {
            // TOTP code
            var result = await ValidateTotpCodeAsync(userId, code);
            isValid = result.IsValid;
        }

        if (!isValid)
        {
            _logger.LogWarning("MFA disable failed - invalid code for user {UserId}", userId);
            return false;
        }

        var mfaSetup = await GetMfaSetupAsync(userId);
        if (mfaSetup == null)
        {
            return true; // Already disabled
        }

        // Clear MFA configuration
        _identityContext.Set<MfaSetup>().Remove(mfaSetup);
        await _identityContext.SaveChangesAsync();

        _cache.Remove($"{CacheKeyPrefix}{userId}");

        _logger.LogInformation("MFA disabled for user {UserId}", userId);

        return true;
    }

    /// <inheritdoc />
    public async Task<bool> ForceDisableAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userId);

        var mfaSetup = await GetMfaSetupAsync(userId);
        if (mfaSetup != null)
        {
            _identityContext.Set<MfaSetup>().Remove(mfaSetup);
            await _identityContext.SaveChangesAsync(cancellationToken);
        }

        _cache.Remove($"{CacheKeyPrefix}{userId}");

        // W2-5: clear the Redis-backed lockout counter so the admin reset
        // also forgets any in-flight lockout the user had accumulated.
        try
        {
            await ClearMfaLockoutAsync(userId, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ForceDisable: lockout clear failed for user {UserId}", userId);
        }

        _logger.LogInformation("MFA admin-force-disabled for user {UserId}", userId);
        return true;
    }

    /// <inheritdoc />
    public async Task<string[]> GenerateRecoveryCodesAsync(string userId)
    {
        ArgumentNullException.ThrowIfNull(userId);

        var mfaSetup = await GetMfaSetupAsync(userId);
        if (mfaSetup == null || !mfaSetup.IsEnabled)
        {
            throw new InvalidOperationException("MFA is not enabled for this user.");
        }

        // Generate new recovery codes
        var recoveryCodes = GenerateRecoveryCodes();
        var hashedCodes = recoveryCodes.Select(HashRecoveryCode).ToArray();
        var recoveryCodesJson = JsonSerializer.Serialize(hashedCodes);

        mfaSetup.RecoveryCodesJson = recoveryCodesJson;
        mfaSetup.RemainingRecoveryCodes = RecoveryCodeCount;
        mfaSetup.UpdatedAt = DateTime.UtcNow;

        await _identityContext.SaveChangesAsync();

        _logger.LogInformation("New recovery codes generated for user {UserId}", userId);

        return recoveryCodes;
    }

    /// <inheritdoc />
    public async Task<MfaValidationResult> ValidateRecoveryCodeAsync(string userId, string code)
    {
        ArgumentNullException.ThrowIfNull(userId);

        var mfaSetup = await GetMfaSetupAsync(userId);
        if (mfaSetup == null || !mfaSetup.IsEnabled || string.IsNullOrEmpty(mfaSetup.RecoveryCodesJson))
        {
            return new MfaValidationResult
            {
                IsValid = false,
                ErrorMessage = "MFA not enabled or no recovery codes available."
            };
        }

        // W2-12: row-state lockout removed (see [[feedback_no_parallel_v2]]).
        // Redis lockout enforcement runs in MfaController before calling.

        // Normalize the code (remove dashes and lowercase)
        var normalizedCode = code.Replace("-", "").ToUpperInvariant();
        var inputCodeHash = HashRecoveryCode(normalizedCode);

        var hashedCodes = JsonSerializer.Deserialize<string[]>(mfaSetup.RecoveryCodesJson);
        if (hashedCodes == null || hashedCodes.Length == 0)
        {
            return new MfaValidationResult
            {
                IsValid = false,
                ErrorMessage = "No recovery codes available."
            };
        }

        var codeIndex = Array.IndexOf(hashedCodes, inputCodeHash);
        if (codeIndex == -1)
        {
            // W2-12: lockout accounting moved to Redis. MfaController registers
            // the failure via RegisterFailedMfaAttemptAsync after this returns.
            _logger.LogWarning("Invalid recovery code attempted for user {UserId}", userId);
            return new MfaValidationResult
            {
                IsValid = false,
                ErrorMessage = "Invalid recovery code."
            };
        }

        var updatedCodes = hashedCodes.Where((_, index) => index != codeIndex).ToArray();
        mfaSetup.RecoveryCodesJson = JsonSerializer.Serialize(updatedCodes);
        mfaSetup.RemainingRecoveryCodes = updatedCodes.Length;
        mfaSetup.LastUsedAt = DateTime.UtcNow;
        mfaSetup.UpdatedAt = DateTime.UtcNow;

        await _identityContext.SaveChangesAsync();

        _logger.LogInformation("Recovery code consumed for user {UserId}. {Remaining} codes remaining.",
            userId, updatedCodes.Length);

        return new MfaValidationResult
        {
            IsValid = true,
            RemainingAttempts = updatedCodes.Length
        };
    }

    /// <inheritdoc />
    public async Task<bool> IsMfaEnabledAsync(string userId)
    {
        ArgumentNullException.ThrowIfNull(userId);

        var mfaSetup = await GetMfaSetupAsync(userId);
        return mfaSetup?.IsEnabled ?? false;
    }

    /// <inheritdoc />
    public async Task<MfaStatusResponse> GetMfaStatusAsync(string userId)
    {
        ArgumentNullException.ThrowIfNull(userId);

        var mfaSetup = await GetMfaSetupAsync(userId);

        return new MfaStatusResponse
        {
            IsEnabled = mfaSetup?.IsEnabled ?? false,
            EnabledAt = mfaSetup?.EnabledAt,
            LastUsedAt = mfaSetup?.LastUsedAt,
            RemainingRecoveryCodes = mfaSetup?.RemainingRecoveryCodes ?? 0,
            AuthenticatorType = mfaSetup?.AuthenticatorType
        };
    }

    /// <inheritdoc />
    public async Task RecordSuccessfulVerificationAsync(string userId)
    {
        ArgumentNullException.ThrowIfNull(userId);

        var mfaSetup = await GetMfaSetupAsync(userId);
        if (mfaSetup != null)
        {
            mfaSetup.LastUsedAt = DateTime.UtcNow;
            // W2-12: row-state lockout fields removed.
            await _identityContext.SaveChangesAsync();
        }
    }

    private async Task<MfaSetup?> GetMfaSetupAsync(string userId)
    {
        return await _identityContext.Set<MfaSetup>()
            .FirstOrDefaultAsync(m => m.UserId == userId);
    }

    private static string GenerateOtpAuthUri(string secret, string accountName, string issuer)
    {
        var encodedIssuer = Uri.EscapeDataString(issuer);
        var encodedAccountName = Uri.EscapeDataString(accountName);
        var encodedSecret = Uri.EscapeDataString(secret);

        return $"otpauth://totp/{encodedIssuer}:{encodedAccountName}?secret={encodedSecret}&issuer={encodedIssuer}&algorithm=SHA1&digits={TotpDigits}&period={TotpStepSeconds}";
    }

    private static string FormatSecretForManualEntry(string secret)
    {
        var result = new StringBuilder();
        for (int i = 0; i < secret.Length; i += 4)
        {
            if (result.Length > 0)
                result.Append(' ');

            result.Append(secret.Substring(i, Math.Min(4, secret.Length - i)));
        }
        return result.ToString();
    }

    private static string[] GenerateRecoveryCodes()
    {
        var codes = new string[RecoveryCodeCount];
        using var rng = RandomNumberGenerator.Create();

        for (int i = 0; i < RecoveryCodeCount; i++)
        {
            var bytes = new byte[8]; // Use 8 bytes for two unbiased 5-digit numbers
            rng.GetBytes(bytes);

            // Use UInt32 (max 4,294,967,295) mod 100000 for uniform distribution
            // UInt16 max was only 65535, causing codes 65536-99999 to never appear
            var part1 = BitConverter.ToUInt32(bytes, 0) % 100000;
            var part2 = BitConverter.ToUInt32(bytes, 4) % 100000;

            codes[i] = $"{part1:D5}-{part2:D5}";
        }

        return codes;
    }

    /// <inheritdoc />
    public async Task<MfaLockoutState> GetMfaLockoutStateAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userId);

        var entry = await _distributedCache.GetAsync<MfaLockoutCacheEntry>(BuildLockoutKey(userId), cancellationToken);
        return BuildState(entry);
    }

    /// <inheritdoc />
    public async Task<MfaLockoutState> RegisterFailedMfaAttemptAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userId);

        var key = BuildLockoutKey(userId);
        var now = DateTime.UtcNow;

        var entry = await _distributedCache.GetAsync<MfaLockoutCacheEntry>(key, cancellationToken)
                    ?? new MfaLockoutCacheEntry { WindowStartUtc = now, FailedAttempts = 0 };

        // Already locked out — return state unchanged (don't extend lockout window).
        if (entry.LockoutEndUtc.HasValue && entry.LockoutEndUtc.Value > now)
        {
            return BuildState(entry);
        }

        // Reset rolling window if expired.
        if (now - entry.WindowStartUtc > MfaLockoutWindow)
        {
            entry = new MfaLockoutCacheEntry { WindowStartUtc = now, FailedAttempts = 0 };
        }

        entry.FailedAttempts++;

        TimeSpan ttl;
        if (entry.FailedAttempts >= MfaLockoutThreshold)
        {
            entry.LockoutEndUtc = now.Add(MfaLockoutDuration);
            ttl = MfaLockoutDuration;
            _logger.LogWarning(
                "MFA cache lockout engaged for user {UserId} after {Attempts} failed attempts; locked until {LockoutEnd:o}",
                userId, entry.FailedAttempts, entry.LockoutEndUtc);
        }
        else
        {
            // Keep the entry alive for the remainder of the rolling window.
            var elapsed = now - entry.WindowStartUtc;
            ttl = MfaLockoutWindow - elapsed;
            if (ttl <= TimeSpan.Zero)
            {
                ttl = MfaLockoutWindow;
            }
        }

        await _distributedCache.SetAsync(key, entry, ttl, cancellationToken);
        return BuildState(entry);
    }

    /// <inheritdoc />
    public async Task ClearMfaLockoutAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userId);
        await _distributedCache.RemoveAsync(BuildLockoutKey(userId), cancellationToken);
    }

    private static string BuildLockoutKey(string userId) => $"{MfaLockoutKeyPrefix}{userId}";

    private static MfaLockoutState BuildState(MfaLockoutCacheEntry? entry)
    {
        if (entry == null)
        {
            return new MfaLockoutState
            {
                IsLockedOut = false,
                FailedAttempts = 0,
                RemainingAttempts = MfaLockoutThreshold,
            };
        }

        var now = DateTime.UtcNow;
        var locked = entry.LockoutEndUtc.HasValue && entry.LockoutEndUtc.Value > now;
        var remaining = Math.Max(0, MfaLockoutThreshold - entry.FailedAttempts);

        return new MfaLockoutState
        {
            IsLockedOut = locked,
            LockoutEndTime = entry.LockoutEndUtc,
            FailedAttempts = entry.FailedAttempts,
            RemainingAttempts = remaining,
            RetryAfter = locked ? entry.LockoutEndUtc!.Value - now : null,
        };
    }

    private sealed class MfaLockoutCacheEntry
    {
        public DateTime WindowStartUtc { get; set; }
        public int FailedAttempts { get; set; }
        public DateTime? LockoutEndUtc { get; set; }
    }

    private static string HashRecoveryCode(string code)
    {
        var normalizedCode = code.Replace("-", "").ToUpperInvariant();
        return CryptoUtility.ComputeSha256Base64(normalizedCode);
    }

}
