using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using OtpNet;
using SailNexus.Data;
using SailNexus.Models.Auth;
using SailNexus.Models.Security;
using SailNexus.Services.Users;
using System.Text;
using System.Text.Json;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

/// <summary>
/// A test data protector that simply prefixes/removes a marker for predictable testing.
/// This avoids the complexity of mocking the string-based extension methods.
/// </summary>
internal class TestDataProtector : IDataProtector
{
    private const string ProtectionMarker = "PROTECTED:";

    public IDataProtector CreateProtector(string purpose) => this;

    public byte[] Protect(byte[] plaintext)
    {
        var markerBytes = Encoding.UTF8.GetBytes(ProtectionMarker);
        var result = new byte[markerBytes.Length + plaintext.Length];
        Buffer.BlockCopy(markerBytes, 0, result, 0, markerBytes.Length);
        Buffer.BlockCopy(plaintext, 0, result, markerBytes.Length, plaintext.Length);
        return result;
    }

    public byte[] Unprotect(byte[] protectedData)
    {
        var markerBytes = Encoding.UTF8.GetBytes(ProtectionMarker);
        if (protectedData.Length < markerBytes.Length)
            throw new InvalidOperationException("Invalid protected data");

        var result = new byte[protectedData.Length - markerBytes.Length];
        Buffer.BlockCopy(protectedData, markerBytes.Length, result, 0, result.Length);
        return result;
    }
}

internal class TestDataProtectionProvider : IDataProtectionProvider
{
    public IDataProtector CreateProtector(string purpose) => new TestDataProtector();
}

public class MfaServiceTests : TestBase
{
    private readonly Mock<UserManager<ApplicationUser>> _mockUserManager;
    private readonly IDataProtectionProvider _dataProtectionProvider;
    private readonly IMemoryCache _memoryCache;
    private readonly Mock<IConfiguration> _mockConfiguration;
    private readonly Mock<ILogger<MfaService>> _mockLogger;
    private readonly MfaService _sut;

    public MfaServiceTests()
    {
        _mockUserManager = MockHelpers.CreateMockUserManager();
        _dataProtectionProvider = new TestDataProtectionProvider();
        _memoryCache = new MemoryCache(new MemoryCacheOptions());
        _mockConfiguration = new Mock<IConfiguration>();
        _mockLogger = CreateMockLogger<MfaService>();

        // Setup configuration
        _mockConfiguration.Setup(c => c["Authentication:Totp:Issuer"]).Returns("SailNexusTest");

        _sut = new MfaService(
            IdentityContext,
            _mockUserManager.Object,
            _dataProtectionProvider,
            _memoryCache,
            Mock.Of<SailNexus.Infrastructure.ICacheService>(),
            _mockConfiguration.Object,
            _mockLogger.Object);
    }

    /// <summary>
    /// Helper to protect a secret using our test protector (for database seeding).
    /// </summary>
    private string ProtectSecret(string secret)
    {
        var protector = _dataProtectionProvider.CreateProtector("SailNexus.MFA.SecretKey.v1");
        return protector.Protect(secret);
    }

    #region GenerateSetupCodeAsync Tests

    [Fact]
    public async Task GenerateSetupCodeAsync_ValidUser_ReturnsQrCodeAndManualKey()
    {
        var userId = "test-user-123";
        var user = new ApplicationUser { Id = userId, Email = "test@example.com", UserName = "testuser" };
        _mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);

        var result = await _sut.GenerateSetupCodeAsync(userId);

