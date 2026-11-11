using SailNexus.DTOs.Configuration;

namespace SailNexus.Services.Configuration;

/// <summary>
/// Tests connectivity to a remote LLM server (llama.cpp / Ollama / OpenAI-compatible)
/// by probing <c>/v1/models</c>, <c>/api/version</c> and <c>/api/tags</c> in parallel.
/// Extracted from <c>LlmServerController</c> during the T-0687 split so the
/// Discovery / Operations / Models controllers can share the probe without
/// any of them owning the helper.
/// </summary>
public interface ILlmServerHealthProbe
{
    Task<ServerTestResult> TestLlmConnectionAsync(string baseUrl, string? apiKey = null, CancellationToken cancellationToken = default);
}
