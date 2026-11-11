// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 1 — LLM family).
// Owns the ModelTypeRoute table — the per-model-type routing chain
// (TextGeneration / Embedding / Vision → ordered list of local servers or
// cloud providers + model ids). UpdateModelTypeRoutesAsync also rewrites
// the derived ModelName / EmbeddingModelName / VisionModelName fields on
// LlmConfiguration so the global config stays in sync with the chain.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration.Llm;

public interface ILlmModelRouteManager
{
    Task<List<ModelTypeRoute>> GetAllModelTypeRoutesAsync(CancellationToken cancellationToken = default);

    Task<List<ModelTypeRoute>> GetModelTypeRoutesAsync(LlmModelType modelType, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replace the entire routing chain for a model type. Deletes existing
    /// routes for the type and inserts new ones with priority = index + 1.
    /// </summary>
    Task<List<ModelTypeRoute>> UpdateModelTypeRoutesAsync(LlmModelType modelType, List<ModelTypeRouteEntry> entries, CancellationToken cancellationToken = default);
}
