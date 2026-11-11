using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Infrastructure;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Users;

/// <summary>
/// Tests for <see cref="PasswordPolicyService"/>'s scoring rubric and generator.
///
/// NOTE (documented finding): GetPasswordStrength is assembled from additive terms whose
/// caps are 25 (length) + 25 (character variety) + 20 (unique ratio) + 20 (entropy) = 90.
/// The MaxScore = 100 clamp is therefore UNREACHABLE, and any deployment that sets
/// Security:PasswordPolicy:MinimumStrengthScore above 90 rejects every possible password
/// with only the generic "Password strength is too low" diagnostic. The 90-ceiling is
/// locked below both as a golden value and as a seeded property.
///
/// NOTE (documented finding): GenerateSecurePassword treats its <c>length</c> argument as a
/// FLOOR, not an exact length — the required character classes are appended first, so a
/// requested length below the number of enabled Require* flags is silently ignored.
/// </summary>
[Trait("Category", "Unit")]
public class PasswordPolicyServiceTests
{
    private const int PropertySeed = 20260822;

    /// <summary>The arithmetic maximum GetPasswordStrength can ever return — see class summary.</summary>
    private const int AchievableMaximumScore = 90;

    /// <summary>All four character classes, 14 distinct chars, no sequence, no triple repeat.</summary>
    private const string MaximalPassword = "Zq7!Mx2#Vk9$Ld";

