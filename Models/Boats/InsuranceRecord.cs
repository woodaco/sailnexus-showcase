using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SailNexus.Infrastructure;
using SailNexus.Models.Listings;

namespace SailNexus.Models.Boats;

public class InsuranceRecord
{
    public int Id { get; set; }

    public int BoatId { get; set; }
    public BoatListing? Boat { get; set; }

    [MaxLength(200)]
    public string InsuranceCompany { get; set; } = "";

    [MaxLength(100)]
    public string PolicyNumber { get; set; } = "";

    [MaxLength(100)]
    public string PolicyType { get; set; } = "";

    [Column(TypeName = "decimal(18,2)")]
    public decimal CoverageAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal AnnualPremium { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Deductible { get; set; }

    public DateTime PolicyStartDate { get; set; }

    public DateTime PolicyEndDate { get; set; }

    public string? CoverageDetailsJson { get; set; }

    [MaxLength(200)]
    public string? AgentName { get; set; }

    [MaxLength(100)]
    public string? AgentPhone { get; set; }

    [MaxLength(200)]
    public string? AgentEmail { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string CreatedBy { get; set; } = "";

    // Helper property — tolerant of malformed JSON via SafeJson
    [NotMapped]
    public Dictionary<string, object> CoverageDetails
    {
        get => SafeJson.TryDeserializeOr(CoverageDetailsJson, new Dictionary<string, object>());
        set => CoverageDetailsJson = SafeJson.Serialize(value);
    }
}
