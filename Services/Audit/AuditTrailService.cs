using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Analytics;
using System.Text.Json;

namespace SailNexus.Services.Audit;

public class AuditTrailService : IAuditTrailService
{
    // Canonical entity-type tags written to AdminAudit. Kept here so audit
    // queries / integrity-hash lookups have a single source of truth.
    private const string AuditEntityType = "AdminAudit";
    private const string SecurityEntityType = "Security";
    private const string SystemEntityType = "System";

    // ISO 8601 round-trip format — used for the timestamp baked into the
    // integrity-hash payload. Must stay stable: changing it invalidates
    // every hash produced before the change.
    private const string HashTimestampFormat = "O";

    private readonly IdentityContext _context;
    private readonly ILogIntegrityService _logIntegrityService;
    private readonly ILogger<AuditTrailService> _logger;

    // JSON serialization options for deterministic hashing
    private static readonly JsonSerializerOptions _hashSerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public AuditTrailService(
        IdentityContext context,
        ILogIntegrityService logIntegrityService,
        ILogger<AuditTrailService> logger)
    {
        _context = context;
        _logIntegrityService = logIntegrityService;
        _logger = logger;
    }

    private async Task<string> ResolveUserEmailAsync(string? userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return string.Empty;

        try
        {
            var email = await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => u.Email)
                .FirstOrDefaultAsync();
            return email ?? string.Empty;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to resolve email for user {UserId}", userId);
            return string.Empty;
        }
    }

    public async Task LogActionAsync(string action, string entityType, int? entityId, string? userId, object? oldValues, object? newValues, string? details)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);

        var userEmail = await ResolveUserEmailAsync(userId);

        var auditLog = new AdminAudit
        {
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            UserId = userId!,
            UserEmail = userEmail,
            OldValues = JsonSerializer.Serialize(oldValues),
            NewValues = JsonSerializer.Serialize(newValues),
            Details = details,
            Timestamp = DateTime.UtcNow
        };
        _context.AdminAuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        await CreateIntegrityHashForAuditAsync(auditLog);
    }

    public async Task LogDataChangeAsync(string entityType, int? entityId, string action, object? oldValues, object? newValues, string? userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);

        await LogActionAsync(action, entityType, entityId, userId, oldValues, newValues, "Data changed");
    }

    public async Task LogSecurityEventAsync(string eventType, string? userId, string? ipAddress, string? details)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);

        var userEmail = await ResolveUserEmailAsync(userId);

        var auditLog = new AdminAudit
        {
            Action = eventType,
            EntityType = SecurityEntityType,
            UserId = userId!,
            UserEmail = userEmail,
            IpAddress = ipAddress,
            Details = details,
            Timestamp = DateTime.UtcNow
        };
        _context.AdminAuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        await CreateIntegrityHashForAuditAsync(auditLog);
    }

    public async Task CleanupOldAuditLogsAsync(int days)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(days);

        var cutoffDate = DateTime.UtcNow.AddDays(-days);

        // Get the IDs of audit logs to be deleted so we can clean up corresponding integrity hashes
        var oldLogIds = await _context.AdminAuditLogs
            .Where(log => log.Timestamp < cutoffDate)
            .Select(log => log.Id)
            .ToListAsync();

        if (oldLogIds.Count == 0)
        {
            _logger.LogDebug("No audit logs older than {Days} days found for cleanup", days);
            return;
        }

        try
        {
            var deletedHashCount = await _logIntegrityService.DeleteIntegrityHashesAsync(oldLogIds, AuditEntityType);
            _logger.LogInformation(
                "Deleted {DeletedHashCount} integrity hashes for {AuditLogCount} audit logs during cleanup",
                deletedHashCount, oldLogIds.Count);
        }
        catch (Exception ex)
        {
            // The integrity hashes will become orphaned but this is better than failing the entire cleanup
            _logger.LogWarning(ex,
                "Failed to delete integrity hashes during audit log cleanup. {Count} integrity hashes may be orphaned",
                oldLogIds.Count);
        }

        // Now delete the audit logs
        var oldLogs = _context.AdminAuditLogs.Where(log => log.Timestamp < cutoffDate);
        _context.AdminAuditLogs.RemoveRange(oldLogs);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Cleaned up {Count} audit logs older than {Days} days", oldLogIds.Count, days);
    }

    public async Task LogSystemActionAsync(string action, string? details, string? userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);

        var userEmail = await ResolveUserEmailAsync(userId);

        var auditLog = new AdminAudit
        {
            Action = action,
            EntityType = SystemEntityType,
            UserId = userId!,
            UserEmail = userEmail,
            Details = details,
            Timestamp = DateTime.UtcNow
        };
        _context.AdminAuditLogs.Add(auditLog);
        await _context.SaveChangesAsync();

        await CreateIntegrityHashForAuditAsync(auditLog);
    }

    private async Task CreateIntegrityHashForAuditAsync(AdminAudit auditLog)
    {
        try
        {
            var hashableContent = new
            {
                auditLog.Id,
                auditLog.Action,
                auditLog.EntityType,
                auditLog.EntityId,
                auditLog.UserId,
                auditLog.UserEmail,
                Timestamp = auditLog.Timestamp.ToString(HashTimestampFormat), // ISO 8601 format for consistency
                auditLog.IpAddress,
                auditLog.Details,
                auditLog.OldValues,
                auditLog.NewValues,
                auditLog.IsSuccessful,
                auditLog.ErrorMessage
            };

            var contentToHash = JsonSerializer.Serialize(hashableContent, _hashSerializerOptions);
            await _logIntegrityService.CreateIntegrityHashAsync(auditLog.Id, AuditEntityType, contentToHash);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create integrity hash for AdminAudit {AuditLogId}", auditLog.Id);
        }
    }
}
