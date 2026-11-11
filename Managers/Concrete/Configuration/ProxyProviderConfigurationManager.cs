using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Concrete.Configuration;

/// <summary>
/// Owns the ProxyProviderConfigurations table — behavior-preserving lift
/// from <c>ConfigurationManager.AntiBot.cs</c> as part of T-0688
/// (Wave F sub-slice 2 — Config family).
/// </summary>
public sealed class ProxyProviderConfigurationManager : IProxyProviderConfigurationManager
{
    private readonly SailboatNexusContext _context;
    private readonly IConfiguration _configuration;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<ProxyProviderConfigurationManager> _logger;

    public ProxyProviderConfigurationManager(
        SailboatNexusContext context,
        IConfiguration configuration,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<ProxyProviderConfigurationManager> logger)
    {
        _context = context;
        _configuration = configuration;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    /// <summary>
    /// Loads proxy provider credentials from IConfiguration (sourced from .env file).
    /// </summary>
    private void LoadProxyProviderCredentials(ProxyProviderConfiguration provider)
    {
        if (string.IsNullOrWhiteSpace(provider.CredentialsConfigKey))
            return;

        // Load credentials from config path, e.g., "ProxyProviders:IPRoyal:Username"
        var basePath = provider.CredentialsConfigKey;
        provider.Username = _configuration[$"{basePath}:Username"];
        provider.Password = _configuration[$"{basePath}:Password"];
        provider.ApiKey = _configuration[$"{basePath}:ApiKey"];
    }

    public async Task<List<ProxyProviderConfiguration>> GetAllProxyProvidersAsync(CancellationToken cancellationToken = default)
    {
        var providers = await _context.ProxyProviderConfigurations
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        foreach (var provider in providers)
            LoadProxyProviderCredentials(provider);

        return providers;
    }

    public async Task<ProxyProviderConfiguration?> GetProxyProviderByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var provider = await _context.ProxyProviderConfigurations.FindAsync(new object[] { id }, cancellationToken);
        if (provider != null)
            LoadProxyProviderCredentials(provider);
        return provider;
    }

    public async Task<List<ProxyProviderConfiguration>> GetEnabledProxyProvidersAsync(CancellationToken cancellationToken = default)
    {
        var providers = await _context.ProxyProviderConfigurations
            .Where(p => p.IsEnabled)
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        foreach (var provider in providers)
            LoadProxyProviderCredentials(provider);

        return providers;
    }

    public async Task<List<ProxyProviderConfiguration>> GetProxyProvidersByTypeAsync(string providerType, CancellationToken cancellationToken = default)
    {
        var providers = await _context.ProxyProviderConfigurations
            .Where(p => p.ProviderType.ToLower() == providerType.ToLower())
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        foreach (var provider in providers)
            LoadProxyProviderCredentials(provider);

        return providers;
    }

    public async Task<ProxyProviderConfiguration?> GetBestProxyProviderByTypeAsync(string providerType, CancellationToken cancellationToken = default)
    {
        var provider = await _context.ProxyProviderConfigurations
            .Where(p => p.IsEnabled && p.ProviderType.ToLower() == providerType.ToLower())
            .OrderByDescending(p => p.SuccessfulRequests)
            .FirstOrDefaultAsync(cancellationToken);

        if (provider != null)
            LoadProxyProviderCredentials(provider);

        return provider;
    }

    public async Task<ProxyProviderConfiguration> CreateProxyProviderAsync(ProxyProviderConfiguration provider, CancellationToken cancellationToken = default)
    {
        provider.CreatedAt = DateTime.UtcNow;
        provider.UpdatedAt = DateTime.UtcNow;

        // Credentials are NOT stored in DB - they come from .env via CredentialsConfigKey
        // Clear any accidentally set values
        provider.Username = null;
        provider.Password = null;
        provider.ApiKey = null;

        _context.ProxyProviderConfigurations.Add(provider);
        await _context.SaveChangesAsync(cancellationToken);

        // Load credentials from config for the returned object
        LoadProxyProviderCredentials(provider);

        _logger.LogInformation("Created proxy provider configuration: {Name} ({Type})", provider.Name, provider.ProviderType);
        return provider;
    }

