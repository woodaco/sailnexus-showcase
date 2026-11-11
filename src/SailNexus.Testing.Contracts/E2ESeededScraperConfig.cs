namespace SailNexus.Testing.Contracts;

/// <summary>Projection of a seeded scraper configuration.</summary>
public sealed record E2ESeededScraperConfig(
    int Id,
    string Name,
    string TargetUrl,
    string ScraperType,
    bool IsActive,
    string Status,
    int IntervalMinutes,
    string? Description,
    int SuccessfulRuns,
    int FailedRuns);
