// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 2 — Config family).
// Owns the ServiceUrlConfiguration row — Qdrant / FlareSolverr / Redis /
// backend URLs (internal + external), service-enable flags, and shared
// connection/read timeouts. Python reads this on every poll cycle.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration;

public interface IServiceUrlConfigurationManager
{
    Task<ServiceUrlConfiguration> GetServiceUrlConfigurationAsync(CancellationToken cancellationToken = default);

    Task<ServiceUrlConfiguration> UpdateServiceUrlConfigurationAsync(UpdateServiceUrlConfigurationRequest request, CancellationToken cancellationToken = default);

    Task<ServiceUrlConfiguration> ResetServiceUrlToDefaultsAsync(CancellationToken cancellationToken = default);
}
