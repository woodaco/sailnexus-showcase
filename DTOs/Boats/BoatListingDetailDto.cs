namespace SailNexus.DTOs.Boats;

public class BoatListingDetailDto : BoatListingDto
{
    // Detail-only fields. Everything else is inherited from BoatListingDto —
    // the prior 24 `new`-shadowed properties were dual-storage redeclarations
    // with identical types, causing System.Text.Json to silently emit only
    // the derived value and leaving the base property as a permanent null.
    // Removed so the mapper writes the canonical base property and the wire
    // shape stays single-source.

    public int? EngineHP { get; set; }
    public DateTime FirstSeenDate { get; set; }
    public DateTime LastSeenDate { get; set; }
    public List<PriceHistoryDto> PriceHistory { get; set; } = new();
    public DealAnalysisResult? DealAnalysis { get; set; }
}