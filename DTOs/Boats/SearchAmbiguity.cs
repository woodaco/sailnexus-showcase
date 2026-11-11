using SailNexus.DTOs.Common;

namespace SailNexus.DTOs.Boats;

public class SearchAmbiguity
{
    public string Term { get; set; } = "";

    public List<PossibleMeaning> PossibleMeanings { get; set; } = new();

    public string ClarificationQuestion { get; set; } = "";

    public string Context { get; set; } = "";

    public string DefaultInterpretation { get; set; } = "";
}