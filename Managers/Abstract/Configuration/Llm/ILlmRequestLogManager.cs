// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 1 — LLM family).
// Owns LlmRequestLog rows — every prompt/response audit row. Both the
// .NET activity-stream consumer and Python audit POST upsert through
// BatchInsertLlmRequestLogsAsync, so the read + stat surfaces sit
// alongside the write surface for cohesion.
//
// Method count (11) intentionally exceeds the ≤8 guideline — see
// T-0688.yaml LLM-family completion note.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration.Llm;

public interface ILlmRequestLogManager
{
    Task<LlmRequestLogPagedResponse> GetLlmRequestLogsAsync(LlmRequestLogQueryParams query, CancellationToken cancellationToken = default);

    Task<LlmRequestLog?> GetLlmRequestLogAsync(long id, CancellationToken cancellationToken = default);

    Task<List<LlmRequestLog>> GetRecentLlmRequestLogsAsync(int count, CancellationToken cancellationToken = default);

    Task<int> BatchInsertLlmRequestLogsAsync(List<CreateLlmRequestLogRequest> logs, CancellationToken cancellationToken = default);

    Task<int> CleanupOldLlmRequestLogsAsync(int retentionDays, CancellationToken cancellationToken = default);

    Task<int> ClearAllLlmRequestLogsAsync(CancellationToken cancellationToken = default);

    Task<LlmOverallStatsDto> GetLlmOverallStatsAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);

    Task<LlmServerStatsDto?> GetLlmServerStatsAsync(int serverId, DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);

    Task<List<string>> GetDistinctLlmModelsAsync(CancellationToken cancellationToken = default);

    Task<List<string>> GetDistinctLlmOperationTypesAsync(CancellationToken cancellationToken = default);

    Task<List<string>> GetDistinctLlmErrorCodesAsync(CancellationToken cancellationToken = default);
}
