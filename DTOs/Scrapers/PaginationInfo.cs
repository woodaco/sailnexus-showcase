namespace SailNexus.DTOs.Scrapers;

public class PaginationInfo
{
    public bool HasPagination { get; set; }
    public string NextButtonSelector { get; set; } = string.Empty;
    public string NextSelector { get; set; } = string.Empty;
    public string PrevSelector { get; set; } = string.Empty;
    public string PageNumbersSelector { get; set; } = string.Empty;
    public string PageUrlPattern { get; set; } = string.Empty;
    public string TotalPagesSelector { get; set; } = string.Empty;
    public PaginationType Type { get; set; } = PaginationType.None;
}