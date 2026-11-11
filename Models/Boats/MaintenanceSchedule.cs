using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SailNexus.Infrastructure;
using SailNexus.Models.Listings;

namespace SailNexus.Models.Boats;

public class MaintenanceSchedule
{
    public int Id { get; set; }

    public int BoatId { get; set; }
    public BoatListing? Boat { get; set; }

    [MaxLength(200)]
    public string ItemName { get; set; } = "";

    [MaxLength(100)]
    public string Category { get; set; } = "";

    public string Description { get; set; } = "";

    public int? IntervalHours { get; set; }

    public int? IntervalMonths { get; set; }

    public DateTime? LastPerformed { get; set; }

    public DateTime? NextDue { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? EstimatedCost { get; set; }

    [MaxLength(100)]
    public string Priority { get; set; } = "Medium";

    public bool IsActive { get; set; } = true;

    public bool IsOverdue { get; set; } = false;

    public string? NotesJson { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Helper property — tolerant of malformed JSON via SafeJson
    [NotMapped]
    public List<string> Notes
    {
        get => SafeJson.TryDeserializeOr(NotesJson, new List<string>());
        set => NotesJson = SafeJson.Serialize(value);
    }
}
