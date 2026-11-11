using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SailNexus.Models.Listings;

namespace SailNexus.Models.Boats;

public class RegistrationRecord
{
    public int Id { get; set; }

    public int BoatId { get; set; }
    public BoatListing? Boat { get; set; }

    [MaxLength(50)]
    public string RegistrationNumber { get; set; } = "";

    [MaxLength(100)]
    public string RegistrationState { get; set; } = "";

    [MaxLength(100)]
    public string RegistrationType { get; set; } = "";

    public DateTime RegistrationDate { get; set; }

    public DateTime ExpirationDate { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal RegistrationFee { get; set; }

    public bool IsActive { get; set; } = true;

    public string? DocumentPath { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string CreatedBy { get; set; } = "";
}
