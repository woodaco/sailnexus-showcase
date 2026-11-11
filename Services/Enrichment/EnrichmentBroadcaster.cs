#nullable enable
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Enrichment;
using SailNexus.Hubs;
using SailNexus.Models.Enrichment;

namespace SailNexus.Services.Enrichment;

/// <summary>
/// W4-5: routes enrichment job-status events to the User who requested the
/// job, falling back to the <c>Admins</c> group when the job has no
/// requester (scheduler / fleet sweep). The old "broadcast every job's
/// status to every admin" behavior leaked one user's enrichment activity
/// to every operator and missed the actual stakeholder.
/// </summary>
public sealed class EnrichmentBroadcaster : IEnrichmentBroadcaster
{
    private readonly IHubContext<ScraperHub> _hub;
    private readonly SailboatNexusContext _db;

    public EnrichmentBroadcaster(IHubContext<ScraperHub> hub, SailboatNexusContext db)
    {
        _hub = hub;
        _db = db;
    }

    public async Task BroadcastAsync(BoatEnrichmentJob job, CancellationToken ct)
    {
        var evt = new EnrichmentJobStatusEvent(
            JobId: job.Id,
            Scope: job.Scope,
            Status: job.Status,
            Stage: job.CurrentStage,
            Moderation: job.Moderation,
            BoatId: job.BoatId,
            BoatListingId: job.BoatListingId,
            FailureReason: job.FailureReason,
            TimestampUtc: DateTime.UtcNow);

        // W4-5: route to the requester's User identifier when known.
        // SignalR's Clients.User() resolves Context.UserIdentifier, which the
        // hub binds to ClaimTypes.NameIdentifier (= AspNetUserId). Look that
        // up from the internal int User.Id. Jobs without a requester
        // (scheduler/fan-out-with-null-parent) fall back to Admins.
        string? aspNetUserId = null;
        if (job.RequestedByUserId.HasValue)
        {
            aspNetUserId = await _db.Users.AsNoTracking()
                .Where(u => u.Id == job.RequestedByUserId.Value)
                .Select(u => u.AspNetUserId)
                .FirstOrDefaultAsync(ct);
        }

        var target = !string.IsNullOrEmpty(aspNetUserId)
            ? _hub.Clients.User(aspNetUserId)
            : _hub.Clients.Group("Admins");

        await target.SendAsync(SignalRMethods.Scraper.EnrichmentJobStatusChanged, evt, ct);
    }
}
