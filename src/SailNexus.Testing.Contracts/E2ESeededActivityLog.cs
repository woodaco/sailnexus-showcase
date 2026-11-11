namespace SailNexus.Testing.Contracts;

/// <summary>Projection of a single scraper-activity-log line.</summary>
public sealed record E2ESeededActivityLog(
    int Id,
    int ScraperRunId,
    int ScraperConfigurationId,
    string Level,
    string Message,
    DateTime LoggedAt,
    string? Phase,
    string? CurrentUrl);
