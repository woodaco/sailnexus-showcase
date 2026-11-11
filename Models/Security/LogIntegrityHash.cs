using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Security;

/// <summary>
/// Stores cryptographic hash chain for log integrity verification.
/// Each entry contains a hash of the log entry combined with the previous hash,
/// creating a tamper-evident chain similar to blockchain concepts.
/// </summary>
public class LogIntegrityHash
{
    public int Id { get; set; }

    /// <summary>
    /// Sequence number for ordering entries in the chain
    /// </summary>
    public long SequenceNumber { get; set; }

    /// <summary>
    /// Reference to the AuditLog entry this hash protects
    /// </summary>
    public int? AuditLogId { get; set; }

    /// <summary>
    /// The type of log entry being protected
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string LogType { get; set; } = "AuditLog";

    /// <summary>
    /// SHA-256 hash of the log entry content
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string ContentHash { get; set; } = "";

    /// <summary>
    /// Hash of the previous entry in the chain (empty for first entry)
    /// </summary>
    [MaxLength(64)]
    public string PreviousHash { get; set; } = "";

    /// <summary>
    /// Combined hash: SHA-256(ContentHash + PreviousHash + SequenceNumber + Timestamp)
    /// This is the chain link that makes tampering detectable
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string ChainHash { get; set; } = "";

    /// <summary>
    /// Timestamp when this hash entry was created
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Indicates if this entry has been verified during integrity checks
    /// </summary>
    public bool IsVerified { get; set; }

    /// <summary>
    /// Last time this entry was verified
    /// </summary>
    public DateTime? LastVerifiedAt { get; set; }

    /// <summary>
    /// Number of times this entry has been verified
    /// </summary>
    public int VerificationCount { get; set; }

    /// <summary>
    /// If verification failed, stores the error details
    /// </summary>
    [MaxLength(500)]
    public string? VerificationError { get; set; }
}

/// <summary>
/// Represents a verification report for log integrity
/// </summary>
public class LogIntegrityVerificationResult
{
    public DateTime VerificationStartTime { get; set; }
    public DateTime VerificationEndTime { get; set; }
    public DateTime? RangeStartDate { get; set; }
    public DateTime? RangeEndDate { get; set; }
    public long TotalEntriesVerified { get; set; }
    public long ValidEntries { get; set; }
    public long InvalidEntries { get; set; }
    public long MissingEntries { get; set; }
    public bool IsIntegrityValid { get; set; }
    public List<LogIntegrityIssue> Issues { get; set; } = new();
    public string Summary { get; set; } = "";
}

/// <summary>
/// Details about a specific integrity issue found during verification
/// </summary>
public class LogIntegrityIssue
{
    public long SequenceNumber { get; set; }
    public int? AuditLogId { get; set; }
    public string IssueType { get; set; } = "";
    public string Description { get; set; } = "";
    public string ExpectedHash { get; set; } = "";
    public string ActualHash { get; set; } = "";
    public DateTime DetectedAt { get; set; }
    public LogIntegrityIssueSeverity Severity { get; set; }
}

/// <summary>
/// Severity levels for integrity issues
/// </summary>
public enum LogIntegrityIssueSeverity
{
    /// <summary>
    /// Minor issue, possibly due to system restart or maintenance
    /// </summary>
    Low,

    /// <summary>
    /// Potential issue that should be investigated
    /// </summary>
    Medium,

    /// <summary>
    /// Serious integrity violation, possible tampering
    /// </summary>
    High,

    /// <summary>
    /// Critical breach, chain completely broken
    /// </summary>
    Critical
}
