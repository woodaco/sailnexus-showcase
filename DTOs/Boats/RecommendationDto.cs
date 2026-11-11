namespace SailNexus.DTOs.Boats;

public class RecommendationDto
{
    // === Identity ===
    public int BoatId { get; set; }
    public string? Title { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }

    // === Pricing ===
    public decimal Price { get; set; }
    public decimal? PricePerFoot { get; set; }

    // === Dimensions ===
    public decimal? LengthOverall { get; set; }
    public decimal? Beam { get; set; }
    public decimal? Draft { get; set; }
    public decimal? Displacement { get; set; }

    // === Location ===
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Country { get; set; }
    public string? Location { get; set; }

    // === Specs ===
    public string? Condition { get; set; }
    public string? HullMaterial { get; set; }
    public string? RigType { get; set; }
    public string? KeelType { get; set; }
    public string? BoatType { get; set; }
    public string? EngineType { get; set; }
    public int? EngineHours { get; set; }

    // === Accommodations ===
    public int? Berths { get; set; }
    public int? Cabins { get; set; }
    public int? Heads { get; set; }

    // === Images ===
    public string? MainImageUrl { get; set; }
    public List<RecommendationImageDto> Images { get; set; } = new();

    // === Scores & Analysis ===
    public decimal RecommendationScore { get; set; }
    public decimal? DealScore { get; set; }
    public decimal? ConditionScore { get; set; }
    public decimal? BlueWaterRating { get; set; }
    public string? MarketPosition { get; set; }

    // === Recommendation Context ===
    public List<string> RecommendationReasons { get; set; } = new();
    public string RecommendationReason { get; set; } = "";

    // === Source ===
    public string? Source { get; set; }
    public string? SourceUrl { get; set; }

    // === Metadata ===
    public int? DaysOnMarket { get; set; }
    public int? ImageCount { get; set; }
}

public class RecommendationImageDto
{
    public string Url { get; set; } = "";
    public string? AltText { get; set; }
    public bool IsPrimary { get; set; }
    public int DisplayOrder { get; set; }
}
