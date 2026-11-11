
namespace SailNexus.DTOs.Common;

public class ContactRedFlag
{
    public string FlagType { get; set; } = "";

    public string Description { get; set; } = "";

    public string Severity { get; set; } = "";

    public List<string> CommunicationIssues { get; set; } = new();

    public List<string> ResponsePatterns { get; set; } = new();

    public List<string> VerificationChallenges { get; set; } = new();
}