    public async Task<ProxyProviderConfiguration?> UpdateProxyProviderAsync(int id, UpdateProxyProviderConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        var provider = await _context.ProxyProviderConfigurations.FindAsync(new object[] { id }, cancellationToken);
        if (provider == null)
            return null;

        // Update only provided fields (non-sensitive settings only)
        if (request.ProviderType != null) provider.ProviderType = request.ProviderType;
        if (request.Name != null) provider.Name = request.Name;
        if (request.IsEnabled.HasValue) provider.IsEnabled = request.IsEnabled.Value;
        if (request.CredentialsConfigKey != null) provider.CredentialsConfigKey = request.CredentialsConfigKey;
        if (request.ProxyHost != null) provider.ProxyHost = request.ProxyHost;
        if (request.ProxyPort.HasValue) provider.ProxyPort = request.ProxyPort.Value;
        if (request.Protocol != null) provider.Protocol = request.Protocol;
        if (request.Country != null) provider.Country = request.Country;
        if (request.City != null) provider.City = request.City;
        if (request.State != null) provider.State = request.State;
        if (request.SessionType != null) provider.SessionType = request.SessionType;
        if (request.SessionDurationMinutes.HasValue) provider.SessionDurationMinutes = request.SessionDurationMinutes.Value;
        if (request.UseResidential.HasValue) provider.UseResidential = request.UseResidential.Value;
        if (request.UseDatacenter.HasValue) provider.UseDatacenter = request.UseDatacenter.Value;
        if (request.UseMobile.HasValue) provider.UseMobile = request.UseMobile.Value;
        if (request.MaxRequestsPerMinute.HasValue) provider.MaxRequestsPerMinute = request.MaxRequestsPerMinute.Value;
        if (request.MaxConcurrentConnections.HasValue) provider.MaxConcurrentConnections = request.MaxConcurrentConnections.Value;
        if (request.ConnectionTimeoutSeconds.HasValue) provider.ConnectionTimeoutSeconds = request.ConnectionTimeoutSeconds.Value;

        provider.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        // Load credentials from config for the returned object
        LoadProxyProviderCredentials(provider);

        _logger.LogInformation("Updated proxy provider configuration: {Name} ({Type})", provider.Name, provider.ProviderType);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return provider;
    }

    public async Task<bool> DeleteProxyProviderAsync(int id, CancellationToken cancellationToken = default)
    {
        var provider = await _context.ProxyProviderConfigurations.FindAsync(new object[] { id }, cancellationToken);
        if (provider == null)
            return false;

        _context.ProxyProviderConfigurations.Remove(provider);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Deleted proxy provider configuration: {Name} ({Type})", provider.Name, provider.ProviderType);
        return true;
    }

    public async Task<ProxyProviderConfiguration?> ToggleProxyProviderAsync(int id, CancellationToken cancellationToken = default)
    {
        var provider = await _context.ProxyProviderConfigurations.FindAsync(new object[] { id }, cancellationToken);
        if (provider == null)
            return null;

        provider.IsEnabled = !provider.IsEnabled;
        provider.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Toggled proxy provider {Name} to {Status}", provider.Name, provider.IsEnabled ? "enabled" : "disabled");
        return provider;
    }

    public async Task<bool> UpdateProxyMetricsAsync(int id, int requestCount, int successCount, int failureCount, double averageResponseTimeMs, string? errorMessage, CancellationToken cancellationToken = default)
    {
        var provider = await _context.ProxyProviderConfigurations.FindAsync(new object[] { id }, cancellationToken);
        if (provider == null)
            return false;

        // Update metrics
        provider.TotalRequests += requestCount;
        provider.SuccessfulRequests += successCount;
        provider.FailedRequests += failureCount;
        provider.LastUsedAt = DateTime.UtcNow;

        if (averageResponseTimeMs > 0)
        {
            // Calculate running average
            var totalPrevious = provider.AverageResponseTimeMs * (provider.TotalRequests - requestCount);
            var totalNew = averageResponseTimeMs * requestCount;
            provider.AverageResponseTimeMs = (totalPrevious + totalNew) / provider.TotalRequests;
        }

        if (!string.IsNullOrEmpty(errorMessage))
        {
            provider.LastErrorMessage = errorMessage;
            provider.LastErrorAt = DateTime.UtcNow;
        }

        provider.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<ProxyProviderConfiguration?> ResetProxyMetricsAsync(int id, CancellationToken cancellationToken = default)
    {
        var provider = await _context.ProxyProviderConfigurations.FindAsync(new object[] { id }, cancellationToken);
        if (provider == null)
            return null;

        provider.TotalRequests = 0;
        provider.SuccessfulRequests = 0;
        provider.FailedRequests = 0;
        provider.AverageResponseTimeMs = 0;
        provider.LastUsedAt = null;
        provider.LastErrorMessage = null;
        provider.LastErrorAt = null;
        provider.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Reset metrics for proxy provider: {Name}", provider.Name);
        return provider;
    }

    public async Task<bool> CreateDefaultProxyProvidersAsync(CancellationToken cancellationToken = default)
    {
        var createdProviders = new List<ProxyProviderConfiguration>();

        foreach (ProxyProviderType providerType in Enum.GetValues<ProxyProviderType>())
        {
            var exists = await ProxyProviderExistsAsync(providerType.ToString(), cancellationToken);
            if (!exists)
            {
                var provider = ProxyProviderConfiguration.CreateDefault(providerType);
                provider.IsEnabled = false; // Disabled by default until credentials are configured
                _context.ProxyProviderConfigurations.Add(provider);
                createdProviders.Add(provider);
            }
        }

        if (createdProviders.Count > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Created {Count} default proxy provider configurations", createdProviders.Count);
            return true;
        }

        return false;
    }

    public async Task<bool> ProxyProviderExistsAsync(string providerType, CancellationToken cancellationToken = default)
    {
        return await _context.ProxyProviderConfigurations
            .AnyAsync(p => p.ProviderType.ToLower() == providerType.ToLower(), cancellationToken);
    }
}
