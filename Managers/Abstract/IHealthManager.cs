using SailNexus.DTOs.Common;
using SailNexus.Models.Configuration;
using SailNexus.Models.Health;

namespace SailNexus.Managers.Abstract;

public interface IHealthManager
{
    Task<ApiHealthStatusDto> GetApiHealthAsync(CancellationToken cancellationToken = default);
    Task<LlmHealthStatus> GetLlmHealthAsync(CancellationToken cancellationToken = default);
    Task<SystemHealthDto> GetSystemHealthAsync(CancellationToken cancellationToken = default);
    Task<HealthComponentDto> GetDatabaseHealthAsync(CancellationToken cancellationToken = default);
    Task<HealthComponentDto> GetScraperHealthAsync(CancellationToken cancellationToken = default);

    // LLM Testing and Diagnostics
    Task<LlmTestResponse> TestLlmConnectionAsync(string query, float temperature = 0.7f, CancellationToken cancellationToken = default);
    Task<LlmDiagnosticResult> RunLlmDiagnosticAsync(CancellationToken cancellationToken = default);

    // Configuration Access
    Task<ServiceUrlConfiguration?> GetServiceUrlConfigurationAsync(CancellationToken cancellationToken = default);
}
