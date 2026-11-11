namespace SailNexus.DTOs.Boats;

public class SearchSuggestionDto
{
    public string Text { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty; // "make", "model", "location"
    public int Count { get; set; }
}