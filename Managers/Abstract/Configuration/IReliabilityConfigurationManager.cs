// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 2 — Config family).
// Reliability covers four cross-cutting config singletons used by the
// scraper resilience layer:
//   - QualityThresholdsConfiguration (extraction acceptance thresholds)
//   - ResilienceConfiguration (Polly retry/circuit-breaker knobs)
//   - StartupRetryConfiguration (Python scraper boot retry policy — readonly)
//   - QdrantConfiguration (vector-store circuit breaker — readonly)
//   - ConfigPollingConfiguration (Python backend-polling HTTP timeout — readonly)
// All "readonly" Get*Async calls lazily seed defaults if no row exists; they
// don't expose Update/Reset because their values are tuned in code or via
// migrations rather than the admin UI.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration;

public interface IReliabilityConfigurationManager
{
    Task<QualityThresholdsConfiguration> GetQualityThresholdsConfigurationAsync(CancellationToken cancellationToken = default);

    Task<QualityThresholdsConfiguration> UpdateQualityThresholdsConfigurationAsync(UpdateQualityThresholdsConfigurationRequest request, CancellationToken cancellationToken = default);

    Task<QualityThresholdsConfiguration> ResetQualityThresholdsToDefaultsAsync(CancellationToken cancellationToken = default);

    Task<ResilienceConfiguration> GetResilienceConfigurationAsync(CancellationToken cancellationToken = default);

    Task<ResilienceConfiguration> UpdateResilienceConfigurationAsync(UpdateResilienceConfigurationRequest request, CancellationToken cancellationToken = default);

    Task<ResilienceConfiguration> ResetResilienceToDefaultsAsync(CancellationToken cancellationToken = default);

    Task<StartupRetryConfiguration> GetStartupRetryConfigurationAsync(CancellationToken cancellationToken = default);

    Task<QdrantConfiguration> GetQdrantConfigurationAsync(CancellationToken cancellationToken = default);

    Task<ConfigPollingConfiguration> GetConfigPollingConfigurationAsync(CancellationToken cancellationToken = default);
}
