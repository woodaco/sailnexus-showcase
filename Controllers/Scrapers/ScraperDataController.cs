using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Scrapers;
using System.Security.Claims;
using static SailNexus.Controllers.Scrapers.ScraperControllerHelpers;

namespace SailNexus.Controllers.Scrapers;

/// <summary>
/// Bulk data export/import for scraper configurations and runs:
/// JSON / Excel / PDF artefacts under <c>api/scrapers/data/...</c>.
/// </summary>
[ApiController]
[Route("api/scrapers/data")]
[Authorize]
[EnableRateLimiting("ScraperPolicy")]
[RequestSizeLimit(52428800)]
public class ScraperDataController : ControllerBase
{
    private readonly IScraperAdminManager _adminManager;
    private readonly IScraperDataManager _scraperDataManager;
    private readonly ILogger<ScraperDataController> _logger;

    public ScraperDataController(
        IScraperAdminManager adminManager,
        IScraperDataManager scraperDataManager,
        ILogger<ScraperDataController> logger)
    {
        _adminManager = adminManager ?? throw new ArgumentNullException(nameof(adminManager));
        _scraperDataManager = scraperDataManager ?? throw new ArgumentNullException(nameof(scraperDataManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet("export/configurations")]
    [Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
    public async Task<ActionResult> ExportScraperConfigurations([FromQuery] List<int>? scraperIds = null, CancellationToken ct = default)
    {
        try
        {
            var configurations = await _scraperDataManager.GetScraperConfigurationsForExportAsync(scraperIds, ct);

            var exportData = new
            {
                ExportDate = DateTime.UtcNow,
                ExportedBy = User.FindFirst(ClaimTypes.Email)?.Value,
                Version = "1.0",
                Configurations = configurations.Select(c => new ScraperConfigurationExportDto
                {
                    Name = c.Name,
                    Description = c.Description,
                    TargetUrl = c.TargetUrl,
                    ScheduleCron = c.ScheduleCron,
                    IntervalMinutes = c.IntervalMinutes,
                    BrowserConfig = c.BrowserConfig,
                    Config = c.Config,
                    DiscoveryConfig = c.DiscoveryConfig,
                    DomainConfig = c.DomainConfig,
                    ExtractionConfig = c.ExtractionConfig,
                    IntelligentScrapingEnabled = c.IntelligentScrapingEnabled,
                    DataType = c.DataType,
                    AutoCreateBoatModels = c.AutoCreateBoatModels,
                    BoatSpecsEnabled = c.BoatSpecsEnabled,
                    SpecsTargetSites = c.SpecsTargetSites,
                    BoatSpecsSchema = c.BoatSpecsSchema,
                    BoatSpecsDataType = c.BoatSpecsDataType,
                    IsActive = c.IsActive,
                }),
            };

            var json = System.Text.Json.JsonSerializer.Serialize(exportData, new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            });

            var bytes = System.Text.Encoding.UTF8.GetBytes(json);
            var fileName = $"scraper_configurations_{DateTime.UtcNow:yyyyMMdd_HHmmss}.json";

            await LogAuditActionAsync(_adminManager, HttpContext, "ExportConfigurations", "ScraperConfiguration", "bulk",
                $"Exported {configurations.Count} scraper configurations", ct);

            return File(bytes, "application/json", fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting scraper configurations");
            return BadRequest("Error exporting configurations");
        }
    }

    [HttpPost("import/configurations/file")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ScraperImportResultDto>>> ImportScraperConfigurationsFromFile(
        IFormFile file,
        [FromQuery] bool overwriteExisting = false,
        CancellationToken ct = default)
    {
        try
        {
            if (file == null || file.Length == 0)
            {
                return Ok(ApiResponse<ScraperImportResultDto>.Fail("No file provided", "NO_FILE"));
            }

            using var stream = file.OpenReadStream();
            var fileContent = new byte[file.Length];
            await stream.ReadExactlyAsync(fileContent, 0, (int)file.Length, ct);

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
            var result = await _scraperDataManager.ImportScraperConfigurationsFromFileAsync(fileContent, overwriteExisting, userId, ct);

            await LogAuditActionAsync(_adminManager, HttpContext, "ImportConfigurations", "ScraperConfiguration", "bulk",
                $"Imported {result.ImportedConfigurations.Count} new, updated {result.UpdatedConfigurations.Count}, skipped {result.SkippedConfigurations.Count}", ct);

            return Ok(ApiResponse<ScraperImportResultDto>.Ok(result, "Import completed"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error importing scraper configurations");
            return Ok(ApiResponse<ScraperImportResultDto>.Fail("Error importing configurations", "IMPORT_ERROR"));
        }
    }

    [HttpPost("import/configurations")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ScraperImportResultDto>>> ImportScraperConfigurations(
        [FromBody] ScraperConfigurationImportRequest request,
        CancellationToken ct = default)
    {
        try
        {
            if (request?.Configurations == null || !request.Configurations.Any())
            {
                return Ok(ApiResponse<ScraperImportResultDto>.Fail("No configurations provided", "NO_DATA"));
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "System";
            var result = await _scraperDataManager.ImportScraperConfigurationsAsync(request, userId, ct);

            await LogAuditActionAsync(_adminManager, HttpContext, "ImportConfigurations", "ScraperConfiguration", "bulk",
                $"Imported {result.ImportedConfigurations.Count} new, updated {result.UpdatedConfigurations.Count}, skipped {result.SkippedConfigurations.Count}", ct);

            return Ok(ApiResponse<ScraperImportResultDto>.Ok(result, $"Imported {result.ImportedConfigurations.Count} configurations"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error importing scraper configurations from JSON");
            return Ok(ApiResponse<ScraperImportResultDto>.Fail("Error importing configurations", "IMPORT_ERROR"));
        }
    }

    [HttpGet("export/runs/excel")]
    [Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
    public async Task<ActionResult> ExportScraperRunsToExcel(
        [FromQuery] int? scraperId = null,
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        CancellationToken ct = default)
    {
        try
        {
            var excelBytes = await _scraperDataManager.ExportScraperRunsToExcelAsync(scraperId, startDate, endDate, ct);
            var fileName = $"scraper_runs_{DateTime.UtcNow:yyyyMMdd_HHmmss}.xlsx";

            await LogAuditActionAsync(_adminManager, HttpContext, "ExportRuns", "ScraperRun", "bulk",
                $"Exported scraper runs to Excel - Scraper: {scraperId?.ToString() ?? "All"}, Period: {startDate?.ToString("yyyy-MM-dd") ?? "All"} to {endDate?.ToString("yyyy-MM-dd") ?? "All"}", ct);

            return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting scraper runs to Excel");
            return BadRequest("Error exporting runs data");
        }
    }

    [HttpGet("export/performance/pdf")]
    [Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
    public async Task<ActionResult> ExportPerformanceReportToPdf([FromQuery] int days = 30, CancellationToken ct = default)
    {
        try
        {
            var pdfBytes = await _scraperDataManager.ExportPerformanceReportToPdfAsync(days, ct);
            var fileName = $"scraper_performance_report_{days}days_{DateTime.UtcNow:yyyyMMdd_HHmmss}.pdf";

            await LogAuditActionAsync(_adminManager, HttpContext, "ExportPerformanceReport", "ScraperRun", "bulk",
                $"Exported {days}-day scraper performance report to PDF", ct);

            return File(pdfBytes, "application/pdf", fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting scraper performance report to PDF");
            return BadRequest("Error exporting performance report");
        }
    }
}
