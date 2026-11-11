namespace SailNexus.DTOs.Configuration;

/// <summary>
/// DTO for system settings history entry.
/// </summary>
public class SystemSettingsHistoryDto
{
    public int Id { get; set; }
    public int Version { get; set; }
    public string? ChangedByUserId { get; set; }
    public string? ChangedByUserName { get; set; }
    public string ChangeType { get; set; } = "Updated";
    public string? ChangeDescription { get; set; }
    public string SettingsSnapshot { get; set; } = "{}";
    public string? ChangesDiff { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsStable { get; set; }
    public string? Notes { get; set; }

    // Snapshot fields for quick display
    public string ApplicationName { get; set; } = "";
    public string Environment { get; set; } = "";
    public string Timezone { get; set; } = "";
    public int MaxConcurrentScrapers { get; set; }
    public int DefaultTimeout { get; set; }
    public int RetryAttempts { get; set; }
    public bool EnableLogging { get; set; }
    public string LogLevel { get; set; } = "";
    public string LoadBalancingStrategy { get; set; } = "";
    public int MinDelayBetweenScrapersSeconds { get; set; }
}

public class SystemSettingsHistoryPagedResponse
{
    public List<SystemSettingsHistoryDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public int? CurrentVersion { get; set; }
    public int? LatestStableVersion { get; set; }
}

/// <summary>
/// Request to rollback to a specific version.
/// </summary>
public class RollbackSystemSettingsRequest
{
    /// <summary>
    /// The version number to rollback to.
    /// </summary>
    public int Version { get; set; }

    /// <summary>
    /// Optional reason for the rollback.
    /// </summary>
    public string? Reason { get; set; }
}

public class MarkVersionStableRequest
{
    /// <summary>
    /// The history entry ID to mark as stable.
    /// </summary>
    public int HistoryId { get; set; }

    /// <summary>
    /// Whether to mark as stable (true) or unstable (false).
    /// </summary>
    public bool IsStable { get; set; }

    /// <summary>
    /// Optional notes about why this version is being marked.
    /// </summary>
    public string? Notes { get; set; }
}

/// <summary>
/// Response containing version comparison details.
/// </summary>
public class VersionComparisonDto
{
    public SystemSettingsHistoryDto OldVersion { get; set; } = null!;
    public SystemSettingsHistoryDto NewVersion { get; set; } = null!;
    public List<SettingChangeSummary> Changes { get; set; } = new();
}

/// <summary>
/// Summary of a single setting change.
/// </summary>
public class SettingChangeSummary
{
    public string FieldName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string ChangeType { get; set; } = "Modified"; // Added, Removed, Modified
}
