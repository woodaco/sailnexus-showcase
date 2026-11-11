namespace SailNexus.DTOs.Boats;

public class SavedSearchResults
{
    public int SearchId { get; set; }
    public string SearchName { get; set; } = "";
    public List<SearchResultDto> Results { get; set; } = new();
    public int TotalResults { get; set; }
    public int PreviousResultCount { get; set; }
    public int NewListings { get; set; }
    public DateTime RunDate { get; set; }
}