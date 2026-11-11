using SailNexus.Constants;
using System.Text;

namespace SailNexus.Infrastructure;

public class ApiKeyService : IApiKeyService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<ApiKeyService> _logger;

    public ApiKeyService(IConfiguration configuration, ILogger<ApiKeyService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<bool> ValidateApiKeyAsync(string apiKey)
    {
        await Task.Yield(); // Make method actually async

        // Simple validation against configured API keys
        var validApiKeys = _configuration.GetSection(ConfigurationKeys.SecurityApiKeys).Get<string[]>() ?? Array.Empty<string>();

        var isValid = validApiKeys.Contains(apiKey);

        if (!isValid)
        {
            _logger.LogWarning("Invalid API key attempted: {ApiKeyPrefix}...",
                apiKey.Length > 8 ? apiKey.Substring(0, 8) : apiKey);
        }

        return isValid;
    }

    public async Task<string?> GetApiKeyIdAsync(string apiKey)
    {
        await Task.Yield(); // Make method actually async

        // In production, this would look up the API key ID from database
        // For now, return a hash of the API key
        return CryptoUtility.ComputeSha256(apiKey).ToUpperInvariant()[..16];
    }
}
