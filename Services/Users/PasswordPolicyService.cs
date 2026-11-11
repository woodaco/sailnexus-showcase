using Microsoft.AspNetCore.Identity;
using SailNexus.Infrastructure;
using SailNexus.Models.Auth;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SailNexus.Services.Users;

/// <summary>
/// Advanced password policy validation service
/// </summary>
public interface IPasswordPolicyService
{
    Task<PasswordValidationResult> ValidatePasswordAsync(string password, ApplicationUser? user = null);

    Task<bool> IsPasswordBreachedAsync(string password);

    int GetPasswordStrength(string password);

    /// <summary>
    /// Generate secure password suggestion
    /// </summary>
    string GenerateSecurePassword(int length = 16);

    Task<bool> IsPasswordRecentlyUsedAsync(string userId, string password);

    Task StorePasswordHistoryAsync(string userId, string passwordHash);
    PasswordPolicyRequirements GetPasswordRequirements();
}

public partial class PasswordPolicyService : IPasswordPolicyService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<PasswordPolicyService> _logger;
    private readonly ICacheService _cache;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly PasswordPolicyConfiguration _policyConfig;

    // Authentication token coordinates used to persist per-user password history
    // via UserManager.GetAuthenticationTokenAsync / SetAuthenticationTokenAsync.
    private const string PasswordHistoryLoginProvider = "PasswordHistory";
    private const string PasswordHistoryTokenName = "Hashes";

    // Strength scoring weights — kept as named constants so the rubric is
    // discoverable in one place rather than scattered as magic numbers.
    private const int LengthScoreCap = 25;
    private const int LengthScoreMultiplier = 2;
    private const int LowercaseBonus = 5;
    private const int UppercaseBonus = 5;
    private const int DigitBonus = 5;
    private const int SpecialCharBonus = 10;
    private const int UniqueRatioCap = 20;
    private const int WeakPatternPenalty = 20;
    private const int CommonPasswordPenalty = 30;
    private const int SequentialPenalty = 10;
    private const int RepeatedPenalty = 10;
    private const int EntropyCap = 20;
    private const int EntropyDivisor = 2;
    private const int MinScore = 0;
    private const int MaxScore = 100;
    private const int SequenceWindow = 3;
    private const int MinEmailUsernameLength = 3;

    // Character class entropy contributions (size of each charset).
    private const int LowercaseAlphabetSize = 26;
    private const int UppercaseAlphabetSize = 26;
    private const int DigitAlphabetSize = 10;
    private const int SpecialAlphabetSize = 32;

    private const int BreachCacheHashPrefixLength = 10;
    private const int BreachApiHashPrefixLength = 5;
    private const int BreachCacheTtlHours = 1;

    // Common weak passwords (subset - in production, use a larger list)
    private static readonly HashSet<string> CommonWeakPasswords = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "123456", "password123", "admin", "letmein", "welcome",
        "monkey", "dragon", "sunshine", "master", "qwerty", "abc123",
        "football", "baseball", "welcome1", "password1", "123456789",
        "princess", "login", "solo", "starwars", "passw0rd"
    };

    // Common password patterns to reject. Source-generated for AOT-friendly,
    // zero-allocation matching — see partial declarations at the bottom of the class.
    private static readonly Regex[] WeakPatterns =
    {
        AllSameCharacterRegex(),
        RepeatedPairsRegex(),
        CommonSequencesRegex(),
        CommonWordsRegex(),
    };

    [GeneratedRegex(@"^(.)\1+$")]
    private static partial Regex AllSameCharacterRegex();

    [GeneratedRegex(@"^(..)\1+$")]
    private static partial Regex RepeatedPairsRegex();

    [GeneratedRegex(@"^(?:123|abc|qwe|asd|zxc)", RegexOptions.IgnoreCase)]
    private static partial Regex CommonSequencesRegex();

    [GeneratedRegex(@"(?:password|admin|login|user|test)", RegexOptions.IgnoreCase)]
    private static partial Regex CommonWordsRegex();

    public PasswordPolicyService(
        UserManager<ApplicationUser> userManager,
        ILogger<PasswordPolicyService> logger,
        ICacheService cache,
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory)
    {
        _userManager = userManager;
        _logger = logger;
        _cache = cache;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _policyConfig = configuration.GetSection("Security:PasswordPolicy").Get<PasswordPolicyConfiguration>()
                       ?? new PasswordPolicyConfiguration();
    }

    public async Task<PasswordValidationResult> ValidatePasswordAsync(string password, ApplicationUser? user = null)
    {
        var result = new PasswordValidationResult();

        if (string.IsNullOrEmpty(password))
        {
            result.Errors.Add("Password is required");
            return result;
        }

        // Length validation
        if (password.Length < _policyConfig.MinimumLength)
        {
            result.Errors.Add($"Password must be at least {_policyConfig.MinimumLength} characters long");
        }

        if (password.Length > _policyConfig.MaximumLength)
        {
            result.Errors.Add($"Password must not exceed {_policyConfig.MaximumLength} characters");
        }

        // Character requirements
        if (_policyConfig.RequireUppercase && !password.Any(char.IsUpper))
        {
            result.Errors.Add("Password must contain at least one uppercase letter");
        }

        if (_policyConfig.RequireLowercase && !password.Any(char.IsLower))
        {
            result.Errors.Add("Password must contain at least one lowercase letter");
        }

        if (_policyConfig.RequireDigit && !password.Any(char.IsDigit))
        {
            result.Errors.Add("Password must contain at least one digit");
        }

        if (_policyConfig.RequireNonAlphanumeric && password.All(char.IsLetterOrDigit))
        {
            result.Errors.Add("Password must contain at least one special character");
        }

        var uniqueChars = password.Distinct().Count();
        if (uniqueChars < _policyConfig.MinimumUniqueCharacters)
        {
            result.Errors.Add($"Password must contain at least {_policyConfig.MinimumUniqueCharacters} unique characters");
        }

        if (CommonWeakPasswords.Contains(password))
        {
            result.Errors.Add("This password is too common and not allowed");
        }

        foreach (var pattern in WeakPatterns)
        {
            if (pattern.IsMatch(password))
            {
                result.Errors.Add("Password contains a common weak pattern");
                break;
            }
        }

        if (user != null)
        {
            await ValidateAgainstUserInfoAsync(password, user, result);
        }

        if (user != null && _policyConfig.PasswordHistoryCount > 0)
        {
            if (await IsPasswordRecentlyUsedAsync(user.Id, password))
            {
                result.Errors.Add($"Password cannot be one of your last {_policyConfig.PasswordHistoryCount} passwords");
            }
        }

        if (_policyConfig.CheckBreachedPasswords)
        {
            try
            {
                if (await IsPasswordBreachedAsync(password))
                {
                    result.Errors.Add("This password has been found in data breaches and is not secure");
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to check password against breach database");
                // Don't fail validation if breach check fails
            }
        }

        result.StrengthScore = GetPasswordStrength(password);

        // Require minimum strength if configured
        if (result.StrengthScore < _policyConfig.MinimumStrengthScore)
        {
            result.Errors.Add($"Password strength is too low (minimum required: {_policyConfig.MinimumStrengthScore})");
        }

        result.IsValid = result.Errors.Count == 0;

        if (result.IsValid)
        {
            _logger.LogDebug("Password validation passed for user {UserId}", user?.Id ?? "unknown");
        }
        else
        {
            _logger.LogInformation("Password validation failed for user {UserId}: {Errors}",
                user?.Id ?? "unknown", string.Join(", ", result.Errors));
        }

        return result;
    }

    public async Task<bool> IsPasswordBreachedAsync(string password)
    {
        var passwordHash = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(password)));
        var cacheKey = $"breach_check:{passwordHash[..BreachCacheHashPrefixLength]}";

        var cachedResult = await _cache.GetAsync<bool?>(cacheKey);
        if (cachedResult.HasValue)
        {
            return cachedResult.Value;
        }

        try
        {
            var hashPrefix = passwordHash[..BreachApiHashPrefixLength];
            var hashSuffix = passwordHash[BreachApiHashPrefixLength..];

            var httpClient = _httpClientFactory.CreateClient();
            httpClient.DefaultRequestHeaders.Add("User-Agent", "SailNexus-PasswordChecker");

            var response = await httpClient.GetAsync($"https://api.pwnedpasswords.com/range/{hashPrefix}");

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to check password breach status: {StatusCode}", response.StatusCode);
                return false;
            }

            var content = await response.Content.ReadAsStringAsync();
            var isBreached = content.Contains(hashSuffix, StringComparison.OrdinalIgnoreCase);

            await _cache.SetAsync(cacheKey, (bool?)isBreached, TimeSpan.FromHours(BreachCacheTtlHours));

            return isBreached;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking password breach status");
            return false;
        }
    }

    public int GetPasswordStrength(string password)
    {
        if (string.IsNullOrEmpty(password))
            return 0;

        var score = 0;

        // Length scoring (up to LengthScoreCap points)
        score += Math.Min(password.Length * LengthScoreMultiplier, LengthScoreCap);

        // Character variety (up to LowercaseBonus + UppercaseBonus + DigitBonus + SpecialCharBonus points)
        if (password.Any(char.IsLower)) score += LowercaseBonus;
        if (password.Any(char.IsUpper)) score += UppercaseBonus;
        if (password.Any(char.IsDigit)) score += DigitBonus;
        if (password.Any(c => !char.IsLetterOrDigit(c))) score += SpecialCharBonus;

        // Unique characters (up to UniqueRatioCap points)
        var uniqueRatio = (double)password.Distinct().Count() / password.Length;
        score += (int)(uniqueRatio * UniqueRatioCap);

        // Pattern penalties
        if (WeakPatterns.Any(pattern => pattern.IsMatch(password)))
            score -= WeakPatternPenalty;

        // Common password penalties
        if (CommonWeakPasswords.Contains(password))
            score -= CommonPasswordPenalty;

        // Sequential characters penalty
        if (HasSequentialCharacters(password))
            score -= SequentialPenalty;

        // Repeated characters penalty
        if (HasRepeatedCharacters(password))
            score -= RepeatedPenalty;

        // Entropy bonus (up to EntropyCap points)
        var entropy = CalculateEntropy(password);
        score += Math.Min((int)(entropy / EntropyDivisor), EntropyCap);

        return Math.Max(MinScore, Math.Min(MaxScore, score));
    }

    public string GenerateSecurePassword(int length = 16)
    {
        const string lowercase = "abcdefghijklmnopqrstuvwxyz";
        const string uppercase = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        const string digits = "0123456789";
        const string special = "!@#$%^&*()_+-=[]{}|;:,.<>?";

        var allChars = lowercase + uppercase + digits + special;
        var password = new StringBuilder();

        // Ensure at least one character from each required category
        if (_policyConfig.RequireLowercase) password.Append(lowercase[RandomNumberGenerator.GetInt32(lowercase.Length)]);
        if (_policyConfig.RequireUppercase) password.Append(uppercase[RandomNumberGenerator.GetInt32(uppercase.Length)]);
        if (_policyConfig.RequireDigit) password.Append(digits[RandomNumberGenerator.GetInt32(digits.Length)]);
        if (_policyConfig.RequireNonAlphanumeric) password.Append(special[RandomNumberGenerator.GetInt32(special.Length)]);

        // Fill remaining length
        while (password.Length < length)
        {
            password.Append(allChars[RandomNumberGenerator.GetInt32(allChars.Length)]);
        }

        // Shuffle the password
        var chars = password.ToString().ToCharArray();
        for (int i = chars.Length - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
    }

    public async Task<bool> IsPasswordRecentlyUsedAsync(string userId, string password)
    {
        if (_policyConfig.PasswordHistoryCount <= 0)
            return false;

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return false;

        var historyJson = await _userManager.GetAuthenticationTokenAsync(user, PasswordHistoryLoginProvider, PasswordHistoryTokenName);
        if (string.IsNullOrEmpty(historyJson)) return false;

        try
        {
            var passwordHistory = System.Text.Json.JsonSerializer.Deserialize<string[]>(historyJson);
            if (passwordHistory == null) return false;

            var hasher = new PasswordHasher<ApplicationUser>();
            foreach (var historicalHash in passwordHistory)
            {
                var verificationResult = hasher.VerifyHashedPassword(user, historicalHash, password);
                if (verificationResult == PasswordVerificationResult.Success ||
                    verificationResult == PasswordVerificationResult.SuccessRehashNeeded)
                {
                    return true;
                }
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking password history for user {UserId}", userId);
            return false;
        }
    }

    public async Task StorePasswordHistoryAsync(string userId, string passwordHash)
    {
        if (_policyConfig.PasswordHistoryCount <= 0)
            return;

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return;

        var historyJson = await _userManager.GetAuthenticationTokenAsync(user, PasswordHistoryLoginProvider, PasswordHistoryTokenName);
        var passwordHistory = new List<string>();

        if (!string.IsNullOrEmpty(historyJson))
        {
            try
            {
                var existingHistory = System.Text.Json.JsonSerializer.Deserialize<string[]>(historyJson);
                if (existingHistory != null)
                {
                    passwordHistory.AddRange(existingHistory);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deserializing password history for user {UserId}", userId);
            }
        }

        passwordHistory.Insert(0, passwordHash);

        // Keep only the configured number of passwords
        if (passwordHistory.Count > _policyConfig.PasswordHistoryCount)
        {
            passwordHistory = passwordHistory.Take(_policyConfig.PasswordHistoryCount).ToList();
        }

        var updatedHistoryJson = System.Text.Json.JsonSerializer.Serialize(passwordHistory.ToArray());
        await _userManager.SetAuthenticationTokenAsync(user, PasswordHistoryLoginProvider, PasswordHistoryTokenName, updatedHistoryJson);

        _logger.LogInformation("Password history updated for user {UserId}", userId);
    }

    public PasswordPolicyRequirements GetPasswordRequirements()
    {
        return new PasswordPolicyRequirements
        {
            MinimumLength = _policyConfig.MinimumLength,
            MaximumLength = _policyConfig.MaximumLength,
            RequireUppercase = _policyConfig.RequireUppercase,
            RequireLowercase = _policyConfig.RequireLowercase,
            RequireDigit = _policyConfig.RequireDigit,
            RequireNonAlphanumeric = _policyConfig.RequireNonAlphanumeric,
            MinimumUniqueCharacters = _policyConfig.MinimumUniqueCharacters,
            MinimumStrengthScore = _policyConfig.MinimumStrengthScore,
            PasswordHistoryCount = _policyConfig.PasswordHistoryCount,
            CheckBreachedPasswords = _policyConfig.CheckBreachedPasswords
        };
    }

    private Task ValidateAgainstUserInfoAsync(string password, ApplicationUser user, PasswordValidationResult result)
    {
        // Note: FirstName and LastName are now stored in User entity (SailboatNexusContext),
        // not ApplicationUser. Checking email, username, and phone is sufficient for security.
        var userInfo = new[]
        {
            user.Email,
            user.UserName,
            user.PhoneNumber
        }.Where(info => !string.IsNullOrEmpty(info))
         .Select(info => info!.ToLowerInvariant());

        foreach (var info in userInfo)
        {
            if (password.Contains(info, StringComparison.OrdinalIgnoreCase))
            {
                result.Errors.Add("Password cannot contain your personal information");
                break;
            }
        }

        var emailParts = user.Email?.Split('@');
        if (emailParts?.Length == 2)
        {
            var username = emailParts[0].ToLowerInvariant();
            if (username.Length > MinEmailUsernameLength && password.Contains(username, StringComparison.OrdinalIgnoreCase))
            {
                result.Errors.Add("Password cannot contain your email username");
            }
        }

        return Task.CompletedTask;
    }

    private static bool HasSequentialCharacters(string password)
    {
        const string sequences = "abcdefghijklmnopqrstuvwxyz0123456789";

        for (int i = 0; i <= password.Length - SequenceWindow; i++)
        {
            var substring = password.Substring(i, SequenceWindow).ToLowerInvariant();
            if (sequences.Contains(substring) || sequences.Contains(new string(substring.Reverse().ToArray())))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasRepeatedCharacters(string password)
    {
        for (int i = 0; i <= password.Length - SequenceWindow; i++)
        {
            if (password[i] == password[i + 1] && password[i + 1] == password[i + 2])
            {
                return true;
            }
        }

        return false;
    }

    private static double CalculateEntropy(string password)
    {
        var charSet = 0;
        if (password.Any(char.IsLower)) charSet += LowercaseAlphabetSize;
        if (password.Any(char.IsUpper)) charSet += UppercaseAlphabetSize;
        if (password.Any(char.IsDigit)) charSet += DigitAlphabetSize;
        if (password.Any(c => !char.IsLetterOrDigit(c))) charSet += SpecialAlphabetSize;

        return password.Length * Math.Log2(charSet);
    }
}

// Configuration and result models
public class PasswordPolicyConfiguration
{
    public int MinimumLength { get; set; } = 12;
    public int MaximumLength { get; set; } = 128;
    public bool RequireUppercase { get; set; } = true;
    public bool RequireLowercase { get; set; } = true;
    public bool RequireDigit { get; set; } = true;
    public bool RequireNonAlphanumeric { get; set; } = true;
    public int MinimumUniqueCharacters { get; set; } = 8;
    public int MinimumStrengthScore { get; set; } = 60;
    public int PasswordHistoryCount { get; set; } = 5;
    public bool CheckBreachedPasswords { get; set; } = true;
}

public class PasswordValidationResult
{
    public bool IsValid { get; set; }
    public List<string> Errors { get; set; } = new();
    public int StrengthScore { get; set; }
    public string StrengthLevel => StrengthScore switch
    {
        >= 80 => "Very Strong",
        >= 60 => "Strong",
        >= 40 => "Moderate",
        >= 20 => "Weak",
        _ => "Very Weak"
    };
}

public class PasswordPolicyRequirements
{
    public int MinimumLength { get; set; }
    public int MaximumLength { get; set; }
    public bool RequireUppercase { get; set; }
    public bool RequireLowercase { get; set; }
    public bool RequireDigit { get; set; }
    public bool RequireNonAlphanumeric { get; set; }
    public int MinimumUniqueCharacters { get; set; }
    public int MinimumStrengthScore { get; set; }
    public int PasswordHistoryCount { get; set; }
    public bool CheckBreachedPasswords { get; set; }
}
