namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Crawl metadata from Crawl4AI - this is just a Dictionary in actual Crawl4AI
/// Contains page-level metadata like title, description, OG data, etc.
/// </summary>
public class CrawlMetadataDto : Dictionary<string, object>
{
    // Crawl4AI metadata is a flexible dict, so we inherit from Dictionary
    // Common fields that may be present:
    // - title: Page title
    // - description: Meta description
    // - author: Page author
    // - og:* properties: Open Graph metadata
    // - twitter:* properties: Twitter Card metadata
}