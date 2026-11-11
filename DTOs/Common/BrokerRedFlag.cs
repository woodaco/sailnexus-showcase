
namespace SailNexus.DTOs.Common;

public class BrokerRedFlag
{
    public string FlagType { get; set; } = "";

    public string Description { get; set; } = "";

    public string Severity { get; set; } = "";

    public List<string> CredibilityIssues { get; set; } = new();

    public string LicenseStatus { get; set; } = "";

    public string MarketPresence { get; set; } = "";
}