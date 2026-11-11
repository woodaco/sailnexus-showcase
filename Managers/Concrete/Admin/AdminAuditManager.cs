using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models.Analytics;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Export;

namespace SailNexus.Managers.Concrete.Admin;

/// <summary>
/// Audit-log reads + maintenance for the admin "Audit" tab. Read shape is
/// paged + filtered; export is CSV via <see cref="IExportService"/>;
/// cleanup enforces a 30-day retention floor and self-audits.
///
/// The (single-method) audit write path lives on
/// <see cref="AdminAuditWriter"/>.
/// </summary>
public sealed class AdminAuditManager : IAdminAuditManager
{
    private readonly IAdminRepository _adminRepository;
    private readonly IExportService _exportService;
    private readonly ILogger<AdminAuditManager> _logger;

    public AdminAuditManager(
        IAdminRepository adminRepository,
        IExportService exportService,
        ILogger<AdminAuditManager> logger)
    {
        _adminRepository = adminRepository;
        _exportService = exportService;
        _logger = logger;
    }

    public async Task<PagedResult<AdminAuditLogDto>> GetAuditLogsAsync(
        int page, int limit, string? action, string? userId, string? entityType,
        DateTime? startDate, DateTime? endDate, string? search, CancellationToken cancellationToken = default)
    {
        try
        {
            var auditLogs = await _adminRepository.GetAuditLogsAsync(page, limit, action, userId, entityType, startDate, endDate, search);
            var totalCount = await _adminRepository.GetAuditLogCountAsync(action, userId, entityType, startDate, endDate, search);

            var auditLogDtos = auditLogs.Select(log => new AdminAuditLogDto
            {
                Id = log.Id,
                Action = log.Action,
                EntityType = log.EntityType,
                EntityId = log.EntityId?.ToString(),
                UserId = log.UserId,
                UserEmail = log.UserEmail,
                IpAddress = log.IpAddress,
                UserAgent = log.UserAgent,
                Timestamp = log.Timestamp,
                Details = log.Details,
                OldValues = log.OldValues,
                NewValues = log.NewValues
            }).ToList();

            return new PagedResult<AdminAuditLogDto>
            {
                Items = auditLogDtos,
                Page = page,
                PageSize = limit,
                TotalCount = totalCount,
                TotalPages = (int)Math.Ceiling(totalCount / (double)limit)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving audit logs");
            throw;
        }
    }

    public async Task<AuditStatisticsDto> GetAuditStatisticsAsync(int days)
    {
        try
        {
            var startDate = DateTime.UtcNow.AddDays(-days);
            var logs = await _adminRepository.GetAuditLogsForStatisticsAsync(startDate);

            if (!logs.Any())
            {
                return new AuditStatisticsDto();
            }

            return new AuditStatisticsDto
            {
                TotalActions = logs.Count,
                UniqueUsers = logs.Select(log => log.UserId).Distinct().Count(),
                ActionBreakdown = logs.GroupBy(log => log.Action)
                    .ToDictionary(g => g.Key, g => g.Count()),
                TopActions = logs.GroupBy(log => log.Action)
                    .Select(ag => new ActionCountDto
                    {
                        Action = ag.Key,
                        Count = ag.Count()
                    })
                    .OrderByDescending(ac => ac.Count)
                    .Take(10)
                    .ToList(),
                DailyActivity = logs.GroupBy(log => log.Timestamp.Date)
                    .Select(dg => new DTOs.Analytics.DailyActivityDto
                    {
                        Date = dg.Key,
                        Count = dg.Count()
                    })
                    .OrderBy(da => da.Date)
                    .ToList(),
                TopUsers = logs.GroupBy(log => new { log.UserId, log.UserEmail })
                    .Select(ug => new UserActivityDto
                    {
                        UserId = ug.Key.UserId,
                        UserEmail = ug.Key.UserEmail ?? "Unknown",
                        ActionCount = ug.Count()
                    })
                    .OrderByDescending(ua => ua.ActionCount)
                    .Take(10)
                    .ToList()
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving audit statistics");
            throw;
        }
    }

    public async Task<(byte[] FileContents, string ContentType, string FileName)> ExportAuditLogsCsvAsync(
        string? action, string? userId, DateTime? startDate, DateTime? endDate)
    {
        try
        {
            var auditLogs = await _adminRepository.GetAuditLogsForExportAsync(action, userId, startDate ?? DateTime.MinValue, endDate ?? DateTime.MaxValue);
            var fileContents = await _exportService.GenerateAuditCsvExportAsync(auditLogs);
            var fileName = $"audit_logs_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
            return (fileContents, "text/csv", fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting audit logs to CSV");
            throw;
        }
    }

    public async Task<int> CleanupOldAuditLogsAsync(int daysToKeep)
    {
        try
        {
            if (daysToKeep < 30)
            {
                throw new ArgumentException("Must keep audit logs for at least 30 days");
            }
            var cutoffDate = DateTime.UtcNow.AddDays(-daysToKeep);
            var deletedCount = await _adminRepository.DeleteOldAuditLogsAsync(cutoffDate);

            // Self-audit the cleanup so a SuperAdmin trail exists even though
            // we don't take a dep on IAdminAuditWriter here (would be a cycle:
            // writer would inject reader for read-through tests, etc.).
            var cleanupLog = new AdminAudit
            {
                Action = "CleanupAuditLogs",
                EntityType = "AdminAuditLog",
                EntityId = null,
                UserId = "System",
                UserEmail = "system@example.com",
                Details = $"Deleted {deletedCount} audit logs older than {daysToKeep} days",
                Timestamp = DateTime.UtcNow
            };
            await _adminRepository.CreateAuditLogAsync(cleanupLog);

            return deletedCount;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cleaning up audit logs");
            throw;
        }
    }
}
