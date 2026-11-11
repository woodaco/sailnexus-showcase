using SailNexus.Models.Auth;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Analytics;

public class SearchAnalytics
{
    public int Id { get; set; }

    [MaxLength(450)]
    public string? UserId { get; set; }

    [Required]
    [MaxLength(1000)]
    public required string SearchQuery { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? FiltersCriteria { get; set; } // JSON

    public int ResultCount { get; set; }

    [Column(TypeName = "decimal(5,4)")]
    public decimal? ClickThroughRate { get; set; }

    public DateTime SearchTimestamp { get; set; } = DateTime.UtcNow;

    public Guid? SessionId { get; set; }

    public int? ResponseTimeMs { get; set; }

    [MaxLength(45)]
    public string? IpAddress { get; set; }

    [MaxLength(500)]
    public string? UserAgent { get; set; }

    [MaxLength(100)]
    public string? Source { get; set; } // Web, Mobile, API

    // Navigation Properties
    // User navigation removed - cross-context relationship (User in IdentityContext)
    public virtual UserSession? Session { get; set; }
}
