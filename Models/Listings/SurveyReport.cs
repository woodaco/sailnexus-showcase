using SailNexus.Infrastructure;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

public class SurveyReport
{
    public int Id { get; set; }

    public int BoatId { get; set; }
    public BoatListing? Boat { get; set; }

    public DateTime SurveyDate { get; set; }

    [MaxLength(100)]
    public string SurveyType { get; set; } = "";

    [MaxLength(200)]
    public string SurveyorName { get; set; } = "";

    [MaxLength(200)]
    public string SurveyorCompany { get; set; } = "";

    [MaxLength(100)]
    public string SurveyorLicense { get; set; } = "";

    [Column(TypeName = "decimal(18,2)")]
    public decimal EstimatedValue { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? ReplacementValue { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal OverallCondition { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal HullCondition { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal EngineCondition { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal ElectricalCondition { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal PlumbingCondition { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal SailsRiggingCondition { get; set; }

    public string? SummaryFindings { get; set; }

    public string? RecommendationsJson { get; set; }

    public string? DeficienciesJson { get; set; }

    [MaxLength(500)]
    public string? ReportFilePath { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string CreatedBy { get; set; } = "";

    // Helper properties — tolerant of malformed JSON via SafeJson
    [NotMapped]
    public List<string> Recommendations
    {
        get => SafeJson.TryDeserializeOr(RecommendationsJson, new List<string>());
        set => RecommendationsJson = SafeJson.Serialize(value);
    }

    [NotMapped]
    public List<string> Deficiencies
    {
        get => SafeJson.TryDeserializeOr(DeficienciesJson, new List<string>());
        set => DeficienciesJson = SafeJson.Serialize(value);
    }
}
