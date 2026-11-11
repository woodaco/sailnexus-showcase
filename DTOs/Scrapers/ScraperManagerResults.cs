namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Result of scraper log retrieval
/// </summary>
public class ScraperLogsResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public int ScraperId { get; set; }
    public string ScraperName { get; set; } = "";
    public List<ScraperLogEntry> Logs { get; set; } = new();
    public int TotalCount { get; set; }
}

public class ScraperLogEntry
{
    public string Id { get; set; } = "";
    public string Timestamp { get; set; } = "";
    public string Level { get; set; } = "INFO";
    public string Message { get; set; } = "";
    public string Source { get; set; } = "";
    public string? Phase { get; set; }
    public string? SubPhase { get; set; }
    public int? ItemsProcessed { get; set; }
    public int? ItemsFailed { get; set; }
    public double? ProgressPercentage { get; set; }
}

/// <summary>
/// Result of cancelling a scraper run
/// </summary>
public class CancelRunResult
{
    public bool Success { get; set; }
    public int RunId { get; set; }
    public string Status { get; set; } = "";
    public string? PreviousStatus { get; set; }
    public string Message { get; set; } = "";
    public string? Error { get; set; }
}

/// <summary>
/// Result of bulk cancellation operation
/// </summary>
public class BulkCancelResult
{
    public bool Success { get; set; }
    public int CancelledCount { get; set; }
    public string Message { get; set; } = "";
    public string? Error { get; set; }
}

/// <summary>
/// Result of starting a scraper from admin interface
/// </summary>
public class AdminStartScraperResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public string? SessionId { get; set; }
    public int ScraperId { get; set; }
    public string? ScraperName { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Result of stopping a scraper from admin interface
/// </summary>
public class AdminStopScraperResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public int ScraperId { get; set; }
    public string? ScraperName { get; set; }
    public int RunsCancelled { get; set; }
    public int SessionsStopped { get; set; }
    public int SessionsDestroyed { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Result of pausing a scraper from admin interface
/// </summary>
public class AdminPauseScraperResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public int ScraperId { get; set; }
    public string? ScraperName { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Result of force resetting a scraper
/// </summary>
public class ForceResetResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public int ScraperId { get; set; }
    public string? ScraperName { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Admin worker status for Crawl4AI sessions
/// </summary>
public class AdminWorkerStatus
{
    public string WorkerId { get; set; } = "";
    public string Status { get; set; } = "";
    public bool IsRunning { get; set; }
    public string? StartTime { get; set; }
    public AdminWorkerConfig Config { get; set; } = new();
    public AdminWorkerStats Stats { get; set; } = new();
}

/// <summary>
/// Worker configuration info
/// </summary>
public class AdminWorkerConfig
{
    public int ScraperId { get; set; }
    public string Name { get; set; } = "";
    public string TargetDomain { get; set; } = "";
    public string ScraperType { get; set; } = "Crawl4AI";
}

/// <summary>
/// Worker statistics
/// </summary>
public class AdminWorkerStats
{
    public int PagesScraped { get; set; }
    public int ItemsExtracted { get; set; }
    public int Errors { get; set; }
    public double SuccessRate { get; set; } = 100.0;
}

/// <summary>
/// Result of processing a status callback from Python
/// </summary>
public class CallbackProcessingResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public string? Error { get; set; }
}

/// <summary>
/// Result of processing a data callback from Python
/// </summary>
public class DataCallbackResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public int NewCount { get; set; }
    public int PendingReviewCount { get; set; }
    public int UpdatedCount { get; set; }
    public int ErroredCount { get; set; }
    public string? Error { get; set; }
}
