using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

public class SavedSearch
{
    public int Id { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    [Required]
    [MaxLength(100)]
    public required string Name { get; set; }

    /// <summary>
    /// Type of search: "listings" for boat listings (for sale) or "models" for boat specifications
    /// </summary>
    [MaxLength(20)]
    public string SearchType { get; set; } = "listings";

    // Search Parameters
    [MaxLength(100)]
    public string? Make { get; set; }

    [MaxLength(100)]
    public string? Model { get; set; }

    public int? MinYear { get; set; }

    public int? MaxYear { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? MinPrice { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? MaxPrice { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal? MinLength { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal? MaxLength { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal? MinBeam { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal? MaxBeam { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal? MinDraft { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal? MaxDraft { get; set; }

    [MaxLength(100)]
    public string? Location { get; set; }

    public int? MaxDistanceFromLocation { get; set; } // Miles

    [MaxLength(50)]
    public string? HullMaterial { get; set; }

    [MaxLength(50)]
    public string? HullConfiguration { get; set; }

    [MaxLength(50)]
    public string? EngineType { get; set; }

    public int? MinBerths { get; set; }

    public int? MaxBerths { get; set; }

    public int? MinHeads { get; set; }

    public decimal? MinBluewaterRating { get; set; }

    public bool OnlyBluewaterCapable { get; set; } = false;

    [MaxLength(100)]
    public string? Keywords { get; set; }

    [MaxLength(500)]
    public string? Sources { get; set; } // JSON array of sources to search

    // Notification Settings
    public bool EnableAlerts { get; set; } = true;

    public int AlertFrequency { get; set; } = 24; // Hours

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public DateTime? LastRunDate { get; set; }

    public DateTime? LastExecutedDate { get; set; }

    public int ResultCount { get; set; } = 0;

    public bool IsActive { get; set; } = true;

    // Additional properties required by controllers
    public string? SearchCriteria { get; set; } // JSON serialized search criteria
    public bool NotificationEnabled { get; set; } = true;
    public int? LastResultCount { get; set; }
    public int? NewMatchCount { get; set; }

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }
}
