
namespace SailNexus.DTOs.Common;

public class DescriptionRedFlag
{
    public string FlagType { get; set; } = "";

    public string Description { get; set; } = "";

    public string Severity { get; set; } = "";

    public List<string> Inconsistencies { get; set; } = new();

    public List<string> MissingInformation { get; set; } = new();

    public LanguageAnalysis LanguageAnalysis { get; set; } = new();
}