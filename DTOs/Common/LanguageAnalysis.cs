
namespace SailNexus.DTOs.Common;

public class LanguageAnalysis
{
    public string ProfessionalismLevel { get; set; } = "";

    public string TechnicalAccuracy { get; set; } = "";

    public List<string> CopyPasteIndicators { get; set; } = new();

    public string GrammarQuality { get; set; } = "";

    public string TerminologyAccuracy { get; set; } = "";
}