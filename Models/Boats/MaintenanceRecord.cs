using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SailNexus.Infrastructure;
using SailNexus.Models.Listings;

namespace SailNexus.Models.Boats;

public class MaintenanceRecord
{
    public int Id { get; set; }

    public int BoatId { get; set; }
    public BoatListing? Boat { get; set; }

    public DateTime MaintenanceDate { get; set; }

    [MaxLength(100)]
    public string MaintenanceType { get; set; } = "";

    [MaxLength(500)]
    public string Title { get; set; } = "";

    public string Description { get; set; } = "";

    [MaxLength(200)]
    public string? ServiceProvider { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Cost { get; set; }

    public int? HoursWorked { get; set; }

    public string? PartsUsedJson { get; set; }

    public string? WarrantyInfo { get; set; }

    public DateTime? NextServiceDue { get; set; }

    public int? ServiceIntervalHours { get; set; }

    public int? ServiceIntervalMonths { get; set; }

    public string? DocumentsJson { get; set; }

    public bool IsScheduledMaintenance { get; set; } = false;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string CreatedBy { get; set; } = "";

    // Helper properties — tolerant of malformed JSON via SafeJson
    [NotMapped]
    public List<string> PartsUsed
    {
        get => SafeJson.TryDeserializeOr(PartsUsedJson, new List<string>());
        set => PartsUsedJson = SafeJson.Serialize(value);
    }

    [NotMapped]
    public List<string> Documents
    {
        get => SafeJson.TryDeserializeOr(DocumentsJson, new List<string>());
        set => DocumentsJson = SafeJson.Serialize(value);
    }
}
