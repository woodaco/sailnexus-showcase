using iTextSharp.text;
using iTextSharp.text.pdf;
using OfficeOpenXml;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Data;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.Managers.Concrete;

public class ScraperDataManager : IScraperDataManager
{
    private readonly IScraperRepository _scraperRepository;
    private readonly IScraperRunRepository _scraperRunRepository;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<ScraperDataManager> _logger;

    public ScraperDataManager(
        IScraperRepository scraperRepository,
        IScraperRunRepository scraperRunRepository,
        SailboatNexusContext context,
        ILogger<ScraperDataManager> logger)
    {
        _scraperRepository = scraperRepository;
        _scraperRunRepository = scraperRunRepository;
        _context = context;
        _logger = logger;
    }

    // Export operations
    public async Task<List<ScraperConfiguration>> GetScraperConfigurationsForExportAsync(List<int>? scraperIds = null, CancellationToken cancellationToken = default)
    {
        if (scraperIds != null && scraperIds.Any())
        {
            return await _scraperRepository.GetByIdsAsync(scraperIds);
        }
        return await _scraperRepository.GetAllAsync();
    }

    public async Task<byte[]> ExportScraperRunsToExcelAsync(int? scraperId = null, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        var start = startDate ?? DateTime.UtcNow.AddDays(-30);
        var end = endDate ?? DateTime.UtcNow;

        var runs = await _scraperRunRepository.GetRunsForExportAsync(scraperId ?? 0, start, end);

        using var package = new ExcelPackage();
        var worksheet = package.Workbook.Worksheets.Add("Scraper Runs");

        // Headers
        worksheet.Cells[1, 1].Value = "Scraper Name";
        worksheet.Cells[1, 2].Value = "Start Time";
        worksheet.Cells[1, 3].Value = "End Time";
        worksheet.Cells[1, 4].Value = "Status";
        worksheet.Cells[1, 5].Value = "Duration (minutes)";
        worksheet.Cells[1, 6].Value = "Items Found";
        worksheet.Cells[1, 7].Value = "Items Processed";
        worksheet.Cells[1, 8].Value = "Items Added";
        worksheet.Cells[1, 9].Value = "Items Updated";
        worksheet.Cells[1, 10].Value = "Items Skipped";
        worksheet.Cells[1, 11].Value = "Error Count";
        worksheet.Cells[1, 12].Value = "Last Error";

        // Data
        int row = 2;
        foreach (var run in runs)
        {
            worksheet.Cells[row, 1].Value = run.ScraperConfiguration?.Name ?? "Unknown";
            worksheet.Cells[row, 2].Value = run.StartTime.ToString("yyyy-MM-dd HH:mm:ss");
            worksheet.Cells[row, 3].Value = run.EndTime?.ToString("yyyy-MM-dd HH:mm:ss") ?? "Running";
            worksheet.Cells[row, 4].Value = run.Status.ToString();
            worksheet.Cells[row, 5].Value = run.Duration?.TotalMinutes.ToString("F2") ?? "N/A";
            worksheet.Cells[row, 6].Value = run.ItemsFound;
            worksheet.Cells[row, 7].Value = run.ItemsAdded + run.ItemsUpdated;
            worksheet.Cells[row, 8].Value = run.ItemsAdded;
            worksheet.Cells[row, 9].Value = run.ItemsUpdated;
            worksheet.Cells[row, 10].Value = run.ItemsFound - run.ItemsAdded - run.ItemsUpdated;
            worksheet.Cells[row, 11].Value = run.ItemsErrored;
            worksheet.Cells[row, 12].Value = string.IsNullOrEmpty(run.ErrorMessage) ? "None" :
                run.ErrorMessage.Length > 100 ? run.ErrorMessage.Substring(0, 100) + "..." : run.ErrorMessage;
            row++;
        }

        // Auto-fit columns
        worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

        return package.GetAsByteArray();
    }

    public async Task<byte[]> ExportPerformanceReportToPdfAsync(int days = 30, CancellationToken cancellationToken = default)
    {
        var startDate = DateTime.UtcNow.AddDays(-days);
        var runs = await _scraperRunRepository.GetRunsForPeriodAsync(startDate, DateTime.UtcNow);

        using var stream = new MemoryStream();
        var document = new Document(PageSize.A4, 25, 25, 30, 30);
        var writer = PdfWriter.GetInstance(document, stream);

        document.Open();

        // Title
        var titleFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 18);
        var title = new Paragraph($"Scraper Performance Report - Last {days} Days", titleFont);
        title.Alignment = Element.ALIGN_CENTER;
        document.Add(title);

