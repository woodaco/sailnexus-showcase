namespace SailNexus.DTOs.Scrapers;

public class PaginationConfig
{
    public bool Enabled { get; set; } = false;
    public bool HasPagination { get; set; } = false;
    public PaginationType Type { get; set; } = PaginationType.None;
    public string NextSelector { get; set; } = string.Empty;
    public string PrevSelector { get; set; } = string.Empty;
    public string PageNumbersSelector { get; set; } = string.Empty;
    public string PageUrlPattern { get; set; } = string.Empty;
    public int MaxPages { get; set; } = 50;
    public int DelayBetweenPages { get; set; } = 2000;
    public int WaitBetweenPages { get; set; } = 2000;
    public string LoadMoreSelector { get; set; } = string.Empty;
}