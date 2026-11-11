namespace SailNexus.Models.Enums;

/// <summary>
/// Service name constants used as dictionary keys and identifiers.
/// These are hyphenated strings that cannot be enum values.
/// </summary>
public static class ServiceNames
{
    public const string PythonScraper = "python-scraper";
    public const string LocalLlm = "local-llm";
    public const string Qdrant = "qdrant";
    public const string Redis = "redis";
    public const string FlareSolverr = "flaresolverr";
    public const string SqlServer = "sql-server";
}
