using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;

namespace SailNexus.Managers.Abstract.Admin;

/// <summary>
/// Audit-log reads + maintenance for the admin "Audit" tab. Pairs with
/// <see cref="IAdminAuditWriter"/>, which is the (1-method) write path
/// consumed by every controller that records an admin action.
///
/// Sole caller: <see cref="SailNexus.Controllers.Admin.AdminAuditController"/>.
/// </summary>
public interface IAdminAuditManager
{
    /// <summary>
    /// Filtered + paged list of admin audit log entries. Filters compose
    /// (all optional).
    /// </summary>
    Task<PagedResult<AdminAuditLogDto>> GetAuditLogsAsync(
        int page, int limit, string? action, string? userId, string? entityType,
        DateTime? startDate, DateTime? endDate, string? search, CancellationToken cancellationToken = default);

    /// <summary>
    /// Aggregate statistics over the last N days — totals, top users, top
    /// actions, daily activity, action breakdown.
    /// </summary>
    Task<AuditStatisticsDto> GetAuditStatisticsAsync(int days);

    /// <summary>
    /// Stream a filtered audit-log range as CSV. Used by the
    /// <c>/export/csv</c> admin endpoint.
    /// </summary>
    Task<(byte[] FileContents, string ContentType, string FileName)> ExportAuditLogsCsvAsync(
        string? action, string? userId, DateTime? startDate, DateTime? endDate);

    /// <summary>
    /// Delete audit log entries older than <paramref name="daysToKeep"/>
    /// days. Records its own cleanup audit entry. Throws
    /// <see cref="ArgumentException"/> for retention windows under 30 days.
    /// </summary>
    Task<int> CleanupOldAuditLogsAsync(int daysToKeep);
}
