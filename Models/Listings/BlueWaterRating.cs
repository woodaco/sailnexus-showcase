using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

public class BlueWaterRating
{
    public int Id { get; set; }

    public int BoatListingId { get; set; }

    // Core Bluewater Criteria (0-10 scale)
    public int SeaworthinessScore { get; set; } // Hull strength, stability, build quality

    public int SelfSufficiencyScore { get; set; } // Water/fuel capacity, storage, equipment

    public int HandlingScore { get; set; } // Single-handed capability, sail handling

    public int SafetyScore { get; set; } // Safety equipment, communication, redundancy

    public int ComfortScore { get; set; } // Livability, berths, galley, head

    public int ReliabilityScore { get; set; } // Engine, systems, maintenance history

    // Calculated Overall Score
    [Column(TypeName = "decimal(3,1)")]
    public decimal OverallScore { get; set; }

    // Specific Bluewater Features (Boolean flags)
    public bool HasProtectedCockpit { get; set; }

    public bool HasStormSails { get; set; }

    public bool HasWatermaker { get; set; }

    public bool HasSSBRadio { get; set; }

    public bool HasSolarPanels { get; set; }

    public bool HasWindVane { get; set; }

    public bool HasLiferaft { get; set; }

    public bool HasEPIRB { get; set; }

    public bool HasRadar { get; set; }

    public bool HasGPS { get; set; }

    public bool HasAutopilot { get; set; }

    public bool HasChartplotter { get; set; }

    public bool HasVHFRadio { get; set; }

    public bool HasAIS { get; set; }

    // Capacity Ratings
    public bool MeetsMinimumWaterCapacity { get; set; } // >= 100 gallons for 50ft

    public bool MeetsMinimumFuelCapacity { get; set; } // >= 75 gallons for 50ft

    public bool HasAdequateStorage { get; set; }

    // Construction Quality
    public bool HasSolidGlassHull { get; set; } // No core below waterline

    public bool HasReinforcedBow { get; set; }

    public bool HasSkegRudder { get; set; }

    // Rig and Sail Handling
    public bool HasReefableMainsail { get; set; }

    public bool HasStaysail { get; set; }

    public bool HasFurlingJib { get; set; }

    // Engine and Propulsion
    public bool HasReliableDieselEngine { get; set; }

    public bool HasSparePartsKit { get; set; }

    // Detailed Analysis
    public string? AnalysisNotes { get; set; }

    public string? RecommendedUpgrades { get; set; }

    public string? PotentialConcerns { get; set; }

    public string? UpgradeRecommendations { get; set; }

    // Metadata
    public DateTime RatingDate { get; set; }

    public DateTime LastUpdatedDate { get; set; }

    [MaxLength(50)]
    public string? RatedBy { get; set; } // System, Expert, User

    // Navigation Properties
    public virtual BoatListing? BoatListing { get; set; }
}
