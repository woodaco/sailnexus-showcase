namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Media item (image, video, audio) with Crawl4AI scoring and metadata
/// </summary>
public class MediaItemDto
{
    public string Src { get; set; } = ""; // Media URL - matches Crawl4AI 'src' field exactly
    public string? Alt { get; set; }
    public string? Title { get; set; }
    public string? Desc { get; set; } // Description from surrounding text
    public string? Description { get; set; } // Alternative description field
    public float? Score { get; set; } // Crawl4AI relevance score
    public int? GroupId { get; set; }
    public string? Format { get; set; } // File format (jpg, png, mp4, etc.)
    public int? Width { get; set; }
    public int? Height { get; set; }
    public long? Size { get; set; } // File size in bytes
    public string Type { get; set; } = ""; // Media type (image, video, audio)
}