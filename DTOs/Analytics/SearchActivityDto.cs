namespace SailNexus.DTOs.Analytics;

public class SearchActivityDto
{
    public int Id { get; set; }
    public string? UserId { get; set; }
    public string SearchName { get; set; } = "";
    public int ResultCount { get; set; }
    public DateTime Date { get; set; }
    public string Type { get; set; } = "";
    public string? SearchType { get; set; }
    public string? SearchQuery { get; set; }
    public DateTime? CreatedAt { get; set; }
}