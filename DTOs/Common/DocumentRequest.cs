
namespace SailNexus.DTOs.Common;

public class DocumentRequest
{
    public string Document { get; set; } = "";

    public string Purpose { get; set; } = "";

    public string VerificationMethod { get; set; } = "";

    public string Urgency { get; set; } = "";

    public List<string> AlternativeDocuments { get; set; } = new();
}