#nullable enable
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Enrichment;

namespace SailNexus.Managers.Abstract;

public interface IBoatEnrichmentManager
{
    Task<BoatEnrichmentJobDto> StartAsync(StartEnrichmentRunRequest request, int userId, CancellationToken ct);
    Task<BoatEnrichmentJobDto?> GetAsync(int jobId, CancellationToken ct);
    Task<PagedResult<BoatEnrichmentJobDto>> ListAsync(EnrichmentJobFilter filter, CancellationToken ct);
    Task<BoatEnrichmentJobDto> ApproveAsync(int jobId, int matchId, int userId, string? notes, CancellationToken ct);
    Task<BoatEnrichmentJobDto> RejectAsync(int jobId, int userId, string reason, CancellationToken ct);
    Task<BoatEnrichmentJobDto> CancelAsync(int jobId, int userId, CancellationToken ct);
    Task<BoatEnrichmentJobDto> RetryAsync(int jobId, int userId, CancellationToken ct);
    Task<EnrichmentStatsDto> GetStatsAsync(DateTime from, DateTime to, CancellationToken ct);

    /// <summary>
    /// Paged listing of jobs in the <see cref="Models.Enrichment.EnrichmentStatus.DeadLettered"/>
    /// terminal state. Backs the admin DLQ viewer. Returns a slim
    /// <see cref="DlqJobDto"/> per row (no match payloads, no moderation
    /// notes) — clients call the existing <c>GET jobs/{id}</c> for the
    /// full record.
    /// </summary>
    Task<PagedResult<DlqJobDto>> ListDeadLetteredAsync(int page, int pageSize, CancellationToken ct);

    /// <summary>
    /// Replay a single dead-lettered job by flipping it back to Queued,
    /// resetting <c>AttemptCount</c> + <c>CorrelationId</c>, and enqueuing
    /// a fresh Hangfire run. Thin wrapper over <see cref="RetryAsync"/> that
    /// surfaces a DLQ-specific result envelope and rejects jobs that aren't
    /// actually dead-lettered (use plain Retry for Failed/Cancelled).
    /// </summary>
    Task<DlqReplayResultDto> ReplayDeadLetteredAsync(int jobId, int userId, CancellationToken ct);
}
