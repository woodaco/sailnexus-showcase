using SailNexus.DTOs.Common;
using SailNexus.Models.Listings;
using System.Text.Json;

namespace SailNexus.DTOs.Boats;

public class AIAnalysisBundle
{
    public BoatConditionAnalysis? FullConditionAnalysis { get; set; }
    public DealQualityScore? FullDealQuality { get; set; }
    public NegotiationStrategy? FullNegotiationStrategy { get; set; }
    public ListingAuthenticityScore? FullAuthenticityCheck { get; set; }
    public DealAnalysisResult? FullDealAnalysis { get; set; }

    public decimal OverallScore { get; set; }
    public string TextSummary { get; set; } = "";
    public List<string> KeyInsights { get; set; } = new();
    public List<string> RedFlags { get; set; } = new();

    public DateTime GeneratedAt { get; set; }

    public static AIAnalysisBundle? FromListing(BoatListing listing)
    {
        var condition = Deserialize<BoatConditionAnalysis>(listing.ConditionAnalysisJson);
        var market = Deserialize<DealAnalysisResult>(listing.MarketAnalysisJson);
        var negotiation = Deserialize<NegotiationStrategy>(listing.NegotiationAnalysisJson);
        var authenticity = Deserialize<ListingAuthenticityScore>(listing.AuthenticityAnalysisJson);

        if (condition == null && market == null && negotiation == null && authenticity == null)
            return null;

        var scores = new List<decimal>(3);
        if (condition != null) scores.Add(condition.ConditionScore);
        if (market != null) scores.Add(market.DealScore);
        if (authenticity != null) scores.Add(authenticity.AuthenticityScore);

        var maxTimestamp = new[]
        {
            listing.ConditionAnalyzedAt,
            listing.MarketAnalyzedAt,
            listing.NegotiationAnalyzedAt,
            listing.AuthenticityAnalyzedAt
        }.Where(t => t.HasValue).Select(t => t!.Value).DefaultIfEmpty(DateTime.UtcNow).Max();

        return new AIAnalysisBundle
        {
            FullConditionAnalysis = condition,
            FullDealAnalysis = market,
            FullNegotiationStrategy = negotiation,
            FullAuthenticityCheck = authenticity,
            OverallScore = scores.Count == 0 ? 0 : Math.Round(scores.Average(), 2),
            GeneratedAt = maxTimestamp
        };
    }

    private static T? Deserialize<T>(string? json) where T : class
    {
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonSerializer.Deserialize<T>(json); }
        catch (JsonException) { return null; }
    }
}