        document.Add(new Paragraph("\n"));

        // Summary statistics
        var totalRuns = runs.Count;
        var successfulRuns = runs.Count(r => r.Status == ScraperRunStatus.Completed);
        var failedRuns = runs.Count(r => r.Status == ScraperRunStatus.Failed);
        var totalItemsFound = runs.Sum(r => r.ItemsFound);
        var totalItemsAdded = runs.Sum(r => r.ItemsAdded);
        var totalItemsUpdated = runs.Sum(r => r.ItemsUpdated);

        var headerFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 12);
        var normalFont = FontFactory.GetFont(FontFactory.HELVETICA, 10);

        document.Add(new Paragraph("Summary Statistics", headerFont));
        document.Add(new Paragraph($"Total Runs: {totalRuns}", normalFont));
        document.Add(new Paragraph($"Successful Runs: {successfulRuns} ({(totalRuns > 0 ? successfulRuns * 100.0 / totalRuns : 0):F1}%)", normalFont));
        document.Add(new Paragraph($"Failed Runs: {failedRuns} ({(totalRuns > 0 ? failedRuns * 100.0 / totalRuns : 0):F1}%)", normalFont));
        document.Add(new Paragraph($"Total Items Found: {totalItemsFound:N0}", normalFont));
        document.Add(new Paragraph($"Total Items Added: {totalItemsAdded:N0}", normalFont));
        document.Add(new Paragraph($"Total Items Updated: {totalItemsUpdated:N0}", normalFont));

        document.Add(new Paragraph("\n"));

        // Performance by scraper
        var scraperStats = runs.GroupBy(r => r.ScraperConfiguration?.Name ?? "Unknown")
            .Select(g => new
            {
                Name = g.Key,
                TotalRuns = g.Count(),
                SuccessRate = g.Count(r => r.Status == ScraperRunStatus.Completed) * 100.0 / g.Count(),
                AvgDuration = g.Where(r => r.Duration.HasValue).Average(r => r.Duration!.Value.TotalMinutes),
                TotalItems = g.Sum(r => r.ItemsFound)
            }).ToList();

        document.Add(new Paragraph("Performance by Scraper", headerFont));
        foreach (var stat in scraperStats)
        {
            document.Add(new Paragraph($"{stat.Name}: {stat.TotalRuns} runs, {stat.SuccessRate:F1}% success, {stat.AvgDuration:F1} min avg, {stat.TotalItems:N0} items", normalFont));
        }

        document.Close();
        return stream.ToArray();
    }

    // Import operations
    public async Task<ScraperImportResultDto> ImportScraperConfigurationsFromFileAsync(byte[] fileContent, bool overwriteExisting, string userId, CancellationToken cancellationToken = default)
    {
        var json = System.Text.Encoding.UTF8.GetString(fileContent);
        var configurations = JsonSerializer.Deserialize<List<ScraperConfigurationDto>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            Converters =
            {
                new DTOs.Scrapers.ResilientExtractionModeConverter(),
                new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)
            }
        });

        if (configurations == null || !configurations.Any())
        {
            throw new ArgumentException("No valid configurations found in file");
        }

        var exportDtos = configurations.Select(c => new ScraperConfigurationExportDto
        {
            Name = c.Name,
            Description = c.Description,
            TargetUrl = c.TargetUrl,
            ScheduleCron = c.ScheduleCron,
            IntervalMinutes = c.IntervalMinutes,
            // Strongly-typed Crawl4AI configuration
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
            IsActive = c.IsActive
        });

        var request = new ScraperConfigurationImportRequest
        {
            Configurations = exportDtos,
            OverwriteExisting = overwriteExisting
        };

        return await ImportScraperConfigurationsAsync(request, userId);
    }

    public async Task<ScraperImportResultDto> ImportScraperConfigurationsAsync(ScraperConfigurationImportRequest request, string userId, CancellationToken cancellationToken = default)
    {
        var result = new ScraperImportResultDto
        {
            TotalConfigurations = request.Configurations.Count(),
            SuccessfulImports = 0,
            FailedImports = new List<FailedImportDto>()
        };

        foreach (var config in request.Configurations)
        {
            try
            {
                // Check if scraper with same name exists
                var existingScraper = await _scraperRepository.GetScraperByNameAsync(config.Name);

                if (existingScraper != null && !request.OverwriteExisting)
                {
                    result.FailedImports.Add(new FailedImportDto
                    {
                        ConfigurationName = config.Name,
                        Error = "Scraper with same name already exists"
                    });
                    continue;
                }

                ScraperConfiguration scraper;
                if (existingScraper != null && request.OverwriteExisting)
                {
                    // Update existing
                    existingScraper.Description = config.Description;
                    existingScraper.TargetUrl = config.TargetUrl;
                    existingScraper.ScheduleCron = config.ScheduleCron;
                    existingScraper.IntervalMinutes = config.IntervalMinutes;
                    // Update strongly-typed Crawl4AI configuration
                    existingScraper.BrowserConfig = config.BrowserConfig;
                    existingScraper.Config = config.Config;
                    existingScraper.DiscoveryConfig = config.DiscoveryConfig;
                    existingScraper.DomainConfig = config.DomainConfig;
                    existingScraper.ExtractionConfig = config.ExtractionConfig;
                    existingScraper.IntelligentScrapingEnabled = config.IntelligentScrapingEnabled;
                    existingScraper.DataType = config.DataType;
                    existingScraper.AutoCreateBoatModels = config.AutoCreateBoatModels;
                    existingScraper.BoatSpecsEnabled = config.BoatSpecsEnabled;
                    existingScraper.SpecsTargetSites = config.SpecsTargetSites;
                    existingScraper.BoatSpecsSchema = config.BoatSpecsSchema;
                    existingScraper.BoatSpecsDataType = config.BoatSpecsDataType;
                    existingScraper.IsActive = config.IsActive;
                    existingScraper.UpdatedAt = DateTime.UtcNow;
                    existingScraper.UpdatedBy = userId;

                    scraper = await _scraperRepository.UpdateAsync(existingScraper);
                }
                else
                {
                    // Create new
                    scraper = new ScraperConfiguration
                    {
                        Name = config.Name,
                        Description = config.Description,
                        TargetUrl = config.TargetUrl,
                        ScheduleCron = config.ScheduleCron,
                        IntervalMinutes = config.IntervalMinutes,
                        // Strongly-typed Crawl4AI configuration
                        BrowserConfig = config.BrowserConfig,
                        Config = config.Config,
                        DiscoveryConfig = config.DiscoveryConfig,
                        DomainConfig = config.DomainConfig,
                        ExtractionConfig = config.ExtractionConfig,
                        IntelligentScrapingEnabled = config.IntelligentScrapingEnabled,
                        DataType = config.DataType,
                        AutoCreateBoatModels = config.AutoCreateBoatModels,
                        BoatSpecsEnabled = config.BoatSpecsEnabled,
                        SpecsTargetSites = config.SpecsTargetSites,
                        BoatSpecsSchema = config.BoatSpecsSchema,
                        BoatSpecsDataType = config.BoatSpecsDataType,
                        IsActive = config.IsActive,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                        CreatedBy = userId,
                        UpdatedBy = userId
                    };

                    scraper = await _scraperRepository.AddAsync(scraper);
                }

                result.SuccessfulImports++;
                _logger.LogInformation("Successfully imported scraper configuration: {Name}", config.Name);
            }
            catch (Exception ex)
            {
                result.FailedImports.Add(new FailedImportDto
                {
                    ConfigurationName = config.Name,
                    Error = ex.Message
                });
                _logger.LogError(ex, "Failed to import scraper configuration: {Name}", config.Name);
            }
        }

        return result;
    }

    // Templates
    public List<ScraperTemplateDto> GetScraperTemplates()
    {
        return new List<ScraperTemplateDto>
        {
            new ScraperTemplateDto
            {
                Name = "YachtWorld Template",
                Description = "Template for YachtWorld scraper configuration - uses strongly-typed Crawl4AI properties",
                ConfigurationJson = "{}",
                SupportedFeatures = new List<string> { "BrowserConfig", "CrawlerRunConfig", "ExtractionConfig" }
            },
            new ScraperTemplateDto
            {
                Name = "Boat Trader Template",
                Description = "Template for Boat Trader scraper configuration - uses strongly-typed Crawl4AI properties",
                ConfigurationJson = "{}",
                SupportedFeatures = new List<string> { "BrowserConfig", "CrawlerRunConfig", "ExtractionConfig" }
            }
        };
    }

    // Activity Logs
    public IQueryable<ScraperActivityLog> GetActivityLogsQuery()
    {
        return _context.ScraperActivityLogs.AsQueryable();
    }
}
