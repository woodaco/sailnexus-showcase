using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Analytics;

public class AuditLog
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Action { get; set; } = "";

    [Required]
    [MaxLength(50)]
    public string EntityType { get; set; } = "";

    public int? EntityId { get; set; }

    [MaxLength(450)] // Standard ASP.NET Identity user ID length
    public string? UserId { get; set; }

    [MaxLength(256)]
    public string? UserEmail { get; set; }

    public DateTime Timestamp { get; set; }

    [MaxLength(45)] // IPv6 max length
    public string? IpAddress { get; set; }

    [MaxLength(500)]
    public string? UserAgent { get; set; }

    public string? Details { get; set; }

    public string? OldValues { get; set; }

    public string? NewValues { get; set; }

    [MaxLength(20)]
    public string Severity { get; set; } = "LOW";
}
