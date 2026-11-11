// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 2 — Config family).
// Owns the ProxyProviderConfigurations table and the per-provider metrics
// (TotalRequests / SuccessfulRequests / FailedRequests / AvgResponseTime).
// Credentials are NOT persisted — they come from IConfiguration (.env via
// CredentialsConfigKey path) and are projected onto the returned entity.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration;

public interface IProxyProviderConfigurationManager
{
    Task<List<ProxyProviderConfiguration>> GetAllProxyProvidersAsync(CancellationToken cancellationToken = default);

    Task<ProxyProviderConfiguration?> GetProxyProviderByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<List<ProxyProviderConfiguration>> GetEnabledProxyProvidersAsync(CancellationToken cancellationToken = default);

    Task<List<ProxyProviderConfiguration>> GetProxyProvidersByTypeAsync(string providerType, CancellationToken cancellationToken = default);

    /// <summary>Returns the most successful enabled provider for the given type.</summary>
    Task<ProxyProviderConfiguration?> GetBestProxyProviderByTypeAsync(string providerType, CancellationToken cancellationToken = default);

    Task<ProxyProviderConfiguration> CreateProxyProviderAsync(ProxyProviderConfiguration provider, CancellationToken cancellationToken = default);

    Task<ProxyProviderConfiguration?> UpdateProxyProviderAsync(int id, UpdateProxyProviderConfigurationRequest request, CancellationToken cancellationToken = default);

    Task<bool> DeleteProxyProviderAsync(int id, CancellationToken cancellationToken = default);

    Task<ProxyProviderConfiguration?> ToggleProxyProviderAsync(int id, CancellationToken cancellationToken = default);

    Task<bool> UpdateProxyMetricsAsync(int id, int requestCount, int successCount, int failureCount, double averageResponseTimeMs, string? errorMessage, CancellationToken cancellationToken = default);

    Task<ProxyProviderConfiguration?> ResetProxyMetricsAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Creates default rows for all supported provider types. Returns true if any new row was inserted.</summary>
    Task<bool> CreateDefaultProxyProvidersAsync(CancellationToken cancellationToken = default);

    Task<bool> ProxyProviderExistsAsync(string providerType, CancellationToken cancellationToken = default);
}
