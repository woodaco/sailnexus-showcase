namespace SailNexus.Models.Enums;

/// <summary>
/// Error code constants returned by scraper operations.
/// </summary>
public static class ScraperErrorCodes
{
    public const string RunNotFound = "Run not found";
    public const string RunNotCancellable = "Run is not in a cancellable state";
}
