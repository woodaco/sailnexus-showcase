using SailNexus.Models.Analytics;
using SailNexus.Models.Security;

namespace SailNexus.Infrastructure;

/// <summary>
/// Service for maintaining tamper-evident log integrity using cryptographic hash chains.
/// Implements a blockchain-like structure where each log entry is linked to the previous
/// via cryptographic hashes, making any tampering detectable.
/// </summary>
public interface ILogIntegrityService
{
    /// <summary>
    /// Creates an integrity hash for a log entry and adds it to the hash chain.
    /// </summary>
    /// <param name="logEntry">The audit log entry to protect</param>
    /// <returns>The created hash chain entry</returns>
    Task<LogIntegrityHash> CreateIntegrityHashAsync(AuditLog logEntry);

    /// <summary>
    /// Creates an integrity hash for any audit log entry using its ID, type, and serialized content.
    /// This overload supports integration with different audit log types (e.g., AdminAudit).
    /// </summary>
    /// <param name="auditLogId">The ID of the audit log entry</param>
    /// <param name="logType">The type of log (e.g., "AuditLog", "AdminAudit")</param>
    /// <param name="contentToHash">The serialized content to hash</param>
    /// <returns>The created hash chain entry</returns>
    Task<LogIntegrityHash> CreateIntegrityHashAsync(int auditLogId, string logType, string contentToHash);

    /// <summary>
    /// Verifies the integrity of the hash chain within a date range.
    /// </summary>
    /// <param name="startDate">Start of the verification range</param>
    /// <param name="endDate">End of the verification range</param>
    /// <returns>Verification result with details of any issues found</returns>
    Task<LogIntegrityVerificationResult> VerifyLogIntegrityAsync(DateTime startDate, DateTime endDate);

    /// <summary>
    /// Performs a full chain verification from the beginning.
    /// This is more thorough but slower than date-range verification.
    /// </summary>
    /// <returns>Verification result with complete chain analysis</returns>
    Task<LogIntegrityVerificationResult> VerifyFullChainIntegrityAsync();

    /// <summary>
    /// Detects tampering by checking for gaps, hash mismatches, or chain breaks.
    /// This is a quick check suitable for periodic monitoring.
    /// </summary>
    /// <returns>List of detected integrity issues</returns>
    Task<List<LogIntegrityIssue>> DetectTamperingAsync();

    /// <summary>
    /// Gets the last hash in the chain for linking new entries.
    /// </summary>
    /// <returns>The most recent chain hash, or empty string if chain is empty</returns>
    Task<string> GetLastChainHashAsync();

    /// <summary>
    /// Gets the current chain length (number of entries).
    /// </summary>
    /// <returns>Total number of entries in the hash chain</returns>
    Task<long> GetChainLengthAsync();

    /// <summary>
    /// Gets verification statistics for monitoring and reporting.
    /// </summary>
    /// <returns>Statistics about chain health and verification history</returns>
    Task<LogIntegrityStatistics> GetStatisticsAsync();

    /// <summary>
    /// Marks entries as verified after successful verification.
    /// </summary>
    /// <param name="startSequence">First sequence number to mark</param>
    /// <param name="endSequence">Last sequence number to mark</param>
    Task MarkEntriesVerifiedAsync(long startSequence, long endSequence);

    /// <summary>
    /// Deletes integrity hash entries for the specified audit log IDs and log type.
    /// Used when cleaning up old audit logs to prevent orphaned hash entries.
    /// </summary>
    /// <param name="auditLogIds">The IDs of the audit logs whose hashes should be deleted</param>
    /// <param name="logType">The type of log (e.g., "AuditLog", "AdminAudit")</param>
    /// <returns>The number of hash entries deleted</returns>
    Task<int> DeleteIntegrityHashesAsync(IEnumerable<int> auditLogIds, string logType);

    /// <summary>
    /// Computes the content hash for an audit log entry.
    /// Uses deterministic serialization to ensure consistent hashing.
    /// </summary>
    /// <param name="logEntry">The audit log entry</param>
    /// <returns>SHA-256 hash of the entry content</returns>
    string ComputeContentHash(AuditLog logEntry);

    /// <summary>
    /// Computes the chain hash combining content, previous hash, and metadata.
    /// </summary>
    /// <param name="contentHash">Hash of the log entry content</param>
    /// <param name="previousHash">Hash of the previous chain entry</param>
    /// <param name="sequenceNumber">Sequence number of this entry</param>
    /// <param name="timestamp">Timestamp of this entry</param>
    /// <returns>SHA-256 chain hash</returns>
    string ComputeChainHash(string contentHash, string previousHash, long sequenceNumber, DateTime timestamp);
}

/// <summary>
/// Statistics about log integrity chain health and verification
/// </summary>
public class LogIntegrityStatistics
{
    public long TotalEntries { get; set; }
    public long VerifiedEntries { get; set; }
    public long UnverifiedEntries { get; set; }
    public long EntriesWithErrors { get; set; }
    public DateTime? OldestEntry { get; set; }
    public DateTime? NewestEntry { get; set; }
    public DateTime? LastVerificationTime { get; set; }
    public TimeSpan? AverageVerificationDuration { get; set; }
    public double ChainIntegrityPercentage { get; set; }
    public bool IsChainHealthy { get; set; }
    public string ChainStatus { get; set; } = "";
}
