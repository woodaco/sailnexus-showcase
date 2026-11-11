namespace SailNexus.Models.Common;

public class DocumentVerificationResult
{
    public bool IsVerified { get; set; }
    public string? VerificationSource { get; set; }
    public DateTime? VerificationDate { get; set; }
    public string? VerificationNotes { get; set; }
    public List<string> Issues { get; set; } = new();
}
