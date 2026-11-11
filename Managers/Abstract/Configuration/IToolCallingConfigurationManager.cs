// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 2 — Config family).
// Owns the ToolCallingConfiguration row used by the LLM tool-routing layer
// to decide which search providers / domains a model is allowed to call.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration;

public interface IToolCallingConfigurationManager
{
    Task<ToolCallingConfiguration> GetToolCallingConfigurationAsync(CancellationToken cancellationToken = default);

    Task<ToolCallingConfiguration> UpdateToolCallingConfigurationAsync(UpdateToolCallingConfigurationRequest request, string? userName, CancellationToken cancellationToken = default);

    Task<ToolCallingConfiguration> ResetToolCallingConfigurationAsync(string? userName, CancellationToken cancellationToken = default);
}
