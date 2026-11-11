namespace SailNexus.Models.Scrapers;

public enum ScraperRunStatus
{
    /// <summary>Run is actively executing</summary>
    Running,

    /// <summary>Run completed normally with results</summary>
    Completed,

    /// <summary>Run completed successfully (alias for Completed)</summary>
    Success,

    /// <summary>Run failed with errors</summary>
    Failed,

    /// <summary>User requested cancellation - Python should stop ASAP</summary>
    Cancelling,

    /// <summary>Run was fully cancelled and stopped</summary>
    Cancelled
}
