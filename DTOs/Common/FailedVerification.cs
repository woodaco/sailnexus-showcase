
namespace SailNexus.DTOs.Common;

public class FailedVerification
{
    public string VerificationType { get; set; } = "";

    public string Reason { get; set; } = "";

    public string Impact { get; set; } = "";

    public List<string> Alternatives { get; set; } = new();
}