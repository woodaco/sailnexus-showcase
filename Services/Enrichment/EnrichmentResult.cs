#nullable enable
using SailNexus.Models.Enrichment;

namespace SailNexus.Services.Enrichment;

/// <summary>Terminal or interim outcome of a pipeline execution.</summary>
public abstract record EnrichmentResult
{
    public sealed record Success(int JobId, int BoatId, int? SelectedMatchId) : EnrichmentResult;
    public sealed record Suspended(int JobId, string Reason) : EnrichmentResult;
    public sealed record RequiresModeration(int JobId, int MatchCount) : EnrichmentResult;
    public sealed record Failed(int JobId, EnrichmentStage Stage, string Reason, bool Retryable) : EnrichmentResult;
    public sealed record DeadLettered(int JobId, string Reason) : EnrichmentResult;
    public sealed record Cancelled(int JobId) : EnrichmentResult;
}

/// <summary>What a single stage produces when it runs.</summary>
public abstract record StageOutcome
{
    public sealed record Continue(EnrichmentContext Next) : StageOutcome;
    public sealed record Suspend(string Reason, string CorrelationId) : StageOutcome;
    public sealed record RequiresModeration(IReadOnlyList<int> MatchIds, string? Reason = null) : StageOutcome;
    public sealed record Fail(string Reason, bool Retryable) : StageOutcome;
}
