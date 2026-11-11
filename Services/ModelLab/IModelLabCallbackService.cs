using SailNexus.DTOs.ModelLab;

namespace SailNexus.Services.ModelLab;

/// <summary>
/// Python → .NET callback application surface. Persists per-model
/// results, links <c>LlmUsageRecord</c> rows for cost/token accounting,
/// and broadcasts the terminal run-complete event over SignalR.
/// </summary>
public interface IModelLabCallbackService
{
    Task ApplyReportCallbackAsync(ModelLabReportCallbackDto report, CancellationToken ct = default);
}
