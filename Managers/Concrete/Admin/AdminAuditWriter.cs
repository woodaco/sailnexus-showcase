using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models.Analytics;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Admin;

/// <summary>
/// Single-method audit-trail writer. Splits out of the old
/// <c>AdminManager</c> god-class (T-0688) so controllers that only need to
/// record an action (Auth, OAuth, UserController updates, Managed-LLM
/// lifecycle, DB-reset manager) can take a 1-method dependency and mock a
/// 1-method interface in tests.
///
/// Repository errors are logged and swallowed — audit logging must never
/// abort the originating admin operation.
/// </summary>
public sealed class AdminAuditWriter : IAdminAuditWriter
{
    private readonly IAdminRepository _adminRepository;
    private readonly ILogger<AdminAuditWriter> _logger;

    public AdminAuditWriter(
        IAdminRepository adminRepository,
        ILogger<AdminAuditWriter> logger)
    {
        _adminRepository = adminRepository;
        _logger = logger;
    }

    public async Task LogAdminActionAsync(
        string userId,
        string userEmail,
        string action,
        string entityType,
        int? entityId = null,
        string? details = null,
        string? oldValues = null,
        string? newValues = null,
        string? ipAddress = null,
        string? userAgent = null,
        bool isSuccessful = true,
        string? errorMessage = null)
    {
        try
        {
            var auditLog = new AdminAudit
            {
                UserId = userId,
                UserEmail = userEmail,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                Details = details,
                OldValues = oldValues,
                NewValues = newValues,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                IsSuccessful = isSuccessful,
                ErrorMessage = errorMessage,
                Timestamp = DateTime.UtcNow
            };
            await _adminRepository.CreateAuditLogAsync(auditLog);
            _logger.LogInformation("Audit log created: {Action} on {EntityType} by {UserEmail}", action, entityType, userEmail);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating audit log for {Action} on {EntityType}", action, entityType);
            // Don't throw - audit logging failure shouldn't break the main operation
        }
    }
}
