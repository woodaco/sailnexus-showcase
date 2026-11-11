namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Shared result / DTO types returned by the scraper callback services
/// (Status / Semantic / Cancellation / Query / Fixture).
///
/// Carved out of the old <c>IScraperCallbackManager</c> god-interface file
/// (T-0688 Wave E). Every property kept verbatim so result shapes
/// returned to controllers (ScraperLifecycleController), the stream
/// dispatcher (StreamMessageDispatcher), and JSON-serialised responses are
/// byte-for-byte identical to the pre-split god-interface.
/// </summary>
public class ActiveScraperConfigDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TargetUrl { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int IntervalMinutes { get; set; }
    public string? ScheduleCron { get; set; }
    public string Status { get; set; } = string.Empty;
    public object? BrowserConfig { get; set; }
    public object? Config { get; set; }
    public object? ExtractionConfig { get; set; }
    public object? DiscoveryConfig { get; set; }
    public object? DomainConfig { get; set; }
    public object? BoatSpecsSchema { get; set; }
}

public class ScraperStatusUpdateResult
{
    public bool Success { get; set; }
    public bool ProcessingFailed { get; set; }
    public List<string> ProcessingErrors { get; set; } = new();
    public string? Message { get; set; }
    public bool Duplicate { get; set; }
    public string? RequestId { get; set; }
}

public class ScraperProgressUpdateResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
}

public class ScraperListingsUpdateResult
{
    public bool Success { get; set; }
    public bool Duplicate { get; set; }
    public string? Message { get; set; }
    public int ProcessedCount { get; set; }
    public int TotalCount { get; set; }
    public int NewListings { get; set; }
    public int UpdatedListings { get; set; }
    public List<string> Errors { get; set; } = new();
}

public class SemanticAnalysisProcessingResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public string? AnalysisId { get; set; }
    public int EntityId { get; set; }
}

public class MarketIntelligenceProcessingResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public int IntelligenceId { get; set; }
    public string? MarketCategory { get; set; }
}

public class RecommendationsProcessingResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
}

public class LearningFeedbackProcessingResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
}

public class RunCancellationResult
{
    public bool Success { get; set; }
    public int RunId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? PreviousStatus { get; set; }
    public string? Message { get; set; }
    public string? Error { get; set; }
    public bool NotFound { get; set; }
    public bool InvalidState { get; set; }
    public string? CurrentStatus { get; set; }
}

public class ShouldContinueResult
{
    public bool ShouldContinue { get; set; }
    public string Reason { get; set; } = string.Empty;
    public int RunId { get; set; }
    public string? Status { get; set; }
    public DateTime? LastHeartbeat { get; set; }
    public string? Error { get; set; }
}

public class BulkCancellationResult
{
    public bool Success { get; set; }
    public int CancelledCount { get; set; }
    public int? ScraperConfigurationId { get; set; }
    public string? Message { get; set; }
    public string? Error { get; set; }
}

public class DomCaptureProcessingResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public string? CaptureId { get; set; }
}

public class FixturePipelineProcessingResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public string? PipelineId { get; set; }
}

public class FixtureSeedItemProcessingResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public string? SeedId { get; set; }
}

public class WorkerFailedProcessingResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public string? WorkerId { get; set; }
}

public class ErrorProcessingResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public int RunId { get; set; }
    public int? ScraperId { get; set; }
}
