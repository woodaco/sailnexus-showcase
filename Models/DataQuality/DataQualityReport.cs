namespace SailNexus.Models.DataQuality;

public class DataQualityReport
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    public string ListingTitle { get; set; } = "";
    public string Source { get; set; } = "";
    public DateTime ValidationDate { get; set; }
    public List<string> Issues { get; set; } = new();
    public List<string> Suggestions { get; set; } = new();
    public int QualityScore { get; set; }
    public bool PassesValidation { get; set; }
    public List<DataQualityIssue> DetailedIssues { get; set; } = new();
}
