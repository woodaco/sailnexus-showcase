
namespace SailNexus.DTOs.Common;

public class PendingVerification
{
    public string VerificationType { get; set; } = "";

    public string Reason { get; set; } = "";

    public string ExpectedCompletion { get; set; } = "";

    public List<string> Dependencies { get; set; } = new();
}