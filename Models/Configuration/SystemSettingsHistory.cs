using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Configuration;

/// <summary>
/// Tracks historical changes to system settings for audit and rollback purposes.
/// </summary>
public class SystemSettingsHistory
{
    public int Id { get; set; }

    /// <summary>
    /// Version number of this configuration snapshot (increments with each change).
    /// </summary>
    public int Version { get; set; }

    /// <summary>
    /// The user ID who made the change (null for system-initiated changes).
    /// </summary>
    [MaxLength(450)]
    public string? ChangedByUserId { get; set; }

    /// <summary>
    /// The username or email of the user who made the change.
    /// </summary>
    [MaxLength(256)]
    public string? ChangedByUserName { get; set; }

    /// <summary>
    /// Type of change: Created, Updated, Reset, Rollback.
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string ChangeType { get; set; } = "Updated";

    /// <summary>
    /// Human-readable description of what changed.
    /// </summary>
    [MaxLength(500)]
    public string? ChangeDescription { get; set; }

    /// <summary>
    /// JSON snapshot of the complete settings at this version.
    /// </summary>
    [Required]
    public string SettingsSnapshot { get; set; } = "{}";

    /// <summary>
    /// JSON diff showing what changed from the previous version.
    /// </summary>
    public string? ChangesDiff { get; set; }

    /// <summary>
    /// IP address of the client that made the change.
    /// </summary>
    [MaxLength(45)]
    public string? IpAddress { get; set; }

    /// <summary>
    /// User agent of the client that made the change.
    /// </summary>
    [MaxLength(500)]
    public string? UserAgent { get; set; }

    /// <summary>
    /// Timestamp when this version was created.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Whether this version is marked as a stable/verified configuration.
    /// </summary>
    public bool IsStable { get; set; }

    /// <summary>
    /// Optional notes about this version.
    /// </summary>
    [MaxLength(1000)]
    public string? Notes { get; set; }

    // Snapshot of each setting field for quick access without deserializing JSON
    [MaxLength(100)]
    public string ApplicationName { get; set; } = "SailNexus";

    [MaxLength(50)]
    public string Environment { get; set; } = "Development";

    [MaxLength(50)]
    public string Timezone { get; set; } = "UTC";

    public int MaxConcurrentScrapers { get; set; } = 5;

    public int DefaultTimeout { get; set; } = 300;

    public int RetryAttempts { get; set; } = 5;

    public bool EnableLogging { get; set; } = true;

    [MaxLength(50)]
    public string LogLevel { get; set; } = "Information";

    [MaxLength(50)]
    public string LoadBalancingStrategy { get; set; } = "RoundRobin";

    public int MinDelayBetweenScrapersSeconds { get; set; } = 30;
}

/// <summary>
/// Enum representing the type of change made to system settings.
/// </summary>
public static class SettingsChangeType
{
    public const string Created = "Created";
    public const string Updated = "Updated";
    public const string Reset = "Reset";
    public const string Rollback = "Rollback";
}
