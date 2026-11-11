// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 1 — LLM family).
// Owns LlmProvider CRUD plus per-provider model rows (LlmProviderModel —
// the OpenAI/Anthropic/etc. cloud model catalog). Kept on one interface
// because the provider+model surface is cohesive (a provider without its
// model list is useless to the router).
//
// Method count (11) intentionally exceeds the ≤8 guideline — see T-0688.yaml
// LLM-family completion note.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration.Llm;

public interface ILlmProviderManager
{
    Task<List<LlmProvider>> GetAllLlmProvidersAsync(CancellationToken cancellationToken = default);

    Task<LlmProvider?> GetLlmProviderAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Returns the provider with IsDefault=true, falling back to the lowest priority row.</summary>
    Task<LlmProvider?> GetDefaultLlmProviderAsync(CancellationToken cancellationToken = default);

    Task<LlmProvider> CreateLlmProviderAsync(CreateLlmProviderRequest request, CancellationToken cancellationToken = default);

    Task<LlmProvider> UpdateLlmProviderAsync(int id, UpdateLlmProviderRequest request, CancellationToken cancellationToken = default);

    Task DeleteLlmProviderAsync(int id, CancellationToken cancellationToken = default);

    Task<bool> LlmProviderNameExistsAsync(string name, int? excludeId = null, CancellationToken cancellationToken = default);

    /// <summary>Sets the given provider as default and unsets any existing default in one transaction.</summary>
    Task<LlmProvider> SetDefaultLlmProviderAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Returns enabled providers with API keys already decrypted for Python service consumption.</summary>
    Task<List<LlmProvider>> GetEnabledLlmProvidersForPythonAsync(CancellationToken cancellationToken = default);

    Task<LlmProviderModel> UpsertLlmProviderModelAsync(int providerId, UpsertLlmProviderModelRequest request, CancellationToken cancellationToken = default);

    Task DeleteLlmProviderModelAsync(int providerId, int modelId, CancellationToken cancellationToken = default);

    Task<List<LlmProviderModel>> GetLlmProviderModelsAsync(int providerId, CancellationToken cancellationToken = default);
}
