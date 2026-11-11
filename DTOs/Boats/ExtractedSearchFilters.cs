using SailNexus.DTOs.Common;

namespace SailNexus.DTOs.Boats;

public class ExtractedSearchFilters
{
    public decimal? MinPrice { get; set; }

    public decimal? MaxPrice { get; set; }

    public decimal? MinLength { get; set; }

    public decimal? MaxLength { get; set; }

    public int? MinYear { get; set; }

    public int? MaxYear { get; set; }

    public List<string> Makes { get; set; } = new();

    public List<string> BoatTypes { get; set; } = new();

    public List<LocationFilter> Locations { get; set; } = new();

    public List<FeatureFilter> Features { get; set; } = new();

    public string IntendedUse { get; set; } = "";

    public string ExperienceLevel { get; set; } = "";

    public List<string> HullMaterials { get; set; } = new();

    public List<string> RigTypes { get; set; } = new();

    public List<string> KeelTypes { get; set; } = new();

    public BerthsFilter? Berths { get; set; }

    public List<string> Condition { get; set; } = new();

    public List<SpecialRequirement> SpecialRequirements { get; set; } = new();

    public BudgetFlexibility BudgetFlexibility { get; set; } = new();
}