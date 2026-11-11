// Cross-cutting notifier extracted from the ConfigurationManager god-class
// as part of T-0688 (Wave F sub-slice 2 — Config family).
// ~15 call sites across the Config partials (and the LLM sibling partials)
// fire-and-forget this after a successful save so the Python service's
// ConfigLoader hot-reloads its snapshot rather than waiting on its 60s
// poll. Extracting the notifier means every narrow Config manager can
// take this dependency alone instead of dragging in a god surface; it
// also unblocks ScheduleConfigurationManager + ManagedLlmReconcilerHostedService
// + ManagedLlmOrchestratorShared from depending on the full
// IConfigurationManager just to fire the webhook.
//
// Implementation lives in
// Managers/Concrete/Configuration/PythonConfigReloadNotifier.cs.
// HEAD path:
//   - HEAD /api/v1/health with a 1s cap; on non-2xx or any exception,
//     skip the rest entirely (Python's own 60s poll picks up changes).
//   - On success, POST /api/v1/admin/config/reload up to 3 times with
//     exponential backoff (2s, 4s).
// The named HTTP client "PythonScraperManager" is registered in
// ServiceCollectionExtensions and carries the PythonScraperAuthHandler
// (X-Api-Key).

namespace SailNexus.Managers.Abstract.Configuration;

public interface IPythonConfigReloadNotifier
{
    /// <summary>
    /// Fire-and-forget reload of the Python ConfigLoader snapshot. Returns
    /// when the webhook has been confirmed (max 3 retries) or skipped
    /// because Python isn't reachable. Never throws — failures degrade to
    /// the Python poll loop.
    /// </summary>
    Task NotifyPythonServiceConfigReloadAsync(CancellationToken cancellationToken = default);
}
