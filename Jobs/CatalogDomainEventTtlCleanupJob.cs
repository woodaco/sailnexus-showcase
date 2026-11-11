using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Jobs;

/// <summary>
/// Enforces the 30-day retention on <see cref="SailNexus.Models.Catalog.CatalogDomainEvent"/>
/// rows. The derived <see cref="SailNexus.Models.Notifications.NotificationEvent"/>
/// rows hold the user-visible history; raw catalog events are forensic data
/// only and expire after 30 days.
///
/// Registered as a Hangfire daily recurring job at 03:00 UTC on the
/// <c>alerts</c> queue.
/// </summary>
public class CatalogDomainEventTtlCleanupJob
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<CatalogDomainEventTtlCleanupJob> _logger;

    private static readonly TimeSpan RetentionWindow = TimeSpan.FromDays(30);
    private const int BatchSize = 5000;

    public CatalogDomainEventTtlCleanupJob(
        SailboatNexusContext context,
        ILogger<CatalogDomainEventTtlCleanupJob> logger)
    {
        _context = context;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 1)]
    [Queue("alerts")]
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow - RetentionWindow;
        var totalDeleted = 0;
        _logger.LogInformation("Starting CatalogDomainEvent TTL cleanup (cutoff: {Cutoff})", cutoff);

        while (!cancellationToken.IsCancellationRequested)
        {
            // Delete in batches so we never hold a million-row transaction.
            var deleted = await _context.CatalogDomainEvents
                .Where(e => e.OccurredAt < cutoff)
                .OrderBy(e => e.Id)
                .Take(BatchSize)
                .ExecuteDeleteAsync(cancellationToken);

            totalDeleted += deleted;

            if (deleted < BatchSize)
                break;
        }

        _logger.LogInformation(
            "CatalogDomainEvent TTL cleanup complete — deleted {Count} rows older than {Cutoff}",
            totalDeleted, cutoff);
    }
}
