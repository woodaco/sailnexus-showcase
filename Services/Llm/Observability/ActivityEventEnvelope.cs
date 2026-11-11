using System.Text.Json;

namespace SailNexus.Services.Llm.Observability;

/// <summary>
/// Wire shape of one event flowing across the <c>llm:activity</c> Redis
/// stream — mirror of the Python ``activity_publisher`` envelope.
/// Schema version 1.
///
/// <para>
/// <see cref="Payload"/> is kind-specific. Consumers should switch on
/// <see cref="Kind"/> and deserialize the JSON object into the matching
/// strongly-typed shape.
/// </para>
/// <para>
/// Payload is a <see cref="JsonElement"/> (a cloned, independent value)
/// rather than a <see cref="JsonDocument"/>. A held JsonDocument has an
/// owning buffer that the serializer pipeline can dispose mid-write — when
/// the same envelope is referenced from both the global ring and a
/// per-server ring (and again from a snapshot already handed to an HTTP
/// response), a disposal anywhere along that chain throws
/// <c>ObjectDisposedException</c> on the next serialize and ASP.NET
/// reports 406 "No output formatter". A cloned JsonElement owns its own
/// internal buffer that nothing external can release — only the GC.
/// </para>
/// </summary>
public sealed record ActivityEventEnvelope(
    string Version,
    string EventId,
    long TimestampNs,
    DateTime OccurredAt,
    string Kind,
    int? ServerId,
    string? RequestId,
    JsonElement Payload);

/// <summary>
/// Wire-stable kind values — must match Python
/// <c>ActivityEventKind</c>.
/// </summary>
public static class ActivityEventKinds
{
    public const string RequestQueued = "request_queued";
    public const string RequestChosen = "request_chosen";
    public const string RequestStarted = "request_started";
    public const string TokenChunk = "token_chunk";
    public const string ToolCallStarted = "tool_call_started";
    public const string ToolCallCompleted = "tool_call_completed";
    public const string RequestCompleted = "request_completed";
    public const string RequestFailed = "request_failed";
    public const string RequestCancelled = "request_cancelled";
    public const string ServerStateChanged = "server_state_changed";
    public const string ServerLoadUpdate = "server_load_update";
    public const string CircuitTripped = "circuit_tripped";
    public const string CircuitClosed = "circuit_closed";
    public const string ModelLoading = "model_loading";
    public const string ModelReady = "model_ready";

    public static bool IsTerminal(string kind) =>
        kind == RequestCompleted || kind == RequestFailed || kind == RequestCancelled;
}
