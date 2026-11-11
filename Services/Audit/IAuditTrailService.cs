namespace SailNexus.Services.Audit;

public interface IAuditTrailService
{
    Task LogActionAsync(string action, string entityType, int? entityId, string? userId, object? oldValues, object? newValues, string? details);
    Task LogDataChangeAsync(string entityType, int? entityId, string action, object? oldValues, object? newValues, string? userId);
    Task LogSecurityEventAsync(string eventType, string? userId, string? ipAddress, string? details);
    Task CleanupOldAuditLogsAsync(int days);
    Task LogSystemActionAsync(string action, string? details, string? userId);
}
