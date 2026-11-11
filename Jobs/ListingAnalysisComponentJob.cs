using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats.Analysis;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Services.Boats;

namespace SailNexus.Jobs;

public class ListingAnalysisComponentJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ListingAnalysisComponentJob> _logger;

    public ListingAnalysisComponentJob(
        IServiceScopeFactory scopeFactory,
        ILogger<ListingAnalysisComponentJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    [Queue("aianalysis")]
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 300 })]
    // NO DisableConcurrentExecution. Each (listingId, component, batchId) is
    // independent work and SHOULD run concurrently — that is the whole point
    // of the parallel-LLM throughput design (the router bounds real fan-out
    // via per-server slots). A method-level DisableConcurrentExecution here
    // locked on the bare resource "HangFire:ListingAnalysisComponentJob.RunAsync",
    // serializing EVERY component analysis across ALL listings through one
    // mutex: with a queue backlog, followers blocked up to the lock timeout
    // and then failed en masse with DistributedLockTimeoutException (the
    // observed 25-failed / 200-queued storm). Correctness without the lock is
    // guaranteed by two idempotency guards — the orchestrator skips a listing
    // whose batch is already Queued, and this job no-ops on a stale batch
    // (currentBatchId != batchId) — so duplicate or overlapping runs are
    // harmless rather than serialized.
    public async Task RunAsync(
        int listingId,
        Guid batchId,
        AnalysisComponent component,
        string? requestingAspNetUserId,
        AnalysisReason reason,
        CancellationToken ct)
    {
        var batchTag = batchId.ToString()[..8];
        _logger.LogInformation(
            "[{Batch}] Starting {Component} analysis for listing {ListingId} (reason={Reason})",
            batchTag, component, listingId, reason);

        using var scope = _scopeFactory.CreateScope();
        var sp = scope.ServiceProvider;
        var context = sp.GetRequiredService<SailboatNexusContext>();
        var persistence = sp.GetRequiredService<IBoatAnalysisPersistenceService>();
        var broadcaster = sp.GetRequiredService<IAnalysisProgressBroadcaster>();
        // T-0688 Wave G: split god-class lookups to the narrow managers.
        var aiAnalysisManager = sp.GetRequiredService<IBoatListingAIAnalysisManager>();
        var dealAnalysisManager = sp.GetRequiredService<IBoatListingDealAnalysisManager>();

        var currentBatchId = await context.BoatListings
            .Where(b => b.Id == listingId)
            .Select(b => b.AnalysisBatchId)
            .FirstOrDefaultAsync(ct);

        if (currentBatchId != batchId)
        {
            _logger.LogDebug(
                "[{Batch}] Stale batch for listing {ListingId} {Component} — current batch is {CurrentBatch}",
                batchTag, listingId, component, currentBatchId);
            return;
        }

        await broadcaster.BroadcastComponentStartedAsync(requestingAspNetUserId, listingId, component, ct);

        try
        {
            object result = component switch
            {
                AnalysisComponent.Condition => await aiAnalysisManager.AnalyzeBoatConditionAsync(listingId, null, null, ct)
                    ?? throw new InvalidOperationException("Condition analysis returned null"),
                AnalysisComponent.Market => await dealAnalysisManager.GetDealAnalysisAsync(listingId, ct)
                    ?? throw new InvalidOperationException("Deal analysis returned null"),
                AnalysisComponent.Negotiation => await aiAnalysisManager.GenerateNegotiationStrategyAsync(listingId, null, ct)
                    ?? throw new InvalidOperationException("Negotiation strategy returned null"),
                AnalysisComponent.Authenticity => await aiAnalysisManager.CheckListingAuthenticityAsync(listingId, ct)
                    ?? throw new InvalidOperationException("Authenticity check returned null"),
                _ => throw new ArgumentOutOfRangeException(nameof(component))
            };

            var transition = await persistence.SaveComponentResultAsync(listingId, batchId, component, result, ct);

            if (transition.WasStaleBatch)
            {
                _logger.LogDebug(
                    "[{Batch}] Batch superseded during save for listing {ListingId} {Component}",
                    batchTag, listingId, component);
                return;
            }

            await broadcaster.BroadcastComponentCompletedAsync(requestingAspNetUserId, listingId, component, result, ct);

            if (transition.BecameTerminal)
            {
                await broadcaster.BroadcastCompletedAsync(requestingAspNetUserId, listingId, transition.NewStatus, ct);
            }

            _logger.LogInformation(
                "[{Batch}] Completed {Component} for listing {ListingId} — {Old} → {New}",
                batchTag, component, listingId, transition.OldStatus, transition.NewStatus);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[{Batch}] {Component} analysis failed for listing {ListingId}",
                batchTag, component, listingId);

            StatusTransition transition;
            try
            {
                transition = await persistence.SaveComponentFailureAsync(listingId, batchId, component, ex.Message, ct);
            }
            catch (Exception persistEx)
            {
                _logger.LogWarning(persistEx,
                    "[{Batch}] Failed to persist failure for listing {ListingId} {Component}",
                    batchTag, listingId, component);
                throw;
            }

            await broadcaster.BroadcastComponentFailedAsync(requestingAspNetUserId, listingId, component, ex.Message, ct);

            if (transition.BecameTerminal)
            {
                await broadcaster.BroadcastCompletedAsync(requestingAspNetUserId, listingId, transition.NewStatus, ct);
            }

            throw;
        }
    }
}
