namespace SailNexus.Models.Common;

public class DocumentGap
{
    public string DocumentType { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Description { get; set; } = "";
    public string Recommendation { get; set; } = "";
    public DateTime? ExpectedDate { get; set; }
}
