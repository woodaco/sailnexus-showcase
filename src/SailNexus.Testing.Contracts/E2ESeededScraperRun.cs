namespace SailNexus.Testing.Contracts;

/// <summary>Projection of a seeded scraper run record.</summary>
public sealed record E2ESeededScraperRun(
    int Id,
    int ScraperConfigurationId,
    string Status,
    DateTime StartedAt,
    DateTime? CompletedAt,
    int ListingsFound,
    int ListingsCreated,
    int ListingsUpdated,
    string? ErrorMessage,
    IReadOnlyList<string> Errors);
