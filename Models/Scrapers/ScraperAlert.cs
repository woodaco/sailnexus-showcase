using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Scrapers;

/// <summary>
/// Scraper alert configuration
/// </summary>
public class ScraperAlert
{
    public int Id { get; set; }

    public int ScraperConfigurationId { get; set; }

    public ScraperConfiguration ScraperConfiguration { get; set; } = null!;

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = "";

    public ScraperAlertType AlertType { get; set; }

    public string? Condition { get; set; } // JSON condition for complex alerts

    public int ThresholdValue { get; set; } = 0;

    public bool IsActive { get; set; } = true;

    public string NotificationEmails { get; set; } = ""; // Comma-separated emails

    /// <summary>
    /// When set, the alert was dismissed/acknowledged at this time.
    /// The alert will not re-trigger until the condition starts fresh after this timestamp.
    /// </summary>
    public DateTime? LastDismissedAt { get; set; }

    /// <summary>
    /// When set, the alert is silenced (suppressed) until this time.
    /// Used by mass-silence operations to temporarily suppress non-critical alerts.
    /// </summary>
    public DateTime? SnoozedUntil { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string CreatedBy { get; set; } = "";
}
