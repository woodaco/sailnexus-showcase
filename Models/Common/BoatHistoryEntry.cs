using SailNexus.Infrastructure;
using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Common;

public class BoatHistoryEntry
{
    public int Id { get; set; }

    public int BoatId { get; set; }

    public virtual Boat? Boat { get; set; }

    public DateTime EventDate { get; set; }

    [MaxLength(100)]
    public string EventType { get; set; } = "";

    [MaxLength(500)]
    public string Title { get; set; } = "";

    public string Description { get; set; } = "";

    [MaxLength(200)]
    public string? Source { get; set; }

    [MaxLength(200)]
    public string? Location { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? Cost { get; set; }

    [MaxLength(200)]
    public string? Vendor { get; set; }

    public string? DocumentsJson { get; set; }

    public bool IsVerified { get; set; } = false;

    [MaxLength(450)]
    public string? VerifiedBy { get; set; }

    public DateTime? VerifiedDate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string CreatedBy { get; set; } = "";

    // Helper property — tolerant of malformed JSON via SafeJson
    [NotMapped]
    public List<string> Documents
    {
        get => SafeJson.TryDeserializeOr(DocumentsJson, new List<string>());
        set => DocumentsJson = SafeJson.Serialize(value);
    }
}
