namespace SailNexus.Services.Configuration;

/// <summary>
/// Tests every enabled LLM server during startup (and on operator demand),
/// records health status, and syncs each server's installed models into
/// <c>LlmServerModelConfig</c>.
/// </summary>
public interface ILlmServerRegistrationService
{
    /// <summary>
    /// Probes each enabled server in parallel, updates health rows, then
    /// upserts every discovered model into <c>LlmServerModelConfig</c>.
    /// Boot-gate aware: failures during a configured grace window are
    /// downgraded from WARN to INFO so a half-warmed managed instance
    /// doesn't trip the operator's alerting.
    /// </summary>
    Task<ServerModelRegistrationResult> TestServersAndRegisterModelsAsync(CancellationToken ct = default);
}
