using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Analytics;
using SailNexus.Models.Security;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SailNexus.Infrastructure;

/// <summary>
/// Implements tamper-evident log integrity protection using cryptographic hash chains.
/// Each log entry is hashed and linked to the previous entry, creating a chain where
/// any modification becomes detectable through hash verification.
/// </summary>
public class LogIntegrityService : ILogIntegrityService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<LogIntegrityService> _logger;
    private readonly IStructuredLoggingService _structuredLogging;
    // Static: must be shared across all scoped instances to prevent concurrent sequence number collisions
    private static readonly SemaphoreSlim _chainLock = new(1, 1);

    // JSON serialization options for deterministic hashing
    private static readonly JsonSerializerOptions _hashSerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public LogIntegrityService(
        SailboatNexusContext context,
        ILogger<LogIntegrityService> logger,
        IStructuredLoggingService structuredLogging)
    {
        _context = context;
        _logger = logger;
        _structuredLogging = structuredLogging;
    }

    public async Task<LogIntegrityHash> CreateIntegrityHashAsync(AuditLog logEntry)
    {
        // Use lock to ensure sequential chain creation — GetLastChainHashAsync
        // MUST be called inside the lock to prevent race conditions where another
        // caller inserts between reading the last hash and acquiring the lock.
        await _chainLock.WaitAsync();
        try
        {
            var previousHash = await GetLastChainHashAsync();
            var timestamp = DateTime.UtcNow;
            var sequenceNumber = await GetNextSequenceNumberAsync();
            var contentHash = ComputeContentHash(logEntry);
            var chainHash = ComputeChainHash(contentHash, previousHash, sequenceNumber, timestamp);

            var hashEntry = new LogIntegrityHash
            {
                SequenceNumber = sequenceNumber,
                AuditLogId = logEntry.Id,
                LogType = "AuditLog",
                ContentHash = contentHash,
                PreviousHash = previousHash,
                ChainHash = chainHash,
                CreatedAt = timestamp,
                IsVerified = false,
                VerificationCount = 0
            };

            _context.LogIntegrityHashes.Add(hashEntry);
            await _context.SaveChangesAsync();

            _logger.LogDebug("Created integrity hash for AuditLog {AuditLogId} with sequence {SequenceNumber}",
                logEntry.Id, sequenceNumber);

            return hashEntry;
        }
        finally
        {
            _chainLock.Release();
        }
    }

    public async Task<LogIntegrityHash> CreateIntegrityHashAsync(int auditLogId, string logType, string contentToHash)
    {
        // Use lock to ensure sequential chain creation — GetLastChainHashAsync
        // MUST be called inside the lock to prevent race conditions.
        await _chainLock.WaitAsync();
        try
        {
            var previousHash = await GetLastChainHashAsync();
            var timestamp = DateTime.UtcNow;
            var sequenceNumber = await GetNextSequenceNumberAsync();
            var contentHash = CryptoUtility.ComputeSha256(contentToHash);
            var chainHash = ComputeChainHash(contentHash, previousHash, sequenceNumber, timestamp);

            var hashEntry = new LogIntegrityHash
            {
                SequenceNumber = sequenceNumber,
                AuditLogId = auditLogId,
                LogType = logType,
                ContentHash = contentHash,
                PreviousHash = previousHash,
                ChainHash = chainHash,
                CreatedAt = timestamp,
                IsVerified = false,
                VerificationCount = 0
            };

            _context.LogIntegrityHashes.Add(hashEntry);
            await _context.SaveChangesAsync();

            _logger.LogDebug("Created integrity hash for {LogType} {AuditLogId} with sequence {SequenceNumber}",
                logType, auditLogId, sequenceNumber);

            return hashEntry;
        }
        finally
        {
            _chainLock.Release();
        }
    }

    public async Task<LogIntegrityVerificationResult> VerifyLogIntegrityAsync(DateTime startDate, DateTime endDate)
    {
        var stopwatch = Stopwatch.StartNew();
        var result = new LogIntegrityVerificationResult
        {
            VerificationStartTime = DateTime.UtcNow,
            RangeStartDate = startDate,
            RangeEndDate = endDate
        };

        try
        {
            _structuredLogging.LogBusinessOperation("LogIntegrityVerification", "LogIntegrityService",
                LogLevel.Information, $"Starting log integrity verification for range {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}");

            // Count entries in the specified range
            var totalCount = await _context.LogIntegrityHashes
                .Where(h => h.CreatedAt >= startDate && h.CreatedAt <= endDate)
                .CountAsync();

            if (totalCount == 0)
            {
                result.IsIntegrityValid = true;
                result.Summary = "No log entries found in the specified date range.";
                result.VerificationEndTime = DateTime.UtcNow;
                return result;
            }

            // Get the entry just before our range to verify the chain link
            var firstEntry = await _context.LogIntegrityHashes
                .Where(h => h.CreatedAt >= startDate && h.CreatedAt <= endDate)
                .OrderBy(h => h.SequenceNumber)
                .FirstOrDefaultAsync();

            string? expectedPreviousHash = null;
            if (firstEntry != null && firstEntry.SequenceNumber > 1)
            {
                var precedingEntry = await _context.LogIntegrityHashes
                    .Where(h => h.SequenceNumber == firstEntry.SequenceNumber - 1)
                    .FirstOrDefaultAsync();

                expectedPreviousHash = precedingEntry?.ChainHash;
            }

            // Process in batches of 1000 for memory efficiency
            const int batchSize = 1000;
            long lastSequenceNumber = 0;

            for (int offset = 0; offset < totalCount; offset += batchSize)
            {
                var batch = await _context.LogIntegrityHashes
                    .Where(h => h.CreatedAt >= startDate && h.CreatedAt <= endDate)
                    .OrderBy(h => h.SequenceNumber)
                    .Skip(offset)
                    .Take(batchSize)
                    .ToListAsync();

                foreach (var entry in batch)
                {
                    result.TotalEntriesVerified++;

                    // Check for sequence gaps
                    if (lastSequenceNumber > 0 && entry.SequenceNumber != lastSequenceNumber + 1)
                    {
                        result.Issues.Add(new LogIntegrityIssue
                        {
                            SequenceNumber = entry.SequenceNumber,
                            IssueType = "SequenceGap",
                            Description = $"Gap in sequence: expected {lastSequenceNumber + 1}, found {entry.SequenceNumber}",
                            Severity = LogIntegrityIssueSeverity.High,
                            DetectedAt = DateTime.UtcNow
                        });
                    }

                    var issues = await VerifyEntryAsync(entry, expectedPreviousHash);

                    if (issues.Any())
                    {
                        result.InvalidEntries++;
                        result.Issues.AddRange(issues);
                    }
                    else
                    {
                        result.ValidEntries++;
                    }

                    expectedPreviousHash = entry.ChainHash;
                    lastSequenceNumber = entry.SequenceNumber;
                }
            }

            result.MissingEntries = result.Issues.Count(i => i.IssueType == "SequenceGap");

            result.IsIntegrityValid = !result.Issues.Any();
            result.VerificationEndTime = DateTime.UtcNow;
            result.Summary = result.IsIntegrityValid
                ? $"Verified {result.TotalEntriesVerified} entries. Chain integrity is valid."
                : $"Found {result.Issues.Count} integrity issues in {result.TotalEntriesVerified} entries.";

            _structuredLogging.LogBusinessOperation("LogIntegrityVerification", "LogIntegrityService",
                result.IsIntegrityValid ? LogLevel.Information : LogLevel.Warning,
                result.Summary);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during log integrity verification");
            result.IsIntegrityValid = false;
            result.Summary = $"Verification failed with error: {ex.Message}";
            result.VerificationEndTime = DateTime.UtcNow;
            return result;
        }
    }

    public async Task<LogIntegrityVerificationResult> VerifyFullChainIntegrityAsync()
    {
        var stopwatch = Stopwatch.StartNew();
        var result = new LogIntegrityVerificationResult
        {
            VerificationStartTime = DateTime.UtcNow
        };

        try
        {
            _structuredLogging.LogBusinessOperation("FullChainVerification", "LogIntegrityService",
                LogLevel.Information, "Starting full chain integrity verification");

            var totalCount = await _context.LogIntegrityHashes.CountAsync();
            if (totalCount == 0)
            {
                result.IsIntegrityValid = true;
                result.Summary = "Hash chain is empty. Nothing to verify.";
                result.VerificationEndTime = DateTime.UtcNow;
                return result;
            }

            // Process in batches for memory efficiency
            const int batchSize = 1000;
            string? expectedPreviousHash = "";
            long lastSequenceNumber = 0;

            for (int offset = 0; offset < totalCount; offset += batchSize)
            {
                var batch = await _context.LogIntegrityHashes
                    .OrderBy(h => h.SequenceNumber)
                    .Skip(offset)
                    .Take(batchSize)
                    .ToListAsync();

                foreach (var entry in batch)
                {
                    result.TotalEntriesVerified++;

                    // Check for sequence gaps
                    if (lastSequenceNumber > 0 && entry.SequenceNumber != lastSequenceNumber + 1)
                    {
                        var gapIssue = new LogIntegrityIssue
                        {
                            SequenceNumber = entry.SequenceNumber,
                            IssueType = "SequenceGap",
                            Description = $"Gap detected: expected sequence {lastSequenceNumber + 1}, found {entry.SequenceNumber}",
                            Severity = LogIntegrityIssueSeverity.High,
                            DetectedAt = DateTime.UtcNow
                        };
                        result.Issues.Add(gapIssue);
                        result.MissingEntries += entry.SequenceNumber - lastSequenceNumber - 1;
                    }

                    // Verify the entry
                    var issues = await VerifyEntryAsync(entry, expectedPreviousHash);
                    if (issues.Any())
                    {
                        result.InvalidEntries++;
                        result.Issues.AddRange(issues);
                    }
                    else
                    {
                        result.ValidEntries++;
                    }

                    expectedPreviousHash = entry.ChainHash;
                    lastSequenceNumber = entry.SequenceNumber;
                }

                // Log progress for long-running verifications
                if (offset > 0 && offset % 10000 == 0)
                {
                    _logger.LogInformation("Full chain verification progress: {Processed}/{Total} entries",
                        offset, totalCount);
                }
            }

            result.IsIntegrityValid = !result.Issues.Any();
            result.VerificationEndTime = DateTime.UtcNow;
            result.Summary = result.IsIntegrityValid
                ? $"Full chain verification complete. All {result.TotalEntriesVerified} entries are valid."
                : $"Full chain verification found {result.Issues.Count} issues in {result.TotalEntriesVerified} entries.";

            _structuredLogging.LogBusinessOperation("FullChainVerification", "LogIntegrityService",
                result.IsIntegrityValid ? LogLevel.Information : LogLevel.Warning,
                result.Summary);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during full chain integrity verification");
            result.IsIntegrityValid = false;
            result.Summary = $"Full chain verification failed: {ex.Message}";
            result.VerificationEndTime = DateTime.UtcNow;
            return result;
        }
    }

    public async Task<List<LogIntegrityIssue>> DetectTamperingAsync()
    {
        var issues = new List<LogIntegrityIssue>();

        try
        {
            _logger.LogDebug("Starting tampering detection scan");

            // Check 1: Verify chain continuity (no gaps in sequence numbers)
            var sequenceIssues = await DetectSequenceGapsAsync();
            issues.AddRange(sequenceIssues);

            // Check 2: Sample verification - verify random entries to detect widespread tampering
            var sampleIssues = await VerifySampleEntriesAsync(100);
            issues.AddRange(sampleIssues);

            // Check 3: Verify the most recent entries (most likely target for tampering)
            var recentIssues = await VerifyRecentEntriesAsync(50);
            issues.AddRange(recentIssues);

            // Check 4: Look for entries with verification errors
            var errorEntries = await _context.LogIntegrityHashes
                .Where(h => h.VerificationError != null)
                .Select(h => new LogIntegrityIssue
                {
                    SequenceNumber = h.SequenceNumber,
                    AuditLogId = h.AuditLogId,
                    IssueType = "PreviousVerificationFailed",
                    Description = h.VerificationError ?? "Unknown verification error",
                    Severity = LogIntegrityIssueSeverity.Medium,
                    DetectedAt = DateTime.UtcNow
                })
                .ToListAsync();
            issues.AddRange(errorEntries);

            if (issues.Any())
            {
                _logger.LogWarning("Tampering detection found {IssueCount} potential issues", issues.Count);
            }
            else
            {
                _logger.LogDebug("Tampering detection completed. No issues found.");
            }

            return issues;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during tampering detection");
            issues.Add(new LogIntegrityIssue
            {
                IssueType = "DetectionError",
                Description = $"Tampering detection failed: {ex.Message}",
                Severity = LogIntegrityIssueSeverity.High,
                DetectedAt = DateTime.UtcNow
            });
            return issues;
        }
    }

    public async Task<string> GetLastChainHashAsync()
    {
        var lastEntry = await _context.LogIntegrityHashes
            .OrderByDescending(h => h.SequenceNumber)
            .FirstOrDefaultAsync();

        return lastEntry?.ChainHash ?? "";
    }

    public async Task<long> GetChainLengthAsync()
    {
        return await _context.LogIntegrityHashes.LongCountAsync();
    }

    public async Task<LogIntegrityStatistics> GetStatisticsAsync()
    {
        var stats = new LogIntegrityStatistics();

        try
        {
            stats.TotalEntries = await _context.LogIntegrityHashes.LongCountAsync();
            stats.VerifiedEntries = await _context.LogIntegrityHashes.LongCountAsync(h => h.IsVerified);
            stats.UnverifiedEntries = stats.TotalEntries - stats.VerifiedEntries;
            stats.EntriesWithErrors = await _context.LogIntegrityHashes
                .LongCountAsync(h => h.VerificationError != null);

            var oldestEntry = await _context.LogIntegrityHashes
                .OrderBy(h => h.SequenceNumber)
                .FirstOrDefaultAsync();
            stats.OldestEntry = oldestEntry?.CreatedAt;

            var newestEntry = await _context.LogIntegrityHashes
                .OrderByDescending(h => h.SequenceNumber)
                .FirstOrDefaultAsync();
            stats.NewestEntry = newestEntry?.CreatedAt;

            var lastVerified = await _context.LogIntegrityHashes
                .Where(h => h.LastVerifiedAt != null)
                .OrderByDescending(h => h.LastVerifiedAt)
                .FirstOrDefaultAsync();
            stats.LastVerificationTime = lastVerified?.LastVerifiedAt;

            if (stats.TotalEntries > 0)
            {
                stats.ChainIntegrityPercentage =
                    (double)(stats.TotalEntries - stats.EntriesWithErrors) / stats.TotalEntries * 100;
            }
            else
            {
                stats.ChainIntegrityPercentage = 100;
            }

            stats.IsChainHealthy = stats.EntriesWithErrors == 0 && stats.ChainIntegrityPercentage >= 99.9;
            stats.ChainStatus = stats.IsChainHealthy
                ? "Healthy"
                : stats.EntriesWithErrors > 0
                    ? "Integrity Issues Detected"
                    : "Verification Pending";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting log integrity statistics");
            stats.ChainStatus = $"Error: {ex.Message}";
            stats.IsChainHealthy = false;
        }

        return stats;
    }

    public async Task MarkEntriesVerifiedAsync(long startSequence, long endSequence)
    {
        var now = DateTime.UtcNow;

        await _context.LogIntegrityHashes
            .Where(h => h.SequenceNumber >= startSequence && h.SequenceNumber <= endSequence)
            .ExecuteUpdateAsync(s => s
                .SetProperty(h => h.IsVerified, true)
                .SetProperty(h => h.LastVerifiedAt, now)
                .SetProperty(h => h.VerificationCount, h => h.VerificationCount + 1));
    }

    public async Task<int> DeleteIntegrityHashesAsync(IEnumerable<int> auditLogIds, string logType)
    {
        ArgumentNullException.ThrowIfNull(auditLogIds);
        ArgumentException.ThrowIfNullOrWhiteSpace(logType);

        var idList = auditLogIds.ToList();
        if (idList.Count == 0)
        {
            return 0;
        }

        // Use lock to ensure chain consistency during deletion
        await _chainLock.WaitAsync();
        try
        {
            var deletedCount = await _context.LogIntegrityHashes
                .Where(h => h.LogType == logType && h.AuditLogId.HasValue && idList.Contains(h.AuditLogId.Value))
                .ExecuteDeleteAsync();

            _logger.LogInformation(
                "Deleted {DeletedCount} integrity hash entries for {LogType} with {IdCount} audit log IDs",
                deletedCount, logType, idList.Count);

            return deletedCount;
        }
        finally
        {
            _chainLock.Release();
        }
    }

    public string ComputeContentHash(AuditLog logEntry)
    {
        // Create a deterministic representation of the log entry
        var hashableContent = new
        {
            logEntry.Id,
            logEntry.Action,
            logEntry.EntityType,
            logEntry.EntityId,
            logEntry.UserId,
            logEntry.UserEmail,
            Timestamp = logEntry.Timestamp.ToString("O"), // ISO 8601 format for consistency
            logEntry.IpAddress,
            logEntry.Details,
            logEntry.OldValues,
            logEntry.NewValues,
            logEntry.Severity
        };

        var json = JsonSerializer.Serialize(hashableContent, _hashSerializerOptions);
        return CryptoUtility.ComputeSha256(json);
    }

    public string ComputeChainHash(string contentHash, string previousHash, long sequenceNumber, DateTime timestamp)
    {
        // Combine all components into a single string for hashing
        var chainData = $"{contentHash}|{previousHash}|{sequenceNumber}|{timestamp:O}";
        return CryptoUtility.ComputeSha256(chainData);
    }

    #region Private Helper Methods

    private async Task<long> GetNextSequenceNumberAsync()
    {
        var maxSequence = await _context.LogIntegrityHashes
            .MaxAsync(h => (long?)h.SequenceNumber) ?? 0;
        return maxSequence + 1;
    }

    private async Task<List<LogIntegrityIssue>> VerifyEntryAsync(LogIntegrityHash entry, string? expectedPreviousHash)
    {
        var issues = new List<LogIntegrityIssue>();

        // Verify previous hash link
        if (expectedPreviousHash != null && entry.PreviousHash != expectedPreviousHash)
        {
            issues.Add(new LogIntegrityIssue
            {
                SequenceNumber = entry.SequenceNumber,
                AuditLogId = entry.AuditLogId,
                IssueType = "PreviousHashMismatch",
                Description = "Previous hash does not match expected value",
                ExpectedHash = expectedPreviousHash,
                ActualHash = entry.PreviousHash,
                Severity = LogIntegrityIssueSeverity.Critical,
                DetectedAt = DateTime.UtcNow
            });
        }

        // Verify the chain hash computation
        var expectedChainHash = ComputeChainHash(
            entry.ContentHash,
            entry.PreviousHash,
            entry.SequenceNumber,
            entry.CreatedAt);

        if (entry.ChainHash != expectedChainHash)
        {
            issues.Add(new LogIntegrityIssue
            {
                SequenceNumber = entry.SequenceNumber,
                AuditLogId = entry.AuditLogId,
                IssueType = "ChainHashMismatch",
                Description = "Stored chain hash does not match computed value",
                ExpectedHash = expectedChainHash,
                ActualHash = entry.ChainHash,
                Severity = LogIntegrityIssueSeverity.Critical,
                DetectedAt = DateTime.UtcNow
            });
        }

        // If we have the original audit log, verify content hash
        if (entry.AuditLogId.HasValue)
        {
            var auditLog = await _context.AuditLogs
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == entry.AuditLogId.Value);

            if (auditLog != null)
            {
                var computedContentHash = ComputeContentHash(auditLog);
                if (entry.ContentHash != computedContentHash)
                {
                    issues.Add(new LogIntegrityIssue
                    {
                        SequenceNumber = entry.SequenceNumber,
                        AuditLogId = entry.AuditLogId,
                        IssueType = "ContentHashMismatch",
                        Description = "Audit log content has been modified after hash creation",
                        ExpectedHash = entry.ContentHash,
                        ActualHash = computedContentHash,
                        Severity = LogIntegrityIssueSeverity.Critical,
                        DetectedAt = DateTime.UtcNow
                    });
                }
            }
            else
            {
                issues.Add(new LogIntegrityIssue
                {
                    SequenceNumber = entry.SequenceNumber,
                    AuditLogId = entry.AuditLogId,
                    IssueType = "MissingAuditLog",
                    Description = "Referenced audit log entry has been deleted",
                    Severity = LogIntegrityIssueSeverity.High,
                    DetectedAt = DateTime.UtcNow
                });
            }
        }

        return issues;
    }

    private List<LogIntegrityIssue> DetectSequenceGaps(List<LogIntegrityHash> entries)
    {
        var issues = new List<LogIntegrityIssue>();

        for (int i = 1; i < entries.Count; i++)
        {
            var expectedSequence = entries[i - 1].SequenceNumber + 1;
            if (entries[i].SequenceNumber != expectedSequence)
            {
                issues.Add(new LogIntegrityIssue
                {
                    SequenceNumber = entries[i].SequenceNumber,
                    IssueType = "SequenceGap",
                    Description = $"Gap in sequence: expected {expectedSequence}, found {entries[i].SequenceNumber}",
                    Severity = LogIntegrityIssueSeverity.High,
                    DetectedAt = DateTime.UtcNow
                });
            }
        }

        return issues;
    }

    private async Task<List<LogIntegrityIssue>> DetectSequenceGapsAsync()
    {
        var issues = new List<LogIntegrityIssue>();

        // Get sequence boundaries
        var minSeq = await _context.LogIntegrityHashes.MinAsync(h => (long?)h.SequenceNumber);
        var maxSeq = await _context.LogIntegrityHashes.MaxAsync(h => (long?)h.SequenceNumber);

        if (minSeq == null || maxSeq == null)
            return issues;

        var actualCount = await _context.LogIntegrityHashes.LongCountAsync();
        var expectedCount = maxSeq.Value - minSeq.Value + 1;

        if (actualCount != expectedCount)
        {
            issues.Add(new LogIntegrityIssue
            {
                IssueType = "SequenceGapsDetected",
                Description = $"Expected {expectedCount} entries (sequence {minSeq} to {maxSeq}), but found {actualCount}. Missing {expectedCount - actualCount} entries.",
                Severity = LogIntegrityIssueSeverity.High,
                DetectedAt = DateTime.UtcNow
            });
        }

        return issues;
    }

    private async Task<List<LogIntegrityIssue>> VerifySampleEntriesAsync(int sampleSize)
    {
        var issues = new List<LogIntegrityIssue>();
        var totalCount = await _context.LogIntegrityHashes.LongCountAsync();

        if (totalCount == 0)
            return issues;

        // Get random sample of entries using long to avoid overflow after 2.1B entries
        var random = new Random();
        var sampleSequences = new HashSet<long>();
        var samplesToTake = (int)Math.Min(sampleSize, totalCount);
        while (sampleSequences.Count < samplesToTake)
        {
            sampleSequences.Add((long)(random.NextDouble() * totalCount) + 1);
        }

        var sampleSequenceList = sampleSequences.ToList();
        var samples = await _context.LogIntegrityHashes
            .Where(h => sampleSequenceList.Contains(h.SequenceNumber))
            .ToListAsync();

        foreach (var entry in samples)
        {
            // Get the previous entry to verify chain link
            var previousEntry = await _context.LogIntegrityHashes
                .FirstOrDefaultAsync(h => h.SequenceNumber == entry.SequenceNumber - 1);

            var entryIssues = await VerifyEntryAsync(entry, previousEntry?.ChainHash);
            issues.AddRange(entryIssues);
        }

        return issues;
    }

    private async Task<List<LogIntegrityIssue>> VerifyRecentEntriesAsync(int count)
    {
        var issues = new List<LogIntegrityIssue>();

        var recentEntries = await _context.LogIntegrityHashes
            .OrderByDescending(h => h.SequenceNumber)
            .Take(count)
            .OrderBy(h => h.SequenceNumber)
            .ToListAsync();

        if (!recentEntries.Any())
            return issues;

        // Get the entry before our range
        var firstSequence = recentEntries.First().SequenceNumber;
        string? expectedPreviousHash = "";

        if (firstSequence > 1)
        {
            var precedingEntry = await _context.LogIntegrityHashes
                .FirstOrDefaultAsync(h => h.SequenceNumber == firstSequence - 1);
            expectedPreviousHash = precedingEntry?.ChainHash;
        }

        foreach (var entry in recentEntries)
        {
            var entryIssues = await VerifyEntryAsync(entry, expectedPreviousHash);
            issues.AddRange(entryIssues);
            expectedPreviousHash = entry.ChainHash;
        }

        return issues;
    }


    #endregion
}
