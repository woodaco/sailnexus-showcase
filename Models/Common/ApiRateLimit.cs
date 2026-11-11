using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Common;

public class ApiRateLimit
{
    public int Id { get; set; }

    [MaxLength(450)]
    public string? UserId { get; set; }

    [MaxLength(45)]
    public string? IpAddress { get; set; }

    [Required]
    [MaxLength(200)]
    public required string Endpoint { get; set; }

    public int RequestCount { get; set; } = 1;

    public DateTime WindowStart { get; set; } = DateTime.UtcNow;

    public DateTime WindowEnd { get; set; }

    public bool IsBlocked { get; set; } = false;

    public DateTime? BlockedUntil { get; set; }

    [MaxLength(500)]
    public string? BlockReason { get; set; }

    [MaxLength(50)]
    public string? RateLimitType { get; set; } // Per User, Per IP, Per Endpoint

    public int? LimitThreshold { get; set; }

    // Navigation Properties
    // User navigation removed - cross-context relationship (User in IdentityContext)
}
