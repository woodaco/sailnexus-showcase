using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.LocationIntelligence;

/// <summary>
/// Enhanced geographic market intelligence model for location-based recommendations
/// </summary>
[Table("GeographicMarketIntelligence")]
public class GeographicMarketIntelligence
{
    [Key]
    public int Id { get; set; }

    // Geographic Context
    public int? MarinaId { get; set; }
    public int? GeographicRegionId { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(50)]
    public string? State { get; set; }

    [MaxLength(50)]
    public string? Country { get; set; }

    // Demand Analytics
    [Column(TypeName = "decimal(5,2)")]
    public decimal UserDemandScore { get; set; }              // 0-100 based on user interactions

    [Column(TypeName = "decimal(8,2)")]
    public decimal InventoryTurnover { get; set; }            // How fast boats sell in this area

    [Column(TypeName = "decimal(5,2)")]
    public decimal SeasonalDemandVariance { get; set; }       // Seasonal demand pattern strength

    // Market Performance
    [Column(TypeName = "decimal(6,2)")]
    public decimal AverageDaysOnMarket { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal PriceAppreciationRate { get; set; }        // Annual price change %

    [Column(TypeName = "decimal(5,2)")]
    public decimal NegotiationStrength { get; set; }          // Buyer vs seller advantage (0-100)

    // Travel & Logistics
    [Column(TypeName = "decimal(8,2)")]
    public decimal AverageTransportCost { get; set; }         // To major population centers

    [Column(TypeName = "decimal(5,2)")]
    public decimal FlightAccessibility { get; set; }          // Airport proximity score (0-100)

    [MaxLength(500)]
    public string? LogisticsNotes { get; set; }               // Detailed transport notes

    // Risk Factors
    [Column(TypeName = "decimal(5,2)")]
    public decimal WeatherRiskScore { get; set; }             // Hurricane/storm exposure (0-100)

    [Column(TypeName = "decimal(5,2)")]
    public decimal EconomicStability { get; set; }            // Regional economic indicators (0-100)

    [MaxLength(500)]
    public string? InsuranceConsiderations { get; set; }      // Regional insurance notes

    // Market Intelligence Metrics
    [Column(TypeName = "decimal(8,2)")]
    public decimal MedianPrice { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal AveragePrice { get; set; }

    public int ActiveListingsCount { get; set; }

    public int SoldListingsLast6Months { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal MarketVelocity { get; set; }               // Sales per month rate

    // Timestamps
    public DateTime AnalysisDate { get; set; } = DateTime.UtcNow;
    public DateTime NextUpdateDue { get; set; } = DateTime.UtcNow.AddDays(7);
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? LastUpdatedDate { get; set; }

    // Navigation Properties
    [ForeignKey(nameof(MarinaId))]
    public virtual Marina? Marina { get; set; }

    [ForeignKey(nameof(GeographicRegionId))]
    public virtual GeographicRegion? GeographicRegion { get; set; }
}

/// <summary>
/// User location preferences for enhanced personalization
/// </summary>
[Table("UserLocationPreferences")]
public class UserLocationPreferences
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    // Geographic Preferences
    [Column(TypeName = "decimal(10,6)")]
    public decimal? HomeLatitude { get; set; }

    [Column(TypeName = "decimal(10,6)")]
    public decimal? HomeLongitude { get; set; }

    [MaxLength(100)]
    public string? HomeCity { get; set; }

    [MaxLength(50)]
    public string? HomeState { get; set; }

    [MaxLength(50)]
    public string? HomeCountry { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal MaxTravelDistance { get; set; } = 500;     // Miles willing to travel

    [Column(TypeName = "decimal(8,2)")]
    public decimal TravelBudget { get; set; } = 2000;         // Budget for inspection trips

    // Location Type Preferences
    public bool PreferCoastal { get; set; }
    public bool PreferFreshwater { get; set; }
    public bool PreferMajorMarinas { get; set; }
    public bool AvoidHurricaneZones { get; set; }
    public bool PreferNearAirports { get; set; }

    // JSON arrays for flexible lists
    [MaxLength(1000)]
    public string PreferredStates { get; set; } = "[]";       // JSON array

    [MaxLength(1000)]
    public string AvoidStates { get; set; } = "[]";           // JSON array

    [MaxLength(1000)]
    public string PreferredRegions { get; set; } = "[]";      // JSON array

    // Revealed Preferences (from interactions) - calculated and updated by background jobs
    [MaxLength(2000)]
    public string FrequentlyViewedRegions { get; set; } = "[]";   // JSON array

    [MaxLength(2000)]
    public string FavoritedRegions { get; set; } = "[]";          // JSON array

    [Column(TypeName = "decimal(8,2)")]
    public decimal AverageViewDistance { get; set; } = 0;      // Miles from home for viewed boats

    [Column(TypeName = "decimal(8,2)")]
    public decimal AverageFavoriteDistance { get; set; } = 0;  // Distance pattern for favorites

    // Travel preferences
    public bool WillingToFly { get; set; } = true;
    public bool PreferDrivable { get; set; } = true;
    public bool ConsiderShipping { get; set; } = false;

    [Column(TypeName = "decimal(8,2)")]
    public decimal MaxFlightCost { get; set; } = 800;          // Max flight cost for boat inspection

    // Analytics metadata
    public int TotalInteractionsAnalyzed { get; set; } = 0;
    public DateTime? LastPreferenceUpdate { get; set; }
    public DateTime? LastAnalysisDate { get; set; }

    // Timestamps
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? LastUpdatedDate { get; set; }

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }
}

/// <summary>
/// Travel options and cost analysis for boat inspection trips
/// </summary>
[Table("TravelAnalysis")]
public class TravelAnalysis
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    public int BoatListingId { get; set; }

    // Trip Details
    [Column(TypeName = "decimal(10,6)")]
    public decimal FromLatitude { get; set; }

    [Column(TypeName = "decimal(10,6)")]
    public decimal FromLongitude { get; set; }

    [Column(TypeName = "decimal(10,6)")]
    public decimal ToLatitude { get; set; }

    [Column(TypeName = "decimal(10,6)")]
    public decimal ToLongitude { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal Distance { get; set; }                     // Miles

    // Travel Options
    [Column(TypeName = "decimal(8,2)")]
    public decimal? DrivingCost { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal? DrivingTimeHours { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal? FlightCost { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal? FlightTimeHours { get; set; }

    [MaxLength(10)]
    public string? NearestAirport { get; set; }               // IATA code

    [Column(TypeName = "decimal(8,2)")]
    public decimal? AirportDistance { get; set; }             // Miles to nearest airport

    // Boat Transport Options (if purchasing)
    [Column(TypeName = "decimal(8,2)")]
    public decimal? OverlandTransportCost { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal? SeaTransportCost { get; set; }

    // Recommendations
    [MaxLength(20)]
    public string RecommendedTravelMethod { get; set; } = "Driving";  // Driving, Flying, Mixed

    [Column(TypeName = "decimal(8,2)")]
    public decimal RecommendedTotalCost { get; set; }

    [MaxLength(500)]
    public string? TravelNotes { get; set; }

    [MaxLength(500)]
    public string? LogisticsAdvice { get; set; }

    // Analysis metadata
    public DateTime AnalysisDate { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresDate { get; set; } = DateTime.UtcNow.AddDays(30);

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }
}
