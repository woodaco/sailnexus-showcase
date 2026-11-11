using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Users;

/// <summary>
/// Default OAuth configuration service. Persists a single-row
/// OAuthConfiguration record, encrypting Google client secret and
/// Apple private key (.p8 PEM) via IDataProtector.
/// </summary>
public class OAuthConfigurationService : IOAuthConfigurationService
{
    private const string DataProtectionPurpose = "SailNexus.OAuth.Secret.v1";

    private readonly SailboatNexusContext _dbContext;
    private readonly IDataProtector _protector;
    private readonly ILogger<OAuthConfigurationService> _logger;

    public OAuthConfigurationService(
        SailboatNexusContext dbContext,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<OAuthConfigurationService> logger)
    {
        _dbContext = dbContext;
        _protector = dataProtectionProvider.CreateProtector(DataProtectionPurpose);
        _logger = logger;
    }

    public async Task<OAuthConfiguration> GetRawAsync(CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.OAuthConfigurations
            .OrderBy(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (row != null)
        {
            return row;
        }

        row = new OAuthConfiguration
        {
            GoogleEnabled = false,
            AppleEnabled = false,
            CallbackBaseUrl = string.Empty,
            FrontendCallbackPath = "/auth/oauth/callback",
            CreatedAt = DateTime.UtcNow
        };
        _dbContext.OAuthConfigurations.Add(row);
        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Created default (disabled) OAuthConfiguration row");
        return row;
    }

    public async Task<ResolvedOAuthConfiguration> GetResolvedAsync(CancellationToken cancellationToken = default)
    {
        var row = await GetRawAsync(cancellationToken);

        string? googleSecret = null;
        if (!string.IsNullOrEmpty(row.GoogleClientSecretEncrypted))
        {
            googleSecret = TryUnprotect(row.GoogleClientSecretEncrypted, "GoogleClientSecret");
        }

        string? applePem = null;
        if (!string.IsNullOrEmpty(row.ApplePrivateKeyEncrypted))
        {
            applePem = TryUnprotect(row.ApplePrivateKeyEncrypted, "ApplePrivateKey");
        }

        return new ResolvedOAuthConfiguration
        {
            GoogleEnabled = row.GoogleEnabled,
            GoogleClientId = row.GoogleClientId,
            GoogleClientSecret = googleSecret,
            AppleEnabled = row.AppleEnabled,
            AppleClientId = row.AppleClientId,
            AppleTeamId = row.AppleTeamId,
            AppleKeyId = row.AppleKeyId,
            ApplePrivateKeyPem = applePem,
            CallbackBaseUrl = row.CallbackBaseUrl ?? string.Empty,
            FrontendCallbackPath = string.IsNullOrWhiteSpace(row.FrontendCallbackPath)
                ? "/auth/oauth/callback"
                : row.FrontendCallbackPath
        };
    }

    public async Task<OAuthConfiguration> UpdateAsync(
        OAuthConfigurationUpdateInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        var row = await GetRawAsync(cancellationToken);

        if (input.GoogleEnabled.HasValue) row.GoogleEnabled = input.GoogleEnabled.Value;
        if (input.GoogleClientId != null) row.GoogleClientId = input.GoogleClientId.Trim();
        if (input.GoogleClientSecretPlaintext != null)
        {
            row.GoogleClientSecretEncrypted = input.GoogleClientSecretPlaintext.Length == 0
                ? null
                : _protector.Protect(input.GoogleClientSecretPlaintext);
        }

        if (input.AppleEnabled.HasValue) row.AppleEnabled = input.AppleEnabled.Value;
        if (input.AppleClientId != null) row.AppleClientId = input.AppleClientId.Trim();
        if (input.AppleTeamId != null) row.AppleTeamId = input.AppleTeamId.Trim();
        if (input.AppleKeyId != null) row.AppleKeyId = input.AppleKeyId.Trim();
        if (input.ApplePrivateKeyPemPlaintext != null)
        {
            row.ApplePrivateKeyEncrypted = input.ApplePrivateKeyPemPlaintext.Length == 0
                ? null
                : _protector.Protect(input.ApplePrivateKeyPemPlaintext);
        }

        if (input.CallbackBaseUrl != null) row.CallbackBaseUrl = input.CallbackBaseUrl.Trim();
        if (input.FrontendCallbackPath != null) row.FrontendCallbackPath = input.FrontendCallbackPath.Trim();

        row.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "OAuthConfiguration updated (GoogleEnabled={GoogleEnabled} AppleEnabled={AppleEnabled})",
            row.GoogleEnabled, row.AppleEnabled);
        return row;
    }

    private string? TryUnprotect(string ciphertext, string fieldName)
    {
        try
        {
            return _protector.Unprotect(ciphertext);
        }
        catch (System.Security.Cryptography.CryptographicException ex)
        {
            _logger.LogError(ex,
                "Failed to decrypt OAuth secret field {Field}. The data protection key ring may have rotated or the stored ciphertext is corrupt. This provider will be treated as not configured.",
                fieldName);
            return null;
        }
    }
}
