// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 2 — Config family).
// Owns the AntiBotConfiguration row + the DomainStrategyCache table that
// stores the per-domain fetch-strategy learner outcomes. The Safe variant
// is used by Python on cold-boot before the schema is reachable.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration;

public interface IAntiBotConfigurationManager
{
    Task<AntiBotConfiguration> GetAntiBotConfigurationAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns null on DB failure — used on the Python startup path.</summary>
    Task<AntiBotConfiguration?> GetAntiBotConfigurationSafeAsync(CancellationToken cancellationToken = default);

    /// <summary>Partial update — only non-null fields on the request are applied.</summary>
    Task<AntiBotConfiguration> UpdateAntiBotConfigurationAsync(UpdateAntiBotConfigurationRequest request, CancellationToken cancellationToken = default);

    Task<AntiBotConfiguration> ResetAntiBotConfigurationToDefaultsAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns all persisted domain strategy learnings, evicting rows older than 24 hours as a side-effect.</summary>
    Task<List<DomainStrategyCache>> GetDomainStrategiesAsync(CancellationToken cancellationToken = default);

    /// <summary>Upsert called by Python whenever the in-memory learner decides a new outcome for a domain.</summary>
    Task<DomainStrategyCache> UpsertDomainStrategyAsync(UpsertDomainStrategyCacheRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Admin-driven override: explicitly set the persisted strategy + proxy for
    /// a domain without touching the success/failure counters. Used by the
    /// Anti-Bot admin UI to force a fetch strategy or pin a proxy when the
    /// learner has converged on a stale/wrong outcome.
    /// </summary>
    Task<DomainStrategyCache> SetDomainPolicyAsync(SetDomainPolicyRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clear all domain strategies learned under the given proxy. Called by
    /// ProxyService on rotation so a stale learning can't bypass a new IP's
    /// actual reputation.
    /// </summary>
    Task<int> ClearDomainStrategiesForProxyAsync(int proxyId, CancellationToken cancellationToken = default);

    Task<int> ClearAllDomainStrategiesAsync(CancellationToken cancellationToken = default);
}
