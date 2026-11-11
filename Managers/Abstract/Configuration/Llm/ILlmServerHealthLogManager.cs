// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 1 — LLM family).
// Owns LlmServerHealthLog rows — the per-server time-series Python pushes
// every ~30s. Separate from ILlmServerManager because the log table is
// append-only telemetry, not server-entity mutation.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration.Llm;

public interface ILlmServerHealthLogManager
{
    Task<int> BatchInsertLlmServerHealthLogsAsync(List<CreateLlmServerHealthLogRequest> logs, CancellationToken cancellationToken = default);

    Task<List<LlmServerHealthLog>> GetServerHealthHistoryAsync(int serverId, DateTime startDate, DateTime endDate, int limit, CancellationToken cancellationToken = default);

    Task<int> CleanupOldHealthLogsAsync(int retentionDays, CancellationToken cancellationToken = default);
}
