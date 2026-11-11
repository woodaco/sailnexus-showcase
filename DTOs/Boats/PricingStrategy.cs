
namespace SailNexus.DTOs.Boats;

public class PricingStrategy
{
    public decimal InitialOfferRatio { get; set; }

    public List<ConcessionStep> ConcessionPlan { get; set; } = new();

    public List<string> PriceJustification { get; set; } = new();

    public List<ValueProposition> AlternativeValuePropositions { get; set; } = new();
}