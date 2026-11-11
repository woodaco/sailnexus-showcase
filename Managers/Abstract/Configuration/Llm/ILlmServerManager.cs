// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 1 — LLM family).
// Owns LlmServer (local llama-server / Ollama / managed-LLM container
// records) — CRUD + lifecycle + the read-side surface Python's bootstrap
// and health/metrics ingestion need.
//
// Method count (12) intentionally exceeds the ≤8 guideline — splitting
// CRUD from health/metrics writes would force LlmServerOperationsController
// and the managed-LLM reconciler to take two deps for one entity. See
// T-0688.yaml LLM-family completion note.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration.Llm;

public interface ILlmServerManager
{
    Task<List<LlmServer>> GetAllLlmServersAsync(CancellationToken cancellationToken = default);

    Task<LlmServer?> GetLlmServerAsync(int id, CancellationToken cancellationToken = default);

    Task<LlmServer> CreateLlmServerAsync(CreateLlmServerRequest request, CancellationToken cancellationToken = default);

    Task<LlmServer> UpdateLlmServerAsync(int id, UpdateLlmServerRequest request, CancellationToken cancellationToken = default);

    Task DeleteLlmServerAsync(int id, CancellationToken cancellationToken = default);

    Task<bool> LlmServerUrlExistsAsync(string url, int? excludeId = null, CancellationToken cancellationToken = default);

    Task UpdateLlmServerHealthAsync(int id, bool isHealthy, double responseTimeMs, List<string>? loadedModels, CancellationToken cancellationToken = default);

    Task<LlmServer> UpdateLlmServerMetricsAsync(int id, UpdateLlmServerMetricsRequest request, CancellationToken cancellationToken = default);

    Task<List<LlmServer>> GetEnabledLlmServersForPythonAsync(CancellationToken cancellationToken = default);

    Task<int> BatchUpdateServerHealthAsync(List<BatchHealthUpdateItem> healthUpdates, CancellationToken cancellationToken = default);

    Task<LlmServer> ToggleServerMaintenanceModeAsync(int id, CancellationToken cancellationToken = default);

    Task<List<LlmServer>> AddDiscoveredServersAsync(List<AddDiscoveredServerRequest> servers, CancellationToken cancellationToken = default);
}
