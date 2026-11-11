namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Types of bulk operations supported
/// </summary>
public enum BulkScraperOperation
{
    Start,
    Stop,
    Enable,
    Disable,
    Delete,
    Restart
}