namespace SailNexus.Managers.Abstract.Admin;

/// <summary>
/// Single-method audit-trail writer. Every controller that mutates
/// admin-relevant state (auth flows, OAuth callbacks, user updates,
/// managed-LLM lifecycle, database resets) depends on this narrow
/// interface so they don't drag in the dashboard / audit-reader surface
/// and so unit tests need only a 1-method mock.
///
/// Reads live on <see cref="IAdminAuditManager"/>.
/// </summary>
public interface IAdminAuditWriter
{
    /// <summary>
    /// Records an admin / privileged action to the audit log. Swallows
    /// repository exceptions — audit logging must never abort the
    /// originating operation.
    /// </summary>
    Task LogAdminActionAsync(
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
        string? errorMessage = null);
}
