namespace SailNexus.DTOs.Llm;

/// <summary>
/// Capability bitmask mirroring the Python
/// <c>scraper_service/transport/capability.py::LlmCapability</c> enum.
/// Sent via the <c>X-Llm-Capability</c> header so the router filters
/// eligible workers by whether their <c>LlmServerModelConfig.ModelType</c>
/// exposes the required capability.
/// </summary>
public enum LlmCapability
{
    None = 0,
    TextGeneration = 1,
    Embedding = 2,
    Vision = 4,
    ToolCalling = 8,
}

/// <summary>
/// Priority tier used by the Python router's per-server priority queue.
/// Interactive requests always drain before batch on the same worker.
/// Sent via the <c>X-Llm-Priority</c> header.
/// </summary>
public enum RequestPriority
{
    Interactive = 1, // Bosun RAG, user-facing search/recommendations, vision UI
    Batch = 2,       // Fixture extraction, image analysis, embedding batch
}

/// <summary>
/// Router envelope — carried as HTTP headers on requests from
/// <c>PythonLlmClientHttp.CreateRequestWithAuth</c> (the shared helper
/// used by the four narrow Python-LLM clients) to the Python router.
/// Lets the router apply
/// capability-filtering, priority-queue ordering, and a deadline for
/// failover attempts.
/// </summary>
public readonly record struct LlmRequestEnvelope(
    LlmCapability Capability,
    RequestPriority Priority,
    int DeadlineMs);
