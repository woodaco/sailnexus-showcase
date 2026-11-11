using SailNexus.Infrastructure;
using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Common;

public class BoatDocument
{
    public int Id { get; set; }

    public int BoatId { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    [MaxLength(200)]
    public string Title { get; set; } = "";

    [MaxLength(1000)]
    public string Description { get; set; } = "";

    [MaxLength(50)]
    public string Category { get; set; } = "";

    [MaxLength(255)]
    public string FileName { get; set; } = "";

    [MaxLength(500)]
    public string FilePath { get; set; } = "";

    [MaxLength(100)]
    public string ContentType { get; set; } = "";

    public long FileSize { get; set; }

    public DateTime DocumentDate { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string UploadedBy { get; set; } = "";

    public bool IsPublic { get; set; } = false;

    public string? MetadataJson { get; set; }

    public string? TagsJson { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? RelatedCost { get; set; }

    [MaxLength(200)]
    public string? RelatedVendor { get; set; }

    public DateTime? ExpirationDate { get; set; }

    // Helper properties — tolerant of malformed JSON via SafeJson
    [NotMapped]
    public Dictionary<string, object> Metadata
    {
        get => SafeJson.TryDeserializeOr(MetadataJson, new Dictionary<string, object>());
        set => MetadataJson = SafeJson.Serialize(value);
    }

    [NotMapped]
    public List<string> Tags
    {
        get => SafeJson.TryDeserializeOr(TagsJson, new List<string>());
        set => TagsJson = SafeJson.Serialize(value);
    }

    // Navigation properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    [ForeignKey(nameof(BoatId))]
    public virtual Boat? Boat { get; set; }
}
