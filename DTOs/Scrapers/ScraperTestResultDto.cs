namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Result of a "test URL" probe against a configured scraper. Shape mirrors
/// the frontend `ScraperTestResult` interface in
/// frontend/src/lib/types/scraper.ts — keep the two in sync.
/// Backed by <see cref="SailNexus.Services.Scrapers.ScraperHealthCheckResult"/>,
/// which fetches through the canonical anti-bot stack
/// (direct → FlareSolverr → proxy) rather than raw HTTP.
/// </summary>
public class ScraperTestResultDto
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public double ResponseTime { get; set; }
    public int? StatusCode { get; set; }
    public bool DetectedAntiBot { get; set; }
    public bool CloudflareDetected { get; set; }
    public string? Error { get; set; }
}