    private static IConfiguration BuildConfiguration(IDictionary<string, string?>? overrides = null)
    {
        var values = new Dictionary<string, string?>();
        if (overrides != null)
        {
            foreach (var kv in overrides)
            {
                values[$"Security:PasswordPolicy:{kv.Key}"] = kv.Value;
            }
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static PasswordPolicyService CreateService(
        IDictionary<string, string?>? policyOverrides = null,
        Mock<ICacheService>? cache = null,
        Mock<IHttpClientFactory>? httpClientFactory = null)
    {
        var userManager = MockHelpers.CreateMockUserManager();
        cache ??= new Mock<ICacheService>();
        httpClientFactory ??= new Mock<IHttpClientFactory>();

        return new PasswordPolicyService(
            userManager.Object,
            NullLogger<PasswordPolicyService>.Instance,
            cache.Object,
            BuildConfiguration(policyOverrides),
            httpClientFactory.Object);
    }

    /// <summary>Policy with the breach lookup and history disabled so tests stay hermetic.</summary>
    private static Dictionary<string, string?> OfflinePolicy(params (string Key, string Value)[] extra)
    {
        var values = new Dictionary<string, string?>
        {
            ["CheckBreachedPasswords"] = "false",
            ["PasswordHistoryCount"] = "0"
        };
        foreach (var (key, value) in extra)
        {
            values[key] = value;
        }

        return values;
    }

    #region GetPasswordStrength — exact rubric

    [Fact]
    public void GetPasswordStrength_EmptyOrNull_ReturnsZero()
    {
        var service = CreateService();

        Assert.Equal(0, service.GetPasswordStrength(""));
        Assert.Equal(0, service.GetPasswordStrength(null!));
    }

    [Fact]
    public void GetPasswordStrength_SingleLowercaseChar_ScoresTwentyNine()
    {
        // 1*2 length + 5 lowercase + 20 unique-ratio (1.0) + 2 entropy (log2(26)=4.7 / 2).
        // No AllSameCharacter penalty: ^(.)\1+$ needs at least two characters.
        var service = CreateService();

        Assert.Equal(29, service.GetPasswordStrength("a"));
    }

    [Fact]
    public async Task GetPasswordStrength_AllSameCharacter_ScoresTwenty_AndReadsAsWeak()
    {
        // 24 length (12*2, under the 25 cap) + 5 lowercase + 1 unique-ratio (1/12 * 20)
        //  - 20 AllSameCharacter weak pattern - 10 repeated characters + 20 entropy (capped)
        var service = CreateService(OfflinePolicy());

        Assert.Equal(20, service.GetPasswordStrength("aaaaaaaaaaaa"));

        var result = await service.ValidatePasswordAsync("aaaaaaaaaaaa");
        Assert.Equal(20, result.StrengthScore);
        Assert.Equal("Weak", result.StrengthLevel);
    }

    [Fact]
    public void GetPasswordStrength_KnownWeakWord_TakesBothPenalties()
    {
        // 16 length + 5 lowercase + 17 unique-ratio (7/8 * 20)
        //  - 20 CommonWordsRegex - 30 CommonWeakPasswords + 18 entropy (37.6 / 2)
        var service = CreateService();

        Assert.Equal(6, service.GetPasswordStrength("password"));
    }

    [Fact]
    public void GetPasswordStrength_MaximalPassword_ScoresNinety_TheUnreachableCeiling()
    {
        // 25 length cap + 25 variety (5+5+5+10) + 20 unique-ratio + 20 entropy cap = 90.
        // NOTE: 90 is the arithmetic MAXIMUM, so MaxScore = 100 is dead code.
        var service = CreateService();

        Assert.Equal(AchievableMaximumScore, service.GetPasswordStrength(MaximalPassword));
    }

    [Fact]
    public void GetPasswordStrength_SequentialRun_CostsExactlyTenPoints()
    {
        var service = CreateService();

        // Identical except that the second password contains the "def" run.
        var withoutSequence = service.GetPasswordStrength("Zq7!Mx2#Vk9$dfe");
        var withSequence = service.GetPasswordStrength("Zq7!Mx2#Vk9$def");

        Assert.Equal(withoutSequence - 10, withSequence);
    }

    [Fact]
    public void GetPasswordStrength_NeverExceedsNinetyNorFallsBelowZero()
    {
        // Property (seeded deterministic loop — FsCheck/Hypothesis are not available here):
        // locks the unreachable-100 finding as an invariant rather than an anecdote.
        var service = CreateService();
        var random = new Random(PropertySeed);
        const string alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789!@#$%^&*()_+-= ";

        for (var i = 0; i < 300; i++)
        {
            var length = random.Next(1, 41);
            var chars = new char[length];
            for (var j = 0; j < length; j++)
            {
                chars[j] = alphabet[random.Next(alphabet.Length)];
            }

            var password = new string(chars);
            var score = service.GetPasswordStrength(password);

            Assert.InRange(score, 0, AchievableMaximumScore);
        }
    }

    #endregion

    #region GenerateSecurePassword

    [Fact]
    public void GenerateSecurePassword_HonoursRequestedLengthAndEveryRequiredClass()
    {
        var service = CreateService();

        var password = service.GenerateSecurePassword(24);

        Assert.Equal(24, password.Length);
        Assert.Contains(password, char.IsLower);
        Assert.Contains(password, char.IsUpper);
        Assert.Contains(password, char.IsDigit);
        Assert.Contains(password, c => !char.IsLetterOrDigit(c));
    }

    [Fact]
    public void GenerateSecurePassword_LengthBelowRequiredClassCount_IsIgnored()
    {
        // NOTE: the requested length is a FLOOR, not an exact length. With all four
        // Require* flags on, the shortest possible output is 4 characters.
        var service = CreateService();

        var password = service.GenerateSecurePassword(2);

        Assert.Equal(4, password.Length);
    }

    [Fact]
    public void GenerateSecurePassword_WithOnlyLowercaseRequired_RespectsShortLength()
    {
        var service = CreateService(new Dictionary<string, string?>
        {
            ["RequireLowercase"] = "true",
            ["RequireUppercase"] = "false",
            ["RequireDigit"] = "false",
            ["RequireNonAlphanumeric"] = "false"
        });

        var password = service.GenerateSecurePassword(2);

        Assert.Equal(2, password.Length);
        Assert.Contains(password, char.IsLower);
    }

    [Fact]
    public void GenerateSecurePassword_IsNotDeterministic()
    {
        // Guards against a mutation that hardcodes the output or seeds the RNG.
        var service = CreateService();

        var generated = new HashSet<string>();
        for (var i = 0; i < 1000; i++)
        {
            generated.Add(service.GenerateSecurePassword(16));
        }

        Assert.True(generated.Count >= 999,
            $"expected at least 999 distinct passwords out of 1000, got {generated.Count}");
    }

    [Fact]
    public void GenerateSecurePassword_OutputAlwaysSatisfiesTheDefaultPolicy()
    {
        // Round-trip property: what the generator produces must pass the validator.
        var service = CreateService(OfflinePolicy());

        for (var i = 0; i < 50; i++)
        {
            var password = service.GenerateSecurePassword(16);
            var result = service.ValidatePasswordAsync(password).GetAwaiter().GetResult();

            Assert.True(result.IsValid,
                $"generated password '{password}' failed its own policy: {string.Join(" | ", result.Errors)}");
        }
    }

    #endregion

    #region ValidatePasswordAsync

    [Fact]
    public async Task ValidatePasswordAsync_EmptyPassword_ShortCircuitsWithASingleError()
    {
        var service = CreateService(OfflinePolicy());

        var result = await service.ValidatePasswordAsync("");

        Assert.False(result.IsValid);
        Assert.Equal(new[] { "Password is required" }, result.Errors);
        Assert.Equal(0, result.StrengthScore);
        Assert.Equal("Very Weak", result.StrengthLevel);
    }

    [Fact]
    public async Task ValidatePasswordAsync_ShortWeakPassword_ReportsEveryBrokenRuleVerbatim()
    {
        var service = CreateService(OfflinePolicy(("MinimumLength", "12")));

        var result = await service.ValidatePasswordAsync("short");

        Assert.False(result.IsValid);
        Assert.Contains("Password must be at least 12 characters long", result.Errors);
        Assert.Contains("Password must contain at least one uppercase letter", result.Errors);
        Assert.Contains("Password must contain at least one digit", result.Errors);
        Assert.Contains("Password must contain at least one special character", result.Errors);
        Assert.Contains("Password must contain at least 8 unique characters", result.Errors);
        Assert.Contains("Password strength is too low (minimum required: 60)", result.Errors);

        // "short" has a lowercase letter, so that rule must NOT have fired.
        Assert.DoesNotContain("Password must contain at least one lowercase letter", result.Errors);
        Assert.Equal(6, result.Errors.Count);
    }

    [Fact]
    public async Task ValidatePasswordAsync_OverMaximumLength_ReportsTheCeiling()
    {
        var service = CreateService(OfflinePolicy(("MaximumLength", "16")));

        var result = await service.ValidatePasswordAsync(new string('Q', 20) + "a1!");

        Assert.Contains("Password must not exceed 16 characters", result.Errors);
    }

    [Fact]
    public async Task ValidatePasswordAsync_CommonPassword_IsRejectedByName()
    {
        var service = CreateService(OfflinePolicy());

        var result = await service.ValidatePasswordAsync("password");

        Assert.False(result.IsValid);
        Assert.Contains("This password is too common and not allowed", result.Errors);
    }

    [Fact]
    public async Task ValidatePasswordAsync_MultipleWeakPatterns_AddTheErrorOnlyOnce()
    {
        // "aaaa" matches BOTH ^(.)\1+$ and ^(..)\1+$ — the loop must break after the first.
        var service = CreateService(OfflinePolicy());

        var result = await service.ValidatePasswordAsync("aaaa");

        Assert.Equal(1, result.Errors.Count(e => e == "Password contains a common weak pattern"));
    }

    [Fact]
    public async Task ValidatePasswordAsync_StrongPassword_IsValidWithNoErrors()
    {
        var service = CreateService(OfflinePolicy());

        var result = await service.ValidatePasswordAsync(MaximalPassword);

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
        Assert.Empty(result.Errors);
        Assert.Equal(AchievableMaximumScore, result.StrengthScore);
        Assert.Equal("Very Strong", result.StrengthLevel);
    }

    [Fact]
    public async Task ValidatePasswordAsync_MinimumStrengthAboveNinety_LocksOutEveryPossiblePassword()
    {
        // The headline consequence of the 90-point ceiling: a MinimumStrengthScore of 95
        // is unsatisfiable, and the only diagnostic is the generic strength message.
        var service = CreateService(OfflinePolicy(("MinimumStrengthScore", "95")));

        var result = await service.ValidatePasswordAsync(MaximalPassword);

        Assert.False(result.IsValid);
        Assert.Equal(new[] { "Password strength is too low (minimum required: 95)" }, result.Errors);
        Assert.Equal(AchievableMaximumScore, result.StrengthScore);
    }

    [Fact]
    public async Task ValidatePasswordAsync_ContainingEmailUsername_IsRejectedWithoutThePersonalInfoError()
    {
        var service = CreateService(OfflinePolicy());
        var user = new ApplicationUser
        {
            Email = "mariner@example.com",
            UserName = "unrelatedhandle"
        };

        var result = await service.ValidatePasswordAsync("Xk9!marinerZq7m", user);

        Assert.False(result.IsValid);
        Assert.Contains("Password cannot contain your email username", result.Errors);
        // The full email is not present in the password, so the broader rule must not fire.
        Assert.DoesNotContain("Password cannot contain your personal information", result.Errors);
    }

    [Fact]
    public async Task ValidatePasswordAsync_ContainingUserName_IsRejectedAsPersonalInformation()
    {
        var service = CreateService(OfflinePolicy());
        var user = new ApplicationUser
        {
            Email = "a@b.co", // email username "a" is 1 char, below the 3-char threshold
            UserName = "zephyr"
        };

        var result = await service.ValidatePasswordAsync("Xk9!zephyrQ7m", user);

        Assert.False(result.IsValid);
        Assert.Contains("Password cannot contain your personal information", result.Errors);
        Assert.DoesNotContain("Password cannot contain your email username", result.Errors);
    }

    [Fact]
    public async Task ValidatePasswordAsync_UnrelatedUserInfo_AddsNoPersonalInformationErrors()
    {
        var service = CreateService(OfflinePolicy());
        var user = new ApplicationUser
        {
            Email = "mariner@example.com",
            UserName = "mariner"
        };

        var result = await service.ValidatePasswordAsync(MaximalPassword, user);

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
    }

    #endregion

    #region Breach checking

    [Fact]
    public async Task ValidatePasswordAsync_BreachedAccordingToCache_IsRejected()
    {
        var cache = new Mock<ICacheService>();
        cache.Setup(c => c.GetAsync<bool?>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync((bool?)true);

        var service = CreateService(
            new Dictionary<string, string?>
            {
                ["CheckBreachedPasswords"] = "true",
                ["PasswordHistoryCount"] = "0"
            },
            cache);

        var result = await service.ValidatePasswordAsync(MaximalPassword);

        Assert.False(result.IsValid);
        Assert.Contains("This password has been found in data breaches and is not secure", result.Errors);
    }

    [Fact]
    public async Task ValidatePasswordAsync_BreachLookupThrowsInsideHttp_StillValidatesOnTheOtherRules()
    {
        // MockHttpMessageHandler throws -> IsPasswordBreachedAsync swallows and returns false.
        var httpFactory = MockHelpers.CreateHttpClientFactoryWithException(new HttpRequestException("boom"));

        var service = CreateService(
            new Dictionary<string, string?>
            {
                ["CheckBreachedPasswords"] = "true",
                ["PasswordHistoryCount"] = "0"
            },
            cache: null,
            httpClientFactory: httpFactory);

        var result = await service.ValidatePasswordAsync(MaximalPassword);

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
        Assert.DoesNotContain("This password has been found in data breaches and is not secure", result.Errors);
    }

    [Fact]
    public async Task ValidatePasswordAsync_BreachLookupThrowsBeforeTheInnerTryBlock_IsCaughtAndValidationContinues()
    {
        // The cache read sits OUTSIDE IsPasswordBreachedAsync's try/catch, so a throwing
        // cache propagates up and must be absorbed by ValidatePasswordAsync's catch arm.
        var cache = new Mock<ICacheService>();
        cache.Setup(c => c.GetAsync<bool?>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
             .ThrowsAsync(new InvalidOperationException("cache down"));

        var service = CreateService(
            new Dictionary<string, string?>
            {
                ["CheckBreachedPasswords"] = "true",
                ["PasswordHistoryCount"] = "0"
            },
            cache);

        var result = await service.ValidatePasswordAsync(MaximalPassword);

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
        Assert.Empty(result.Errors);
    }

    #endregion

    #region GetPasswordRequirements

    [Fact]
    public void GetPasswordRequirements_MirrorsTheBoundConfigurationExactly()
    {
        var service = CreateService(new Dictionary<string, string?>
        {
            ["MinimumLength"] = "14",
            ["MaximumLength"] = "64",
            ["RequireUppercase"] = "false",
            ["RequireLowercase"] = "true",
            ["RequireDigit"] = "false",
            ["RequireNonAlphanumeric"] = "true",
            ["MinimumUniqueCharacters"] = "9",
            ["MinimumStrengthScore"] = "70",
            ["PasswordHistoryCount"] = "3",
            ["CheckBreachedPasswords"] = "false"
        });

        var requirements = service.GetPasswordRequirements();

        Assert.Equal(14, requirements.MinimumLength);
        Assert.Equal(64, requirements.MaximumLength);
        Assert.False(requirements.RequireUppercase);
        Assert.True(requirements.RequireLowercase);
        Assert.False(requirements.RequireDigit);
        Assert.True(requirements.RequireNonAlphanumeric);
        Assert.Equal(9, requirements.MinimumUniqueCharacters);
        Assert.Equal(70, requirements.MinimumStrengthScore);
        Assert.Equal(3, requirements.PasswordHistoryCount);
        Assert.False(requirements.CheckBreachedPasswords);
    }

    [Fact]
    public void GetPasswordRequirements_WithNoConfigurationSection_ReturnsTheDocumentedDefaults()
    {
        // Golden: these defaults are the contract the registration UI renders.
        var service = CreateService();

        var requirements = service.GetPasswordRequirements();

        Assert.Equal(12, requirements.MinimumLength);
        Assert.Equal(128, requirements.MaximumLength);
        Assert.True(requirements.RequireUppercase);
        Assert.True(requirements.RequireLowercase);
        Assert.True(requirements.RequireDigit);
        Assert.True(requirements.RequireNonAlphanumeric);
        Assert.Equal(8, requirements.MinimumUniqueCharacters);
        Assert.Equal(60, requirements.MinimumStrengthScore);
        Assert.Equal(5, requirements.PasswordHistoryCount);
        Assert.True(requirements.CheckBreachedPasswords);
    }

    #endregion

    #region PasswordValidationResult.StrengthLevel bands

    [Theory]
    [InlineData(0, "Very Weak")]
    [InlineData(19, "Very Weak")]
    [InlineData(20, "Weak")]
    [InlineData(39, "Weak")]
    [InlineData(40, "Moderate")]
    [InlineData(59, "Moderate")]
    [InlineData(60, "Strong")]
    [InlineData(79, "Strong")]
    [InlineData(80, "Very Strong")]
    [InlineData(90, "Very Strong")]
    public void StrengthLevel_BandBoundaries(int score, string expected)
    {
        var result = new PasswordValidationResult { StrengthScore = score };

        Assert.Equal(expected, result.StrengthLevel);
    }

    #endregion
}
