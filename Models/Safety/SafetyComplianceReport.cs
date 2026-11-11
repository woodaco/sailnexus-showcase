using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Safety;

public class SafetyComplianceReport
{
    public int Id { get; set; }

    public int BoatId { get; set; }

    public DateTime InspectionDate { get; set; }

    [MaxLength(200)]
    public string InspectorName { get; set; } = "";

    [MaxLength(200)]
    public string InspectionAgency { get; set; } = "";

    public bool PassedInspection { get; set; }

    public List<SafetyCertificate> Certificates { get; set; } = new();

    public List<string> Deficiencies { get; set; } = new();

    public DateTime? NextInspectionDue { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
