namespace SailNexus.Models.Scrapers;

/// <summary>
/// Structured error codes for scraper error classification.
/// Shared between .NET backend and Python scraper service.
/// Replaces string-based error matching in ScraperErrorBoundaryService.
/// </summary>
public enum ScraperErrorCode
{
    Unknown = 0,

    // Network errors (100-199)
    NetworkError = 100,
    ConnectionRefused = 101,
    DnsResolutionFailed = 102,

    // Timeout errors (200-299)
    TimeoutError = 200,
    PageLoadTimeout = 201,
    ExtractionTimeout = 202,

    // Bot detection (300-399)
    BotDetection = 300,
    CloudflareBlock = 301,
    CaptchaRequired = 302,

    // Rate limiting (400-499)
    RateLimit = 400,
    Http429 = 401,
    Http403 = 402,

    // Process errors (500-599)
    ProcessCrash = 500,
    BrowserCrash = 501,

    // LLM errors (600-699)
    LlmError = 600,
    LlmTimeout = 601,
    LlmMalformedResponse = 602,

    // Extraction errors (700-799)
    ExtractionError = 700,
    JsonParseError = 701,
    SchemaValidationError = 702,

    // Heartbeat/monitoring (800-899)
    HeartbeatTimeout = 800,
    RunOrphaned = 801
}
