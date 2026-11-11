namespace SailNexus.Services.Llm.Observability;

/// <summary>
/// Mutable singleton that the consumer service writes its operational
/// observability hooks into so the diagnostics endpoint can read them
/// without reaching into the consumer's private state.
///
/// <para>
/// Every field is best-effort and lock-free — single-writer / many-readers.
/// Stale reads are acceptable; the diagnostics endpoint refreshes on every
/// hit.
/// </para>
/// </summary>
public interface ILlmActivityConsumerProbe
{
    /// <summary>Consumer name (machine + pid) used for XREADGROUP claims.</summary>
    string ConsumerName { get; }

    /// <summary>Wall-clock time the last topology seed completed.</summary>
    DateTime? LastTopologySeedAtUtc { get; }

    /// <summary>Number of LlmServer rows pulled in the last topology seed.</summary>
    int LastTopologyServerCount { get; }

    /// <summary>Roll-up buckets pending flush (in-memory).</summary>
    int RollupPendingCount { get; }

    /// <summary>Whether the consumer's main read loop has exited.</summary>
    bool MainLoopRunning { get; }

    /// <summary>Last exception message from the housekeeping loop (best effort).</summary>
    string? LastHousekeepingError { get; }

    // ── writers (consumer only) ────────────────────────────────────────
    void RecordTopologySeed(int serverCount);
    void RecordRollupPending(int count);
    void RecordHousekeepingError(string? message);
    void MarkMainLoopRunning(bool running);
}

public sealed class LlmActivityConsumerProbe : ILlmActivityConsumerProbe
{
    public string ConsumerName { get; }
    public DateTime? LastTopologySeedAtUtc { get; private set; }
    public int LastTopologyServerCount { get; private set; }
    public int RollupPendingCount { get; private set; }
    public bool MainLoopRunning { get; private set; }
    public string? LastHousekeepingError { get; private set; }

    public LlmActivityConsumerProbe()
    {
        ConsumerName = $"{Environment.MachineName}-{Environment.ProcessId}";
    }

    public void RecordTopologySeed(int serverCount)
    {
        LastTopologyServerCount = serverCount;
        LastTopologySeedAtUtc = DateTime.UtcNow;
    }

    public void RecordRollupPending(int count) => RollupPendingCount = count;
    public void RecordHousekeepingError(string? message) => LastHousekeepingError = message;
    public void MarkMainLoopRunning(bool running) => MainLoopRunning = running;
}
