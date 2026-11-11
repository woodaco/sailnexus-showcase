// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 1 — LLM family).
// Owns the global LlmConfiguration row (model names are derived from
// routing chains, so this surface focuses on token budget / temperature /
// timeout / routing-strategy fields).

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration.Llm;

public interface ILlmConfigurationManager
{
    Task<LlmConfiguration> GetLlmConfigurationAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns null if DB unavailable — used on Python startup before schema is ready.</summary>
    Task<LlmConfiguration?> GetLlmConfigurationSafeAsync(CancellationToken cancellationToken = default);

    Task<LlmConfiguration> UpdateLlmConfigurationAsync(UpdateLlmConfigurationRequest request, CancellationToken cancellationToken = default);

    Task<LlmConfiguration> ResetLlmConfigurationAsync(CancellationToken cancellationToken = default);
}
