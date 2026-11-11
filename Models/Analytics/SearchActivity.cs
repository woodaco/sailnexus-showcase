namespace SailNexus.Models.Analytics;

public class SearchActivity
{
    public int Id { get; set; }
    public string? UserId { get; set; }
    public string SearchQuery { get; set; } = string.Empty;
    public string? SearchFilters { get; set; } // JSON string
    public int ResultCount { get; set; }
    public DateTime SearchDate { get; set; }
    public string? UserAgent { get; set; }
    public string? IpAddress { get; set; }
    public bool IsAuthenticated { get; set; }
    public TimeSpan Duration { get; set; }
    public string SearchType { get; set; } = string.Empty; // Basic, Advanced, Natural Language
}
