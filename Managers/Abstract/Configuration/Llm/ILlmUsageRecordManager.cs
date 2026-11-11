// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 1 — LLM family).
// Owns LlmUsageRecord — per-call cost-tracking rows for cloud providers
// (input/output tokens × InputCostPer1k/OutputCostPer1k → total cost).
// Distinct from ILlmRequestLogManager: usage records are the billing
// system; request logs are the prompt-audit system.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration.Llm;

public interface ILlmUsageRecordManager
{
    Task<LlmUsageRecord> RecordLlmUsageAsync(int providerId, string modelId, string operationType,
        int promptTokens, int completionTokens, long durationMs, bool success, string? errorMessage = null,
        string? requestId = null, int? userId = null, CancellationToken cancellationToken = default);

    Task<(List<LlmUsageRecord> Records, int TotalCount)> GetLlmUsageRecordsAsync(
        int? providerId = null, string? modelId = null, int? userId = null,
        DateTime? startDate = null, DateTime? endDate = null,
        int skip = 0, int take = 50, CancellationToken cancellationToken = default);

    Task<LlmUsageSummaryDto> GetLlmUsageSummaryAsync(DateTime startDate, DateTime endDate,
        int? providerId = null, int? userId = null, CancellationToken cancellationToken = default);

    Task<int> CleanupOldLlmUsageRecordsAsync(int retentionDays);
}
