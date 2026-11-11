using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

public class PriceHistory
{
    public int Id { get; set; }

    public int BoatListingId { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Price { get; set; }

    public DateTime RecordedDate { get; set; }

    // Additional properties for price change tracking
    [NotMapped]
    public decimal NewPrice => Price;

    [NotMapped]
    public decimal OldPrice { get; set; } = 0m;

    [MaxLength(500)]
    public string? Notes { get; set; } // Any changes noted during price update

    // Navigation Properties
    public virtual BoatListing? BoatListing { get; set; }
}
