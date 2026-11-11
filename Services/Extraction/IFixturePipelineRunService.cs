using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scrapers;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Upsert + fan-out for fixture pipeline run status. Persistence and the
/// SignalR fan-out share one source of truth so callers (Python HTTP push,
/// future stream consumer) do not need to know about hub plumbing.
/// </summary>
public interface IFixturePipelineRunService
{
    Task<FixturePipelineRun> UpsertAndBroadcastAsync(
        PipelineRunStatusRequest request,
        CancellationToken cancellationToken = default);
}
