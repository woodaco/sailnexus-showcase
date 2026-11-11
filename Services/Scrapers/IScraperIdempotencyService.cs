namespace SailNexus.Services.Scrapers;

/// <summary>
/// Service for ensuring idempotent processing of scraper callback messages.
/// Uses distributed cache (Redis) to track processed message IDs across instances.
/// </summary>
public interface IScraperIdempotencyService
{
    /// <summary>Check if a message has already been processed.</summary>
    Task<bool> IsProcessedAsync(string stream, string messageId);

    /// <summary>Mark a message as processed with optional TTL (default 2 hours).</summary>
    Task MarkProcessedAsync(string stream, string messageId, TimeSpan? ttl = null);
}
