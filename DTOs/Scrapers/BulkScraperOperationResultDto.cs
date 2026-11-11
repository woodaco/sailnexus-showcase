namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Result of bulk scraper operation
/// </summary>
public class BulkScraperOperationResultDto
{
    public int TotalScrapers { get; set; }
    public int SuccessfulOperations { get; set; }
    public List<BulkOperationFailureDto> FailedOperations { get; set; } = new List<BulkOperationFailureDto>();

    public bool HasFailures => FailedOperations.Any();
    public int FailedCount => FailedOperations.Count;
}