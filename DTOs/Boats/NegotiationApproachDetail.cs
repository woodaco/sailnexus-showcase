
namespace SailNexus.DTOs.Boats;

public class NegotiationApproachDetail
{
    public string ApproachType { get; set; } = "";

    public decimal WalkAwayPrice { get; set; }

    public decimal OpeningOffer { get; set; }

    public string TimeStrategy { get; set; } = "";

    public string NegotiationStyle { get; set; } = "";

    public PricingStrategy PricingStrategy { get; set; } = new();

    public string RelationshipApproach { get; set; } = "";
}