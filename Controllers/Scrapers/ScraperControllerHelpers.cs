using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using System.Security.Claims;

namespace SailNexus.Controllers.Scrapers;

/// <summary>
/// Shared helpers used across the split scraper-area controllers
/// (management / runs / templates / dashboard / python / data / admin).
/// All formerly-private helpers from the monolithic <c>ScraperController</c>
/// live here so each controller can call them without duplicating logic
/// and without exposing controller-internal state to its siblings.
/// </summary>
internal static class ScraperControllerHelpers
{
    // Window for dashboard/export aggregations (7 days).
    public const int DashboardWindowHours = 24 * 7;

    public static bool IsSuccessfulRun(ScraperRun r) =>
        r.Status == ScraperRunStatus.Completed || r.Status == ScraperRunStatus.Success;

    public static ScraperConfigurationDto MapToDto(ScraperConfiguration s, bool includeRuns = false)
    {
        var dto = new ScraperConfigurationDto
        {
            Id = s.Id,
            Name = s.Name,
            Description = s.Description ?? "",
            TargetUrl = s.TargetUrl,
            IsActive = s.IsActive,
            ScheduleCron = s.ScheduleCron,
            IntervalMinutes = s.IntervalMinutes,
            LastRun = s.LastRun,
            NextRun = s.NextRun,
            Status = s.Status.ToString().ToLower(),
            LastError = s.LastError,
            SuccessfulRuns = s.SuccessfulRuns,
            FailedRuns = s.FailedRuns,
            TotalItemsScraped = s.TotalItemsScraped,
            BrowserConfig = s.BrowserConfig,
            Config = s.Config,
            DiscoveryConfig = s.DiscoveryConfig,
            DomainConfig = s.DomainConfig,
            ExtractionConfig = s.ExtractionConfig,
            IntelligentScrapingEnabled = s.IntelligentScrapingEnabled,
            DataType = s.DataType,
            AutoCreateBoatModels = s.AutoCreateBoatModels,
            BoatSpecsEnabled = s.BoatSpecsEnabled,
            SpecsTargetSites = s.SpecsTargetSites,
            BoatSpecsSchema = s.BoatSpecsSchema,
            BoatSpecsDataType = s.BoatSpecsDataType,
            CreatedAt = s.CreatedAt,
            UpdatedAt = s.UpdatedAt,
            CreatedBy = s.CreatedBy,
            UpdatedBy = s.UpdatedBy,
        };

        if (includeRuns && s.ScraperRuns != null)
        {
            dto.ScraperRuns = s.ScraperRuns.Select(MapRunToDto).ToList();
        }

        return dto;
    }

    public static ScraperRunDto MapRunToDto(ScraperRun r)
    {
        return new ScraperRunDto
        {
            Id = r.Id,
            ScraperConfigurationId = r.ScraperConfigurationId,
            ScraperName = r.ScraperConfiguration?.Name ?? "",
            Status = r.Status.ToString().ToLower(),
            StartTime = r.StartTime,
            EndTime = r.EndTime,
            Duration = r.Duration?.TotalMilliseconds > 0 ? new DurationDto
            {
                TotalMinutes = r.Duration.Value.TotalMinutes,
                TotalSeconds = r.Duration.Value.TotalSeconds,
                TotalMilliseconds = r.Duration.Value.TotalMilliseconds,
            } : null,
            ItemsFound = r.ItemsFound,
            ItemsProcessed = r.ItemsProcessed,
            ItemsAdded = r.ItemsAdded,
            ItemsUpdated = r.ItemsUpdated,
            ItemsSkipped = r.ItemsSkipped,
            ItemsErrored = r.ItemsErrored,
            ErrorMessage = r.ErrorMessage,
            Errors = r.Errors,
            LogOutput = r.LogOutput,
        };
    }

    /// <summary>
    /// Audit-log a controller action. Pulls user/email/IP/UA from the
    /// HttpContext and delegates to <see cref="IScraperAdminManager"/>
    /// (the narrow interface that owns the audit-log shim after the
    /// T-0688 sub-slice 3 PythonScraperManager split).
    /// </summary>
    public static Task LogAuditActionAsync(
        IScraperAdminManager adminManager,
        HttpContext httpContext,
        string action,
        string entityType,
        string entityId,
        string details,
        CancellationToken ct = default)
    {
        var user = httpContext.User;
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var userEmail = user.FindFirst(ClaimTypes.Email)?.Value;
        var ipAddress = httpContext.Connection.RemoteIpAddress?.ToString();
        var userAgent = httpContext.Request.Headers.UserAgent.ToString();

        return adminManager.LogAuditActionAsync(
            action, entityType, entityId, details, userId, userEmail, ipAddress, userAgent, ct);
    }
}
