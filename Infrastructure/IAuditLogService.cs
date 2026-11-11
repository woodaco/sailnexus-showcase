namespace SailNexus.Infrastructure;

/// <summary>
/// Service for logging admin audit actions
/// </summary>
public interface IAuditLogService
{
    Task LogAdminActionAsync(
        string action,
        string entityType,
        string entityId,
        string details,
        string? userId = null,
        string? userEmail = null,
        string? ipAddress = null,
        string? userAgent = null);
}
