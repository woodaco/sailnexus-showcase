using SailNexus.DTOs.Common;
using SailNexus.Models.Health;

namespace SailNexus.Monitoring;

public interface IHealthService
{
    Task<ApiHealthStatusDto> GetApiHealthAsync(CancellationToken cancellationToken = default);
    Task<LlmHealthStatus> GetLlmHealthAsync(CancellationToken cancellationToken = default);
    Task<HealthComponentDto> GetDatabaseHealthAsync(CancellationToken cancellationToken = default);
    Task<HealthComponentDto> GetScraperHealthAsync(CancellationToken cancellationToken = default);
}