        Assert.NotNull(result);
        Assert.NotEmpty(result.QrCodeUri);
        Assert.NotEmpty(result.ManualEntryKey);
        Assert.Contains("otpauth://totp/", result.QrCodeUri);
        Assert.Equal("test@example.com", result.AccountName);
        Assert.Equal("SailNexusTest", result.Issuer);
    }

    [Fact]
    public async Task GenerateSetupCodeAsync_UserNotFound_ThrowsArgumentException()
    {
        var userId = "non-existent-user";
        _mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync((ApplicationUser?)null);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _sut.GenerateSetupCodeAsync(userId));
        Assert.Equal("userId", ex.ParamName);
        Assert.Contains("User not found", ex.Message);
    }

    [Fact]
    public async Task GenerateSetupCodeAsync_StoresEncryptedSecretInCache()
    {
        var userId = "cache-test-user";
        var user = new ApplicationUser { Id = userId, Email = "cache@example.com" };
        _mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);

        await _sut.GenerateSetupCodeAsync(userId);

        var cacheKey = $"mfa_setup:{userId}";
        Assert.True(_memoryCache.TryGetValue(cacheKey, out string? cachedSecret), $"GenerateSetupCodeAsync should populate cache key '{cacheKey}' with the user's MFA secret");
        Assert.NotEmpty(cachedSecret!);
    }

    [Fact]
    public async Task GenerateSetupCodeAsync_UsesConfiguredIssuerName()
    {
        var userId = "issuer-test-user";
        var user = new ApplicationUser { Id = userId, Email = "issuer@example.com" };
        _mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);
        _mockConfiguration.Setup(c => c["Authentication:Totp:Issuer"]).Returns("CustomIssuer");

        var result = await _sut.GenerateSetupCodeAsync(userId);

        Assert.Equal("CustomIssuer", result.Issuer);
        Assert.Contains("CustomIssuer", result.QrCodeUri);
    }

    [Fact]
    public async Task GenerateSetupCodeAsync_WithNullIssuer_UsesSailNexusDefault()
    {
        var userId = "default-issuer-user";
        var user = new ApplicationUser { Id = userId, Email = "default@example.com" };
        _mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);
        _mockConfiguration.Setup(c => c["Authentication:Totp:Issuer"]).Returns((string?)null);

        var result = await _sut.GenerateSetupCodeAsync(userId);

        Assert.Equal("SailNexus", result.Issuer);
    }

    [Fact]
    public async Task GenerateSetupCodeAsync_UsesUserNameWhenEmailIsNull()
    {
        var userId = "username-test-user";
        var user = new ApplicationUser { Id = userId, Email = null, UserName = "testusername" };
        _mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);

        var result = await _sut.GenerateSetupCodeAsync(userId);

        Assert.Equal("testusername", result.AccountName);
    }

    [Fact]
    public async Task GenerateSetupCodeAsync_FormatsManualKeyInGroupsOfFour()
    {
        var userId = "format-test-user";
        var user = new ApplicationUser { Id = userId, Email = "format@example.com" };
        _mockUserManager.Setup(m => m.FindByIdAsync(userId)).ReturnsAsync(user);

        var result = await _sut.GenerateSetupCodeAsync(userId);

        var parts = result.ManualEntryKey.Split(' ');
        foreach (var part in parts.Take(parts.Length - 1))
        {
            Assert.Equal(4, part.Length);
        }
    }

    #endregion

    #region ValidateTotpCodeAsync Tests

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("12345a")]
    [InlineData("abcdef")]
    public async Task ValidateTotpCodeAsync_InvalidFormat_ReturnsFailure(string? code)
    {
        var userId = "format-validation-user";

        var result = await _sut.ValidateTotpCodeAsync(userId, code!);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task ValidateTotpCodeAsync_MfaNotConfigured_ReturnsFailure()
    {
        var userId = "no-mfa-user";

        var result = await _sut.ValidateTotpCodeAsync(userId, "123456");

        Assert.False(result.IsValid);
        Assert.Contains("not configured", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateTotpCodeAsync_ValidCodeFromCache_ReturnsSuccess()
    {
        var userId = "cache-valid-user";
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        // Store ENCRYPTED secret in cache (as the service does)
        var cacheKey = $"mfa_setup:{userId}";
        _memoryCache.Set(cacheKey, ProtectSecret(secretBase32));

        // Generate valid code
        var totp = new Totp(secretBytes);
        var validCode = totp.ComputeTotp();

        var result = await _sut.ValidateTotpCodeAsync(userId, validCode);

        Assert.True(result.IsValid, $"A freshly-computed TOTP from the cached secret must validate. ErrorMessage='{result.ErrorMessage}'");
    }

    [Fact]
    public async Task ValidateTotpCodeAsync_ValidCodeFromDatabase_ReturnsSuccess()
    {
        var userId = "db-valid-user";
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = ProtectSecret(secretBase32), // Must be encrypted
            IsEnabled = true,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        // Generate valid code
        var totp = new Totp(secretBytes);
        var validCode = totp.ComputeTotp();

        var result = await _sut.ValidateTotpCodeAsync(userId, validCode);

        Assert.True(result.IsValid, "TOTP validation should succeed when the secret is loaded from the database and the freshly-computed code matches");
    }

    [Fact]
    public async Task ValidateTotpCodeAsync_InvalidCode_ReturnsFailure()
    {
        var userId = "invalid-code-user";
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        var cacheKey = $"mfa_setup:{userId}";
        _memoryCache.Set(cacheKey, ProtectSecret(secretBase32));

        var result = await _sut.ValidateTotpCodeAsync(userId, "000000");

        Assert.False(result.IsValid);
        Assert.Contains("Invalid", result.ErrorMessage);
    }

    #endregion

    #region EnableMfaAsync Tests

    [Fact]
    public async Task EnableMfaAsync_ValidCode_EnablesMfaAndGeneratesRecoveryCodes()
    {
        var userId = "enable-mfa-user";
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        // Store ENCRYPTED secret in cache (as the service does)
        var cacheKey = $"mfa_setup:{userId}";
        _memoryCache.Set(cacheKey, ProtectSecret(secretBase32));

        // Generate valid code
        var totp = new Totp(secretBytes);
        var validCode = totp.ComputeTotp();

        var result = await _sut.EnableMfaAsync(userId, validCode);

        Assert.True(result, "EnableMfaAsync should return true when the supplied TOTP code matches the cached secret");
        var mfaSetup = await IdentityContext.Set<MfaSetup>().FirstOrDefaultAsync(m => m.UserId == userId);
        Assert.NotNull(mfaSetup);
        Assert.True(mfaSetup.IsEnabled, "Persisted MfaSetup row should be flagged IsEnabled=true after a successful enable");
        Assert.NotNull(mfaSetup.EnabledAt);
        Assert.NotNull(mfaSetup.RecoveryCodesJson);
        Assert.Equal("TOTP", mfaSetup.AuthenticatorType);
    }

    [Fact]
    public async Task EnableMfaAsync_InvalidCode_ReturnsFalse()
    {
        var userId = "enable-invalid-user";
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        var cacheKey = $"mfa_setup:{userId}";
        _memoryCache.Set(cacheKey, ProtectSecret(secretBase32));

        var result = await _sut.EnableMfaAsync(userId, "000000");

        Assert.False(result);
    }

    [Fact]
    public async Task EnableMfaAsync_NoSetupInCache_ReturnsFalse()
    {
        var userId = "no-cache-user";

        var result = await _sut.EnableMfaAsync(userId, "123456");

        Assert.False(result);
    }

    [Fact]
    public async Task EnableMfaAsync_Generates10RecoveryCodes()
    {
        var userId = "recovery-count-user";
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        var cacheKey = $"mfa_setup:{userId}";
        _memoryCache.Set(cacheKey, ProtectSecret(secretBase32));

        var totp = new Totp(secretBytes);
        var validCode = totp.ComputeTotp();

        await _sut.EnableMfaAsync(userId, validCode);

        var mfaSetup = await IdentityContext.Set<MfaSetup>().FirstAsync(m => m.UserId == userId);
        var recoveryCodes = JsonSerializer.Deserialize<string[]>(mfaSetup.RecoveryCodesJson!);
        Assert.Equal(10, recoveryCodes!.Length);
        Assert.Equal(10, mfaSetup.RemainingRecoveryCodes);
    }

    [Fact]
    public async Task EnableMfaAsync_RemovesCacheAfterSuccess()
    {
        var userId = "cache-removal-user";
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        var cacheKey = $"mfa_setup:{userId}";
        _memoryCache.Set(cacheKey, ProtectSecret(secretBase32));

        var totp = new Totp(secretBytes);
        var validCode = totp.ComputeTotp();

        await _sut.EnableMfaAsync(userId, validCode);

        Assert.False(_memoryCache.TryGetValue(cacheKey, out _));
    }

    [Fact]
    public async Task EnableMfaAsync_UpdatesExistingMfaSetup()
    {
        var userId = "update-existing-user";
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        // Create existing disabled MFA setup
        var existingSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = ProtectSecret("old-secret"),
            IsEnabled = false,
            CreatedAt = DateTime.UtcNow.AddDays(-1)
        };
        IdentityContext.Set<MfaSetup>().Add(existingSetup);
        await IdentityContext.SaveChangesAsync();

        var cacheKey = $"mfa_setup:{userId}";
        _memoryCache.Set(cacheKey, ProtectSecret(secretBase32));

        var totp = new Totp(secretBytes);
        var validCode = totp.ComputeTotp();

        await _sut.EnableMfaAsync(userId, validCode);

        var mfaSetups = await IdentityContext.Set<MfaSetup>().Where(m => m.UserId == userId).ToListAsync();
        Assert.Single(mfaSetups);
        Assert.True(mfaSetups[0].IsEnabled, $"EnableMfaAsync must persist IsEnabled=true on the MfaSetup row for user '{userId}'");
    }

    #endregion

    #region DisableMfaAsync Tests

    [Fact]
    public async Task DisableMfaAsync_ValidTotpCode_DisablesMfa()
    {
        var userId = "disable-totp-user";
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = ProtectSecret(secretBase32),
            IsEnabled = true,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        var totp = new Totp(secretBytes);
        var validCode = totp.ComputeTotp();

        var result = await _sut.DisableMfaAsync(userId, validCode);

        Assert.True(result, $"DisableMfaAsync should return true for user '{userId}' when supplied a freshly-computed valid TOTP code");
        var deletedSetup = await IdentityContext.Set<MfaSetup>().FirstOrDefaultAsync(m => m.UserId == userId);
        Assert.Null(deletedSetup);
    }

    [Fact]
    public async Task DisableMfaAsync_ValidRecoveryCode_DisablesMfa()
    {
        var userId = "disable-recovery-user";
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        // Create recovery code hash
        var recoveryCode = "12345-67890";
        var normalizedCode = recoveryCode.Replace("-", "").ToUpperInvariant();
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(normalizedCode));
        var hashedCode = Convert.ToBase64String(hash);

        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = ProtectSecret(secretBase32),
            IsEnabled = true,
            RecoveryCodesJson = JsonSerializer.Serialize(new[] { hashedCode }),
            RemainingRecoveryCodes = 1,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        var result = await _sut.DisableMfaAsync(userId, recoveryCode);

        Assert.True(result, $"DisableMfaAsync should accept the unused recovery code '{recoveryCode}' (normalized '{normalizedCode}') and report success");
        var deletedSetup = await IdentityContext.Set<MfaSetup>().FirstOrDefaultAsync(m => m.UserId == userId);
        Assert.Null(deletedSetup);
    }

    [Fact]
    public async Task DisableMfaAsync_InvalidCode_ReturnsFalse()
    {
        var userId = "disable-invalid-user";
        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var secretBase32 = Base32Encoding.ToString(secretBytes);

        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = ProtectSecret(secretBase32),
            IsEnabled = true,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        var result = await _sut.DisableMfaAsync(userId, "000000");

        Assert.False(result);
    }

    [Fact]
    public async Task DisableMfaAsync_MfaNotEnabled_ReturnsFalse()
    {
        var userId = "no-mfa-disable-user";

        // Act - trying to disable with invalid code when no MFA is set up
        var result = await _sut.DisableMfaAsync(userId, "123456");

        // Assert - ValidateTotpCodeAsync returns false when MFA not configured
        // So DisableMfaAsync returns false (code validation fails)
        Assert.False(result);
    }

    #endregion

    #region GenerateRecoveryCodesAsync Tests

    [Fact]
    public async Task GenerateRecoveryCodesAsync_MfaEnabled_ReturnsNewCodes()
    {
        var userId = "generate-recovery-user";
        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "secret",
            IsEnabled = true,
            RecoveryCodesJson = JsonSerializer.Serialize(new[] { "old-code" }),
            RemainingRecoveryCodes = 1,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        var result = await _sut.GenerateRecoveryCodesAsync(userId);

        Assert.NotNull(result);
        Assert.Equal(10, result.Length);
        foreach (var code in result)
        {
            Assert.Matches(@"^\d{5}-\d{5}$", code);
        }
    }

    [Fact]
    public async Task GenerateRecoveryCodesAsync_MfaDisabled_ThrowsInvalidOperation()
    {
        var userId = "disabled-mfa-recovery-user";

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.GenerateRecoveryCodesAsync(userId));
    }

    [Fact]
    public async Task GenerateRecoveryCodesAsync_UpdatesRemainingCount()
    {
        var userId = "update-remaining-user";
        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "secret",
            IsEnabled = true,
            RemainingRecoveryCodes = 3,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        await _sut.GenerateRecoveryCodesAsync(userId);

        var updatedSetup = await IdentityContext.Set<MfaSetup>().FirstAsync(m => m.UserId == userId);
        Assert.Equal(10, updatedSetup.RemainingRecoveryCodes);
    }

    #endregion

    #region ValidateRecoveryCodeAsync Tests

    [Fact]
    public async Task ValidateRecoveryCodeAsync_ValidCode_ConsumesAndReturnsSuccess()
    {
        var userId = "consume-recovery-user";
        var recoveryCode = "12345-67890";
        var normalizedCode = recoveryCode.Replace("-", "").ToUpperInvariant();
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(normalizedCode));
        var hashedCode = Convert.ToBase64String(hash);

        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "secret",
            IsEnabled = true,
            RecoveryCodesJson = JsonSerializer.Serialize(new[] { hashedCode, "other-hash" }),
            RemainingRecoveryCodes = 2,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        var result = await _sut.ValidateRecoveryCodeAsync(userId, recoveryCode);

        Assert.True(result.IsValid, $"ValidateRecoveryCodeAsync should accept the unused hashed recovery code for user '{userId}'. ErrorMessage='{result.ErrorMessage}'");
        var updatedSetup = await IdentityContext.Set<MfaSetup>().FirstAsync(m => m.UserId == userId);
        Assert.Equal(1, updatedSetup.RemainingRecoveryCodes);
    }

    [Fact]
    public async Task ValidateRecoveryCodeAsync_InvalidCode_ReturnsFailure()
    {
        var userId = "invalid-recovery-user";
        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "secret",
            IsEnabled = true,
            RecoveryCodesJson = JsonSerializer.Serialize(new[] { "some-hash" }),
            RemainingRecoveryCodes = 1,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        var result = await _sut.ValidateRecoveryCodeAsync(userId, "99999-99999");

        Assert.False(result.IsValid);
        Assert.Contains("Invalid", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateRecoveryCodeAsync_MfaNotEnabled_ReturnsFailure()
    {
        var userId = "mfa-not-enabled-recovery";

        var result = await _sut.ValidateRecoveryCodeAsync(userId, "12345-67890");

        Assert.False(result.IsValid);
        Assert.Contains("not enabled", result.ErrorMessage);
    }

    [Fact]
    public async Task ValidateRecoveryCodeAsync_NoRecoveryCodes_ReturnsFailure()
    {
        var userId = "no-recovery-codes-user";
        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "secret",
            IsEnabled = true,
            RecoveryCodesJson = JsonSerializer.Serialize(Array.Empty<string>()),
            RemainingRecoveryCodes = 0,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        var result = await _sut.ValidateRecoveryCodeAsync(userId, "12345-67890");

        Assert.False(result.IsValid);
        Assert.Contains("No recovery codes", result.ErrorMessage);
    }

    [Theory]
    [InlineData("12345-67890")] // Standard format with dash
    [InlineData("1234567890")]   // Without dash
    [InlineData("12345--67890")] // Double dash (dashes are stripped)
    public async Task ValidateRecoveryCodeAsync_AcceptsVariousCodeFormats(string inputCode)
    {
        var userId = $"format-variation-user-{Guid.NewGuid()}";

        // The normalized code is what gets hashed - always uppercase without dashes
        var normalizedCode = "1234567890";
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(normalizedCode));
        var hashedCode = Convert.ToBase64String(hash);

        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "secret",
            IsEnabled = true,
            RecoveryCodesJson = JsonSerializer.Serialize(new[] { hashedCode }),
            RemainingRecoveryCodes = 1,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        var result = await _sut.ValidateRecoveryCodeAsync(userId, inputCode);

        Assert.True(result.IsValid, $"Code format '{inputCode}' should be accepted");
    }

    [Theory]
    [InlineData("abcde-fghij")] // Lowercase letters
    [InlineData("ABCDE-FGHIJ")] // Uppercase letters
    [InlineData("AbCdE-FgHiJ")] // Mixed case letters
    public async Task ValidateRecoveryCodeAsync_AcceptsDifferentCases(string inputCode)
    {
        var userId = $"case-variation-user-{Guid.NewGuid()}";

        // Normalize to uppercase without dashes for hash comparison
        var normalizedCode = inputCode.Replace("-", "").ToUpperInvariant();
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(normalizedCode));
        var hashedCode = Convert.ToBase64String(hash);

        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "secret",
            IsEnabled = true,
            RecoveryCodesJson = JsonSerializer.Serialize(new[] { hashedCode }),
            RemainingRecoveryCodes = 1,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        var result = await _sut.ValidateRecoveryCodeAsync(userId, inputCode);

        Assert.True(result.IsValid, $"Code '{inputCode}' with different case should be accepted");
    }

    #endregion

    #region Lockout Expiration Tests

    #endregion

    #region IsMfaEnabledAsync Tests

    [Fact]
    public async Task IsMfaEnabledAsync_MfaEnabled_ReturnsTrue()
    {
        var userId = "enabled-status-user";
        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "secret",
            IsEnabled = true,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        var result = await _sut.IsMfaEnabledAsync(userId);

        Assert.True(result);
    }

    [Fact]
    public async Task IsMfaEnabledAsync_MfaDisabled_ReturnsFalse()
    {
        var userId = "disabled-status-user";
        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "secret",
            IsEnabled = false,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        var result = await _sut.IsMfaEnabledAsync(userId);

        Assert.False(result);
    }

    [Fact]
    public async Task IsMfaEnabledAsync_NoMfaSetup_ReturnsFalse()
    {
        var userId = "no-setup-status-user";

        var result = await _sut.IsMfaEnabledAsync(userId);

        Assert.False(result);
    }

    #endregion

    #region GetMfaStatusAsync Tests

    [Fact]
    public async Task GetMfaStatusAsync_ReturnsFullStatus()
    {
        var userId = "full-status-user";
        var enabledAt = DateTime.UtcNow.AddDays(-5);
        var lastUsedAt = DateTime.UtcNow.AddHours(-2);

        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "secret",
            IsEnabled = true,
            EnabledAt = enabledAt,
            LastUsedAt = lastUsedAt,
            RemainingRecoveryCodes = 8,
            AuthenticatorType = "TOTP",
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        var result = await _sut.GetMfaStatusAsync(userId);

        Assert.True(result.IsEnabled);
        Assert.Equal(enabledAt, result.EnabledAt);
        Assert.Equal(lastUsedAt, result.LastUsedAt);
        Assert.Equal(8, result.RemainingRecoveryCodes);
        Assert.Equal("TOTP", result.AuthenticatorType);
    }

    [Fact]
    public async Task GetMfaStatusAsync_NoMfaSetup_ReturnsDisabledStatus()
    {
        var userId = "no-setup-full-status-user";

        var result = await _sut.GetMfaStatusAsync(userId);

        Assert.False(result.IsEnabled);
        Assert.Null(result.EnabledAt);
        Assert.Null(result.LastUsedAt);
        Assert.Equal(0, result.RemainingRecoveryCodes);
        Assert.Null(result.AuthenticatorType);
    }

    #endregion

    #region RecordSuccessfulVerificationAsync Tests

    [Fact]
    public async Task RecordSuccessfulVerificationAsync_UpdatesLastUsedAt()
    {
        var userId = "record-verification-user";
        var mfaSetup = new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "secret",
            IsEnabled = true,
            LastUsedAt = DateTime.UtcNow.AddDays(-1),
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Set<MfaSetup>().Add(mfaSetup);
        await IdentityContext.SaveChangesAsync();

        await _sut.RecordSuccessfulVerificationAsync(userId);

        var updatedSetup = await IdentityContext.Set<MfaSetup>().FirstAsync(m => m.UserId == userId);
        Assert.NotNull(updatedSetup.LastUsedAt);
        Assert.InRange(updatedSetup.LastUsedAt!.Value, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddSeconds(1));
    }

    #endregion
}
