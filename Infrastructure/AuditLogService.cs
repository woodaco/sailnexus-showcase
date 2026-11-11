using SailNexus.Data;
using SailNexus.Models.Analytics;

namespace SailNexus.Infrastructure;

/// <summary>
/// Service for logging admin audit actions to the database
/// </summary>
public class AuditLogService : IAuditLogService
{
    private readonly IdentityContext _identityContext;
    private readonly ILogger<AuditLogService> _logger;

    public AuditLogService(
        IdentityContext identityContext,
        ILogger<AuditLogService> logger)
    {
        _identityContext = identityContext;
        _logger = logger;
    }

    public async Task LogAdminActionAsync(
        string action,
        string entityType,
        string entityId,
        string details,
        string? userId = null,
        string? userEmail = null,
        string? ipAddress = null,
        string? userAgent = null)
    {
        try
        {
            var auditLog = new AdminAudit
            {
                Action = action,
                EntityType = entityType,
                EntityId = int.TryParse(entityId, out var id) ? id : null,
                UserId = userId ?? "system",
                UserEmail = userEmail ?? string.Empty,
                IpAddress = ipAddress ?? string.Empty,
                UserAgent = userAgent ?? string.Empty,
                Details = details,
                Timestamp = DateTime.UtcNow
            };

            _identityContext.AdminAuditLogs.Add(auditLog);
            await _identityContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to log audit action: {Action} on {EntityType} {EntityId}", action, entityType, entityId);
            // Don't throw - audit logging failure shouldn't break the main operation
        }
    }
}
