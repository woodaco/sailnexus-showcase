using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

public class ListingMetrics
{
    public int Id { get; set; }

    [Required]
    public int BoatListingId { get; set; }

    public int ViewCount { get; set; } = 0;

    public int FavoriteCount { get; set; } = 0;

    public int ShareCount { get; set; } = 0;

    public int ContactBrokerCount { get; set; } = 0;

    public int ImageViewCount { get; set; } = 0;

    public int ComparisonCount { get; set; } = 0;

    public DateTime? LastViewedAt { get; set; }

    public TimeSpan? AverageTimeOnListing { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? ConversionScore { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? EngagementScore { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;

    // Weekly/Monthly aggregates
    public int WeeklyViews { get; set; } = 0;
    public int MonthlyViews { get; set; } = 0;

    // Navigation Properties
    public virtual BoatListing? BoatListing { get; set; }
}
