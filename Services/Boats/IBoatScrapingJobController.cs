namespace SailNexus.Services.Boats;

/// <summary>
/// Narrow service for inspecting and cancelling active boat-scraping jobs on
/// the Python worker side. Extracted from the former IBoatScrapingService god
/// interface in T-0688.
/// </summary>
public interface IBoatScrapingJobController
{
    /// <summary>
    /// Get the current progress / status of a scraping job by run ID. Returns
    /// an "Unknown" status if the job is no longer in the Python service's
    /// active-runs list (it may have completed, failed, or never started).
    /// </summary>
    Task<ScrapingJobProgressDto> GetScrapingJobProgressDtoAsync(int jobId);

    /// <summary>
    /// Cancel a running scraping job by stopping its Python worker session.
    /// Returns false if the job is no longer active or has no scraper-id
    /// attached.
    /// </summary>
    Task<bool> CancelScrapingJobAsync(int jobId);
}
