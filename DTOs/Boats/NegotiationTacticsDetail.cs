using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Boats;

public class NegotiationTacticsDetail
{
    public List<TalkingPoint> KeyTalkingPoints { get; set; } = new();

    public List<ConcessionRequest> ConcessionsToRequest { get; set; } = new();

    public List<DealStructureOption> DealStructuring { get; set; } = new();

    public TimelinePressure TimelinePressure { get; set; } = new();

    public string EmotionalApproach { get; set; } = "";

    public InformationStrategy InformationStrategy { get; set; } = new();

    [JsonPropertyName("anchoring")]
    public AnchoringStrategy AnchoringStrategy { get; set; } = new();
}