namespace SailNexus.DTOs.Boats;

public class BoatListingSearchRequest
{
    public string? Query { get; set; }

    // Price filters
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }

    // Length filters
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }

    // Year filters
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }

    // Make/Model filters
    public List<string>? Makes { get; set; }
    public string? Model { get; set; }

    // Location filters
    public string? Country { get; set; }
    public string? State { get; set; }
    public string? City { get; set; }

    // Construction filters
    public List<string>? HullMaterials { get; set; }
    public List<string>? RigTypes { get; set; }

    // Features filters
    public List<string>? Features { get; set; }

    // BlueWater rating filters
    public decimal? MinBlueWaterRating { get; set; }
    public bool? BluewaterOnly { get; set; }

    // Geographic filters - point-based radius search
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public int? MaxDistance { get; set; } // Distance in miles/km

    // Geographic filters - bounding box for viewport/map filtering
    public double? NorthLat { get; set; }
    public double? SouthLat { get; set; }
    public double? EastLon { get; set; }
    public double? WestLon { get; set; }

    // Sources and sorting
    public List<string>? Sources { get; set; }
    public string? SortBy { get; set; } = "updated";
    public string? SortDirection { get; set; } = "desc";

    // Pagination
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;

    // Additional filters
    public bool? HasImages { get; set; }
    public bool? RecentlyReduced { get; set; }
    public int? DaysOnMarket { get; set; }

    // Engine filters
    public int? MinEngineHours { get; set; }
    public int? MaxEngineHours { get; set; }
    public int? MinEngineHP { get; set; }
    public int? MaxEngineHP { get; set; }

    // Accommodation filters
    public int? MinBerths { get; set; }
    public int? MinCabins { get; set; }
    public int? MinHeads { get; set; }

    // Seller filters
    public List<string>? SellerTypes { get; set; }

    // Keel Type filters
    public List<string>? KeelTypes { get; set; }

    // Fuel Type filters
    public List<string>? FuelTypes { get; set; }

    // Advanced specifications filters
    public decimal? MinDisplacement { get; set; }
    public decimal? MaxDisplacement { get; set; }
    public decimal? MinDraft { get; set; }
    public decimal? MaxDraft { get; set; }
    public decimal? MinBeam { get; set; }
    public decimal? MaxBeam { get; set; }

    // Capacity filters
    public decimal? MinFuelCapacity { get; set; }
    public decimal? MaxFuelCapacity { get; set; }
    public decimal? MinWaterCapacity { get; set; }
    public decimal? MaxWaterCapacity { get; set; }

    // Designer/Builder filters
    public List<string>? Designers { get; set; }
    public List<string>? Builders { get; set; }

    // Category filter
    public List<string>? Categories { get; set; }

    // Condition filters
    public List<string>? Conditions { get; set; }

    // Deal/Value filters
    public bool? DealsOnly { get; set; }
    public decimal? MinDealScore { get; set; }

    // Comfort filters
    public decimal? MinComfortRating { get; set; }
    public decimal? MaxComfortRating { get; set; }

    // BlueWater detailed score filters
    public decimal? MinSeaworthinessScore { get; set; }
    public decimal? MinSelfSufficiencyScore { get; set; }
    public decimal? MinHandlingScore { get; set; }
    public decimal? MinSafetyScore { get; set; }

    // BlueWater equipment filters
    public bool? HasWatermaker { get; set; }
    public bool? HasSSBRadio { get; set; }
    public bool? HasSolarPanels { get; set; }
    public bool? HasWindVane { get; set; }
    public bool? HasLiferaft { get; set; }
    public bool? HasEPIRB { get; set; }
    public bool? HasRadar { get; set; }
    public bool? HasAIS { get; set; }
    public bool? HasAutopilot { get; set; }

    // Technical analysis filters
    public decimal? MinHullSpeed { get; set; }
    public decimal? MaxHullSpeed { get; set; }
    public decimal? MinCapsizeScreening { get; set; }
    public decimal? MaxCapsizeScreening { get; set; }
    public decimal? MinDisplacementLengthRatio { get; set; }
    public decimal? MaxDisplacementLengthRatio { get; set; }
}
