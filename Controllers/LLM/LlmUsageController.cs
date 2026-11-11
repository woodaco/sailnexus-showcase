using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Models.Configuration;

namespace SailNexus.Controllers.LLM;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmUsageController : ControllerBase
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<LlmUsageController> _logger;

    public LlmUsageController(
        SailboatNexusContext context,
        ILogger<LlmUsageController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpGet("analytics")]
    public async Task<ActionResult<ApiResponse<UsageAnalyticsResponseDto>>> GetUsageAnalytics(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var start = startDate ?? DateTime.UtcNow.AddDays(-30);
            var end = endDate?.AddDays(1) ?? DateTime.UtcNow.AddDays(1); // Include end date

            var records = await _context.LlmUsageRecords
                .Include(r => r.Provider)
                .Where(r => r.CreatedAt >= start && r.CreatedAt < end)
                .ToListAsync(cancellationToken);

            // Calculate summary
            var summary = new UsageSummaryDto
            {
                TotalRequests = records.Count,
                SuccessfulRequests = records.Count(r => r.Success),
                FailedRequests = records.Count(r => !r.Success),
                SuccessRate = records.Count > 0
                    ? (decimal)records.Count(r => r.Success) / records.Count * 100
                    : 0,
                TotalPromptTokens = records.Sum(r => r.PromptTokens),
                TotalCompletionTokens = records.Sum(r => r.CompletionTokens),
                TotalTokens = records.Sum(r => r.TotalTokens),
                TotalInputCost = records.Sum(r => r.InputCost),
                TotalOutputCost = records.Sum(r => r.OutputCost),
                TotalCost = records.Sum(r => r.TotalCost),
                AverageDurationMs = records.Count > 0
                    ? (decimal)records.Average(r => r.DurationMs)
                    : 0,
                AverageCostPerRequest = records.Count > 0
                    ? records.Sum(r => r.TotalCost) / records.Count
                    : 0
            };

            // Group by provider
            var byProvider = records
                .GroupBy(r => r.ProviderId)
                .Select(g => new ProviderUsageSummaryDto
                {
                    ProviderId = g.Key,
                    ProviderName = g.First().Provider?.Name ?? "Unknown",
                    ProviderType = g.First().Provider?.ProviderType.ToString() ?? "Unknown",
                    TotalRequests = g.Count(),
                    SuccessfulRequests = g.Count(r => r.Success),
                    FailedRequests = g.Count(r => !r.Success),
                    // GroupBy result always has >= 1 element — divide directly.
                    SuccessRate = (decimal)g.Count(r => r.Success) / g.Count() * 100,
                    TotalPromptTokens = g.Sum(r => r.PromptTokens),
                    TotalCompletionTokens = g.Sum(r => r.CompletionTokens),
                    TotalTokens = g.Sum(r => r.TotalTokens),
                    TotalInputCost = g.Sum(r => r.InputCost),
                    TotalOutputCost = g.Sum(r => r.OutputCost),
                    TotalCost = g.Sum(r => r.TotalCost),
                    AverageDurationMs = (decimal)g.Average(r => r.DurationMs),
                    AverageCostPerRequest = g.Sum(r => r.TotalCost) / g.Count()
                })
                .OrderByDescending(p => p.TotalCost)
                .ToList();

            // Group by model
            var byModel = records
                .GroupBy(r => new { r.ProviderId, r.ModelId })
                .Select(g => new ModelUsageSummaryDto
                {
                    ProviderId = g.Key.ProviderId,
                    ProviderName = g.First().Provider?.Name ?? "Unknown",
                    ModelId = g.Key.ModelId,
                    TotalRequests = g.Count(),
                    SuccessfulRequests = g.Count(r => r.Success),
                    FailedRequests = g.Count(r => !r.Success),
                    // GroupBy result always has >= 1 element — divide directly.
                    SuccessRate = (decimal)g.Count(r => r.Success) / g.Count() * 100,
                    TotalPromptTokens = g.Sum(r => r.PromptTokens),
                    TotalCompletionTokens = g.Sum(r => r.CompletionTokens),
                    TotalTokens = g.Sum(r => r.TotalTokens),
                    TotalInputCost = g.Sum(r => r.InputCost),
                    TotalOutputCost = g.Sum(r => r.OutputCost),
                    TotalCost = g.Sum(r => r.TotalCost),
                    AverageDurationMs = (decimal)g.Average(r => r.DurationMs),
                    AverageCostPerRequest = g.Sum(r => r.TotalCost) / g.Count()
                })
                .OrderByDescending(m => m.TotalCost)
                .ToList();

            // Daily usage
            var dailyUsage = records
                .GroupBy(r => r.CreatedAt.Date)
                .Select(g => new DailyUsageDto
                {
                    Date = g.Key,
                    Requests = g.Count(),
                    SuccessfulRequests = g.Count(r => r.Success),
                    FailedRequests = g.Count(r => !r.Success),
                    PromptTokens = g.Sum(r => r.PromptTokens),
                    CompletionTokens = g.Sum(r => r.CompletionTokens),
                    TotalTokens = g.Sum(r => r.TotalTokens),
                    InputCost = g.Sum(r => r.InputCost),
                    OutputCost = g.Sum(r => r.OutputCost),
                    TotalCost = g.Sum(r => r.TotalCost)
                })
                .OrderBy(d => d.Date)
                .ToList();

            return Ok(ApiResponse<UsageAnalyticsResponseDto>.Ok(new UsageAnalyticsResponseDto
            {
                Summary = summary,
                ByProvider = byProvider,
                ByModel = byModel,
                DailyUsage = dailyUsage,
                StartDate = start,
                EndDate = end.AddDays(-1) // Undo the inclusive end date adjustment
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving usage analytics");
            return StatusCode(500, ApiResponse<UsageAnalyticsResponseDto>.InternalError("Failed to retrieve usage analytics"));
        }
    }

    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<UsageSummaryDto>>> GetUsageSummary(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] int? providerId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var start = startDate ?? DateTime.UtcNow.AddDays(-30);
            var end = endDate?.AddDays(1) ?? DateTime.UtcNow.AddDays(1);

            var query = _context.LlmUsageRecords
                .Where(r => r.CreatedAt >= start && r.CreatedAt < end);

            if (providerId.HasValue)
            {
                query = query.Where(r => r.ProviderId == providerId.Value);
            }

            var records = await query.ToListAsync(cancellationToken);

            var summary = new UsageSummaryDto
            {
                TotalRequests = records.Count,
                SuccessfulRequests = records.Count(r => r.Success),
                FailedRequests = records.Count(r => !r.Success),
                SuccessRate = records.Count > 0
                    ? (decimal)records.Count(r => r.Success) / records.Count * 100
                    : 0,
                TotalPromptTokens = records.Sum(r => r.PromptTokens),
                TotalCompletionTokens = records.Sum(r => r.CompletionTokens),
                TotalTokens = records.Sum(r => r.TotalTokens),
                TotalInputCost = records.Sum(r => r.InputCost),
                TotalOutputCost = records.Sum(r => r.OutputCost),
                TotalCost = records.Sum(r => r.TotalCost),
                AverageDurationMs = records.Count > 0
                    ? (decimal)records.Average(r => r.DurationMs)
                    : 0,
                AverageCostPerRequest = records.Count > 0
                    ? records.Sum(r => r.TotalCost) / records.Count
                    : 0
            };

            return Ok(ApiResponse<UsageSummaryDto>.Ok(summary));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving usage summary");
            return StatusCode(500, ApiResponse<UsageSummaryDto>.InternalError("Failed to retrieve usage summary"));
        }
    }

    [HttpGet("export")]
    public async Task<IActionResult> ExportUsageData(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] string format = "csv",
        CancellationToken cancellationToken = default)
    {
        try
        {
            var start = startDate ?? DateTime.UtcNow.AddDays(-30);
            var end = endDate?.AddDays(1) ?? DateTime.UtcNow.AddDays(1);

            var records = await _context.LlmUsageRecords
                .Include(r => r.Provider)
                .Where(r => r.CreatedAt >= start && r.CreatedAt < end)
                .OrderBy(r => r.CreatedAt)
                .ToListAsync(cancellationToken);

            if (format.ToLower() == "csv")
            {
                var csv = new System.Text.StringBuilder();
                csv.AppendLine("Date,Provider,Model,Operation Type,Prompt Tokens,Completion Tokens,Total Tokens,Input Cost,Output Cost,Total Cost,Duration (ms),Success,Error Message");

                foreach (var record in records)
                {
                    csv.AppendLine($"{record.CreatedAt:yyyy-MM-dd HH:mm:ss},{EscapeCsv(record.Provider?.Name ?? "Unknown")},{EscapeCsv(record.ModelId)},{EscapeCsv(record.OperationType)},{record.PromptTokens},{record.CompletionTokens},{record.TotalTokens},{record.InputCost:F6},{record.OutputCost:F6},{record.TotalCost:F6},{record.DurationMs},{record.Success},{EscapeCsv(record.ErrorMessage ?? "")}");
                }

                var bytes = System.Text.Encoding.UTF8.GetBytes(csv.ToString());
                return File(bytes, "text/csv", $"llm-usage-{start:yyyy-MM-dd}-to-{end.AddDays(-1):yyyy-MM-dd}.csv");
            }

            return BadRequest(ApiResponse<object>.ValidationError("Unsupported format. Use 'csv'."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting usage data");
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to export usage data"));
        }
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }
}


public class UsageSummaryDto
{
    public int TotalRequests { get; set; }
    public int SuccessfulRequests { get; set; }
    public int FailedRequests { get; set; }
    public decimal SuccessRate { get; set; }
    public int TotalPromptTokens { get; set; }
    public int TotalCompletionTokens { get; set; }
    public int TotalTokens { get; set; }
    public decimal TotalInputCost { get; set; }
    public decimal TotalOutputCost { get; set; }
    public decimal TotalCost { get; set; }
    public decimal AverageDurationMs { get; set; }
    public decimal AverageCostPerRequest { get; set; }
}

public class ProviderUsageSummaryDto : UsageSummaryDto
{
    public int ProviderId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string ProviderType { get; set; } = string.Empty;
}

public class ModelUsageSummaryDto : UsageSummaryDto
{
    public int ProviderId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string ModelId { get; set; } = string.Empty;
}

public class DailyUsageDto
{
    public DateTime Date { get; set; }
    public int Requests { get; set; }
    public int SuccessfulRequests { get; set; }
    public int FailedRequests { get; set; }
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int TotalTokens { get; set; }
    public decimal InputCost { get; set; }
    public decimal OutputCost { get; set; }
    public decimal TotalCost { get; set; }
}

public class UsageAnalyticsResponseDto
{
    public UsageSummaryDto Summary { get; set; } = new();
    public List<ProviderUsageSummaryDto> ByProvider { get; set; } = new();
    public List<ModelUsageSummaryDto> ByModel { get; set; } = new();
    public List<DailyUsageDto> DailyUsage { get; set; } = new();
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}

