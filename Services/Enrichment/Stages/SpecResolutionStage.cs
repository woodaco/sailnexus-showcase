#nullable enable
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;

namespace SailNexus.Services.Enrichment.Stages;

/// <summary>
/// Publishes an enrichment request to Redis and suspends. The pipeline resumes
/// when <see cref="BoatEnrichmentPipeline.ResumeAsync"/> is called with the
/// matching correlation id.
/// </summary>
public sealed class SpecResolutionStage : IEnrichmentStage
{
    private readonly IEnrichmentTransport _transport;
    private readonly IEnrichmentJobStore _store;
    private readonly ILogger<SpecResolutionStage> _logger;

    public SpecResolutionStage(
        IEnrichmentTransport transport,
        IEnrichmentJobStore store,
        ILogger<SpecResolutionStage> logger)
    {
        _transport = transport;
        _store = store;
        _logger = logger;
    }

    public EnrichmentStage Stage => EnrichmentStage.SpecResolution;

    public async Task<StageOutcome> ExecuteAsync(EnrichmentContext ctx, CancellationToken ct)
    {
        // If matches were already attached (resume path), pick the top-ranked and continue.
        if (ctx.Matches.Count > 0)
        {
            var top = ctx.Matches.MaxBy(m => m.Confidence)!;
            return new StageOutcome.Continue(ctx.WithSelectedMatch(top.Id, top.Specs));
        }

        var job = await _store.LoadAsync(ctx.JobId, ct);
        if (job is null)
        {
            return new StageOutcome.Fail($"job {ctx.JobId} not found", Retryable: false);
        }

        if (string.IsNullOrWhiteSpace(ctx.WorkingBoat.Make) || string.IsNullOrWhiteSpace(ctx.WorkingBoat.Model))
        {
            return new StageOutcome.Fail("boat make/model required for spec resolution", Retryable: false);
        }

        var correlationId = Guid.NewGuid().ToString("n");
        job.CorrelationId = correlationId;
        job.CurrentStage = EnrichmentStage.SpecResolution;
        await _store.SaveAsync(job, ct);

        var payload = new EnrichmentRequestPayload(
            CorrelationId: correlationId,
            JobId: ctx.JobId,
            Scope: ctx.Scope,
            Make: ctx.WorkingBoat.Make,
            Model: ctx.WorkingBoat.Model,
            Year: ctx.WorkingBoat.YearIntroduced,
            CaptureDom: ctx.Scope == EnrichmentScope.Listing);

        try
        {
            await _transport.PublishRequestAsync(payload, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "spec resolution transport failure for job {JobId}", ctx.JobId);
            return new StageOutcome.Fail($"transport error: {ex.Message}", Retryable: true);
        }

        return new StageOutcome.Suspend("awaiting python enrichment callback", correlationId);
    }
}
