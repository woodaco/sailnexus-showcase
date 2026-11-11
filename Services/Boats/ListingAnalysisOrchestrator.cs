using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats.Analysis;
using SailNexus.Jobs;

namespace SailNexus.Services.Boats;

public class ListingAnalysisOrchestrator : IListingAnalysisOrchestrator
{
    private readonly SailboatNexusContext _context;
    private readonly IBackgroundJobClient _hangfire;
    private readonly IBoatAnalysisPersistenceService _persistence;
    private readonly IAnalysisProgressBroadcaster _broadcaster;
    private readonly ILogger<ListingAnalysisOrchestrator> _logger;

    public ListingAnalysisOrchestrator(
        SailboatNexusContext context,
        IBackgroundJobClient hangfire,
        IBoatAnalysisPersistenceService persistence,
        IAnalysisProgressBroadcaster broadcaster,
        ILogger<ListingAnalysisOrchestrator> logger)
    {
        _context = context;
        _hangfire = hangfire;
        _persistence = persistence;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    public async Task<ListingAnalysisTicket> RequestAnalysisAsync(
        int listingId,
        AnalysisReason reason,
        string? requestingAspNetUserId = null,
        AnalysisPriority priority = AnalysisPriority.Normal,
        CancellationToken ct = default)
    {
        var listing = await _context.BoatListings
            .Where(b => b.Id == listingId)
            .Select(b => new { b.Id, b.AnalysisStatus, b.AnalysisBatchId })
            .FirstOrDefaultAsync(ct);

        if (listing == null)
            throw new InvalidOperationException($"Listing {listingId} not found");

        var existingStatus = ParseStatus(listing.AnalysisStatus);
        if (existingStatus == AnalysisStatus.Queued && listing.AnalysisBatchId.HasValue)
        {
            _logger.LogDebug(
                "Skipping duplicate analysis request for listing {ListingId} — batch {BatchId} is Queued",
                listingId, listing.AnalysisBatchId.Value);
            return new ListingAnalysisTicket(
                listingId, listing.AnalysisBatchId.Value, AnalysisStatus.Queued, DateTime.UtcNow);
        }

        var batchId = Guid.NewGuid();
        await _persistence.OpenBatchAsync(listingId, batchId, ct);

        EnqueueComponentJobs(listingId, batchId, requestingAspNetUserId, reason);

        await _broadcaster.BroadcastStartedAsync(requestingAspNetUserId, listingId, reason, ct);

        _logger.LogInformation(
            "Enqueued 4-component analysis for listing {ListingId} batch {BatchId} (reason={Reason}, priority={Priority})",
            listingId, batchId, reason, priority);

        return new ListingAnalysisTicket(listingId, batchId, AnalysisStatus.Queued, DateTime.UtcNow);
    }

    public async Task<ListingAnalysisTicket> RequestComponentAsync(
        int listingId,
        AnalysisComponent component,
        AnalysisReason reason,
        string? requestingAspNetUserId = null,
        CancellationToken ct = default)
    {
        var listing = await _context.BoatListings
            .Where(b => b.Id == listingId)
            .Select(b => new { b.Id, b.AnalysisBatchId, b.AnalysisStatus })
            .FirstOrDefaultAsync(ct);

        if (listing == null)
            throw new InvalidOperationException($"Listing {listingId} not found");

        var batchId = listing.AnalysisBatchId ?? Guid.NewGuid();
        var status = ParseStatus(listing.AnalysisStatus);

        if (!listing.AnalysisBatchId.HasValue
            || status is AnalysisStatus.PartiallyCompleted or AnalysisStatus.Failed or AnalysisStatus.NeverAnalyzed)
        {
            batchId = Guid.NewGuid();
            await _persistence.OpenBatchAsync(listingId, batchId, ct);
        }

        _hangfire.Enqueue<ListingAnalysisComponentJob>(j =>
            j.RunAsync(listingId, batchId, component, requestingAspNetUserId, reason, CancellationToken.None));

        _logger.LogInformation(
            "Enqueued single-component analysis for listing {ListingId} component={Component} batch={BatchId}",
            listingId, component, batchId);

        return new ListingAnalysisTicket(listingId, batchId, AnalysisStatus.Queued, DateTime.UtcNow);
    }

    public async Task<ListingAnalysisTicket> RegenerateAsync(
        int listingId,
        string? requestingAspNetUserId = null,
        CancellationToken ct = default)
    {
        await _persistence.InvalidateAnalysisAsync(listingId, ct);
        return await RequestAnalysisAsync(
            listingId,
            AnalysisReason.ExplicitRegenerate,
            requestingAspNetUserId,
            AnalysisPriority.High,
            ct);
    }

    public async Task<ListingAnalysisSnapshot> GetStatusAsync(
        int listingId,
        CancellationToken ct = default)
    {
        var row = await _context.BoatListings
            .Where(b => b.Id == listingId)
            .Select(b => new
            {
                b.AnalysisStatus,
                b.ConditionAnalyzedAt,
                b.MarketAnalyzedAt,
                b.NegotiationAnalyzedAt,
                b.AuthenticityAnalyzedAt,
                b.LastAnalysisErrorMessage
            })
            .FirstOrDefaultAsync(ct);

        if (row == null)
            throw new InvalidOperationException($"Listing {listingId} not found");

        var overall = ParseStatus(row.AnalysisStatus);
        var perComponent = (DateTime? at) => new ComponentAnalysisState(
            at.HasValue ? AnalysisStatus.Completed : overall,
            at,
            row.LastAnalysisErrorMessage);

        return new ListingAnalysisSnapshot(
            listingId,
            overall,
            perComponent(row.ConditionAnalyzedAt),
            perComponent(row.MarketAnalyzedAt),
            perComponent(row.NegotiationAnalyzedAt),
            perComponent(row.AuthenticityAnalyzedAt));
    }

    private void EnqueueComponentJobs(
        int listingId, Guid batchId, string? userId, AnalysisReason reason)
    {
        _hangfire.Enqueue<ListingAnalysisComponentJob>(j =>
            j.RunAsync(listingId, batchId, AnalysisComponent.Condition, userId, reason, CancellationToken.None));
        _hangfire.Enqueue<ListingAnalysisComponentJob>(j =>
            j.RunAsync(listingId, batchId, AnalysisComponent.Market, userId, reason, CancellationToken.None));
        _hangfire.Enqueue<ListingAnalysisComponentJob>(j =>
            j.RunAsync(listingId, batchId, AnalysisComponent.Negotiation, userId, reason, CancellationToken.None));
        _hangfire.Enqueue<ListingAnalysisComponentJob>(j =>
            j.RunAsync(listingId, batchId, AnalysisComponent.Authenticity, userId, reason, CancellationToken.None));
    }

    private static AnalysisStatus ParseStatus(string? raw)
        => Enum.TryParse<AnalysisStatus>(raw, out var s) ? s : AnalysisStatus.NeverAnalyzed;
}
