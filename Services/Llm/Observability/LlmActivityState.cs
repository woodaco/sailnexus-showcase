using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Text.Json;

namespace SailNexus.Services.Llm.Observability;

/// <summary>
/// Thread-safe in-memory aggregator for the LLM activity stream.
///
/// <para>
/// Apply is called from the stream consumer on every event. Read paths
/// (Snapshot/Topology/Server/Replay) come from <see cref="Hubs.LlmActivityHub"/>
/// on connect and from <see cref="Controllers.Llm.LlmActivityController"/>
/// REST endpoints.
/// </para>
///
/// <para>
/// <b>Lock-order contract</b>: when both must be held, <c>_inflightLock</c>
/// is always acquired BEFORE any <c>slot.Lock</c>. Read paths follow the
/// same order. No code path acquires a slot lock and then the inflight
/// lock — this prevents the AB-BA deadlock that the older implementation
/// allowed.
/// </para>
/// </summary>
public sealed class LlmActivityState : ILlmActivityState
{
    private const int InflightCap = 500;
    private const int PerServerRingSize = 50;
    private const int GlobalRingSize = 500;
    // Idempotency window sized to cover the full XAUTOCLAIM redelivery
    // budget (60s) plus headroom under burst load. At 1k events/sec a
    // 16k window covers ~16s of activity; redeliveries land well inside
    // that. Trim runs on every insert so the high-water never exceeds
    // the window.
    private const int IdempotencyWindow = 16_384;

    // ── topology + servers ─────────────────────────────────────
    private readonly ConcurrentDictionary<int, ServerSlot> _servers = new();
    private readonly object _topologyLock = new();
    private IReadOnlyList<LlmServerDescriptor> _topology = Array.Empty<LlmServerDescriptor>();

    // ── inflight set ───────────────────────────────────────────
    private readonly object _inflightLock = new();
    private readonly Dictionary<string, InflightEntry> _inflight = new();

    // ── global event ring ──────────────────────────────────────
    private readonly object _globalRingLock = new();
    private readonly LinkedList<ActivityEventEnvelope> _globalRing = new();

    // ── idempotency ────────────────────────────────────────────
    private readonly object _idempLock = new();
    private readonly LinkedList<string> _seenOrder = new();
    private readonly HashSet<string> _seenSet = new();

    // ── completion log (rolling 60s window for aggregates) ─────
    // Stored as wall-clock ticks via DateTime.UtcNow.Ticks. The window
    // trim runs on every insert and on every read, so the count IS the
    // 60s count (modulo whatever ticked since last read).
    private readonly object _completionLogLock = new();
    private readonly LinkedList<CompletionEntry> _completionLog = new();
    private static readonly TimeSpan CompletionWindow = TimeSpan.FromSeconds(60);

    // Cap to keep memory bounded under pathological burst rates that
    // outpace the window-trim. Beyond this we drop oldest regardless of
    // age — bursty millions/sec is a problem the next layer up should
    // handle, not us.
    private const int CompletionLogCap = 10_000;

    // ── apply ─────────────────────────────────────────────────

    public bool Apply(ActivityEventEnvelope env)
    {
        if (env is null)
            return false;
        if (string.IsNullOrEmpty(env.EventId))
            return false;  // malformed — drop, don't silently mutate state.
        if (!RecordSeen(env.EventId))
            return false; // dedup'd

        // The same envelope can sit in multiple places at once: global ring,
        // per-server ring, and in-flight snapshot/replay results that have
        // already been handed to a serializing HTTP response. Disposing the
        // JsonDocument while any of those still reference it produces
        // ObjectDisposedException on the next serialize → ASP.NET surfaces
        // it as 406 "No output formatter". Ring sizes are bounded (500
        // global, 50 per server) so GC cleans up evicted payloads on its
        // own; we never call Dispose ourselves.
        lock (_globalRingLock)
        {
            _globalRing.AddLast(env);
            while (_globalRing.Count > GlobalRingSize)
                _globalRing.RemoveFirst();
        }

        if (env.ServerId is int sid)
        {
            var slot = _servers.GetOrAdd(sid, id => new ServerSlot(id));
            lock (slot.Lock)
            {
                slot.Ring.AddLast(env);
                while (slot.Ring.Count > PerServerRingSize)
                    slot.Ring.RemoveFirst();
            }
        }

        switch (env.Kind)
        {
            case ActivityEventKinds.RequestQueued:
                ApplyQueued(env);
                break;
            case ActivityEventKinds.RequestChosen:
                ApplyChosen(env);
                break;
            case ActivityEventKinds.RequestStarted:
                ApplyStarted(env);
                break;
            case ActivityEventKinds.TokenChunk:
                ApplyTokenChunk(env);
                break;
            case ActivityEventKinds.RequestCompleted:
                ApplyCompleted(env, failed: false);
                break;
            case ActivityEventKinds.RequestFailed:
            case ActivityEventKinds.RequestCancelled:
                ApplyCompleted(env, failed: true);
                break;
            case ActivityEventKinds.ServerLoadUpdate:
                ApplyLoad(env);
                break;
            case ActivityEventKinds.ServerStateChanged:
                ApplyServerState(env);
                break;
            case ActivityEventKinds.CircuitTripped:
                ApplyCircuit(env, open: true);
                break;
            case ActivityEventKinds.CircuitClosed:
                ApplyCircuit(env, open: false);
                break;
        }

        return true;
    }

    private bool RecordSeen(string eventId)
    {
        lock (_idempLock)
        {
            if (!_seenSet.Add(eventId))
                return false;
            _seenOrder.AddLast(eventId);
            while (_seenOrder.Count > IdempotencyWindow)
            {
                var first = _seenOrder.First!;
                _seenOrder.RemoveFirst();
                _seenSet.Remove(first.Value);
            }
            return true;
        }
    }

    private void ApplyQueued(ActivityEventEnvelope env)
    {
        if (string.IsNullOrEmpty(env.RequestId))
            return;
        var root = env.Payload;
        var entry = new InflightEntry
        {
            RequestId = env.RequestId!,
            ServerId = env.ServerId,
            Caller = GetString(root, "caller"),
            Op = GetString(root, "op"),
            Capability = GetString(root, "capability"),
            Priority = GetString(root, "priority"),
            Model = GetString(root, "model_hint"),
            QueuedAtUtc = env.OccurredAt,
        };
        lock (_inflightLock)
        {
            _inflight[env.RequestId!] = entry;
            EvictExcess();
        }
    }

    private void ApplyChosen(ActivityEventEnvelope env)
    {
        if (string.IsNullOrEmpty(env.RequestId))
            return;
        lock (_inflightLock)
        {
            if (_inflight.TryGetValue(env.RequestId!, out var e))
            {
                e.ServerId = env.ServerId ?? e.ServerId;
                e.UpdatedAt = DateTime.UtcNow;
            }
        }
    }

    private void ApplyStarted(ActivityEventEnvelope env)
    {
        if (string.IsNullOrEmpty(env.RequestId))
            return;
        var root = env.Payload;

        // Lock-order rule: inflight FIRST, slot SECOND.
        lock (_inflightLock)
        {
            if (!_inflight.TryGetValue(env.RequestId!, out var e))
            {
                e = new InflightEntry
                {
                    RequestId = env.RequestId!,
                    ServerId = env.ServerId,
                    QueuedAtUtc = env.OccurredAt,
                };
                _inflight[env.RequestId!] = e;
                EvictExcess();
            }
            e.ServerId = env.ServerId ?? e.ServerId;
            e.StartedAtUtc = env.OccurredAt;
            e.Model = GetString(root, "model") ?? e.Model;
            e.PromptPreview = GetString(root, "prompt_preview") ?? e.PromptPreview;
            e.UpdatedAt = DateTime.UtcNow;
        }

        if (env.ServerId is int sid)
        {
            var slot = _servers.GetOrAdd(sid, id => new ServerSlot(id));
            lock (slot.Lock)
            {
                slot.ActiveCount = Math.Max(slot.ActiveCount + 1, 1);
            }
        }
    }

    private void ApplyTokenChunk(ActivityEventEnvelope env)
    {
        if (string.IsNullOrEmpty(env.RequestId))
            return;
        var root = env.Payload;
        var delta = GetInt(root, "delta") ?? 0;
        var phase = GetString(root, "phase") ?? "output";
        var tps = GetDouble(root, "tps_inst") ?? 0;

        lock (_inflightLock)
        {
            if (_inflight.TryGetValue(env.RequestId!, out var e))
            {
                if (phase == "thinking")
                    e.ThinkingTokens += delta;
                else
                    e.OutputTokens += delta;
                if (e.FirstTokenAtUtc is null)
                    e.FirstTokenAtUtc = env.OccurredAt;
                e.LastTpsInst = tps;
                e.UpdatedAt = DateTime.UtcNow;
            }
        }
    }

    private void ApplyCompleted(ActivityEventEnvelope env, bool failed)
    {
        if (string.IsNullOrEmpty(env.RequestId))
            return;
        int? sid;
        lock (_inflightLock)
        {
            if (_inflight.Remove(env.RequestId!, out var entry))
                sid = entry.ServerId;
            else
                sid = env.ServerId;
        }
        if (sid is int s)
        {
            var slot = _servers.GetOrAdd(s, id => new ServerSlot(id));
            lock (slot.Lock)
            {
                slot.ActiveCount = Math.Max(slot.ActiveCount - 1, 0);
            }
        }
        RecordCompletion(DateTime.UtcNow, failed);
    }

    private void ApplyLoad(ActivityEventEnvelope env)
    {
        if (env.ServerId is not int sid)
            return;
        var slot = _servers.GetOrAdd(sid, id => new ServerSlot(id));
        var root = env.Payload;
        lock (slot.Lock)
        {
            slot.QueueDepth = GetInt(root, "queue_depth") ?? slot.QueueDepth;
            // NOTE: ActiveCount is intentionally NOT updated from health
            // probes. The lifecycle path (RequestStarted increments,
            // RequestCompleted/Failed/Cancelled decrements) is the single
            // authoritative source for active. Health probes don't see
            // the request set and would clobber it with zero.
            slot.CpuPct = GetDouble(root, "cpu_pct");
            slot.MemPct = GetDouble(root, "mem_pct");
            slot.GpuPct = GetDouble(root, "gpu_pct");
            slot.VramMb = GetInt(root, "vram_mb");
            slot.LastLoadAtUtc = env.OccurredAt;
        }
    }

    private void ApplyServerState(ActivityEventEnvelope env)
    {
        if (env.ServerId is not int sid)
            return;
        var slot = _servers.GetOrAdd(sid, id => new ServerSlot(id));
        var root = env.Payload;
        lock (slot.Lock)
        {
            slot.Health = GetString(root, "to") ?? slot.Health;
        }
    }

    private void ApplyCircuit(ActivityEventEnvelope env, bool open)
    {
        if (env.ServerId is not int sid)
            return;
        var slot = _servers.GetOrAdd(sid, id => new ServerSlot(id));
        lock (slot.Lock)
        {
            slot.CircuitOpen = open;
        }
    }

    // ── reads ──────────────────────────────────────────────────

    public LlmActivitySnapshot GetSnapshot()
    {
        // Snapshot inflight first under its lock (rule: inflight before slot).
        Dictionary<int, List<InflightRequest>> inflightByServer;
        List<InflightRequest> inflight;
        lock (_inflightLock)
        {
            inflight = _inflight.Values.Select(ToWire).ToList();
            inflightByServer = inflight
                .Where(e => e.ServerId is int)
                .GroupBy(e => e.ServerId!.Value)
                .ToDictionary(g => g.Key, g => g.ToList());
        }

        var servers = _servers.Values
            .Select(slot => BuildServerActivity(slot, inflightByServer))
            .ToList();

        List<ActivityEventEnvelope> recent;
        lock (_globalRingLock)
        {
            recent = _globalRing.ToList();
        }
        return new LlmActivitySnapshot(
            servers,
            inflight,
            recent,
            ComputeAggregates(),
            DateTime.UtcNow);
    }

    public LlmActivityTopology GetTopologySnapshot()
    {
        IReadOnlyList<LlmServerDescriptor> topo;
        lock (_topologyLock)
        {
            topo = _topology;
        }
        return new LlmActivityTopology(topo, ComputeAggregates(), DateTime.UtcNow);
    }

    public LlmServerActivity? GetServer(int serverId)
    {
        if (!_servers.TryGetValue(serverId, out var slot))
            return null;
        Dictionary<int, List<InflightRequest>> inflightByServer;
        lock (_inflightLock)
        {
            inflightByServer = _inflight.Values
                .Where(e => e.ServerId == serverId)
                .Select(ToWire)
                .GroupBy(e => serverId)
                .ToDictionary(g => g.Key, g => g.ToList());
        }
        return BuildServerActivity(slot, inflightByServer);
    }

    public IReadOnlyList<ActivityEventEnvelope> Replay(long sinceMonotonicNs, int limit = 500)
    {
        lock (_globalRingLock)
        {
            var result = new List<ActivityEventEnvelope>(Math.Min(_globalRing.Count, limit));
            foreach (var e in _globalRing)
            {
                if (e.TimestampNs >= sinceMonotonicNs)
                    result.Add(e);
                if (result.Count >= limit)
                    break;
            }
            return result;
        }
    }

    public void SetServerRegistry(IReadOnlyList<LlmServerDescriptor> servers)
    {
        lock (_topologyLock)
        {
            _topology = servers.ToImmutableList();
        }
        foreach (var d in servers)
        {
            _servers.GetOrAdd(d.ServerId, id => new ServerSlot(id));
        }
    }

    public LlmActivityStateDiagnostics GetDiagnostics()
    {
        int servers = _servers.Count;
        int inflight;
        lock (_inflightLock) inflight = _inflight.Count;
        int recent;
        lock (_globalRingLock) recent = _globalRing.Count;
        int idemp;
        lock (_idempLock) idemp = _seenSet.Count;
        int completions;
        lock (_completionLogLock) completions = _completionLog.Count;
        int topology;
        lock (_topologyLock) topology = _topology.Count;
        return new LlmActivityStateDiagnostics(
            ServerSlotCount: servers,
            InflightCount: inflight,
            RecentRingCount: recent,
            IdempotencyWindowCount: idemp,
            CompletionLogCount: completions,
            TopologyCount: topology);
    }

    /// <summary>
    /// Sweep inflight entries whose <see cref="InflightEntry.UpdatedAt"/>
    /// is older than <paramref name="ttl"/>. Returns the swept request IDs
    /// so the caller can synthesise <c>request_failed(reason="lost")</c>
    /// events back into the apply pipeline — that's what removes them
    /// from connected client UIs.
    /// </summary>
    public IReadOnlyList<string> SweepStaleInflight(TimeSpan ttl)
    {
        var swept = new List<string>();
        lock (_inflightLock)
        {
            var cutoff = DateTime.UtcNow - ttl;
            foreach (var (id, e) in _inflight)
            {
                if (e.UpdatedAt < cutoff)
                    swept.Add(id);
            }
            foreach (var id in swept)
                _inflight.Remove(id);
        }
        return swept;
    }

    // ── helpers ────────────────────────────────────────────────

    private LlmServerActivity BuildServerActivity(
        ServerSlot slot,
        IReadOnlyDictionary<int, List<InflightRequest>> inflightByServer)
    {
        IReadOnlyList<ActivityEventEnvelope> recent;
        // Lock-order: inflight already snapshotted by the caller, then slot.
        string? health;
        int queueDepth, activeCount;
        double? cpu, mem, gpu;
        int? vram;
        bool circuit;
        lock (slot.Lock)
        {
            recent = slot.Ring.ToList();
            health = slot.Health;
            queueDepth = slot.QueueDepth;
            activeCount = slot.ActiveCount;
            cpu = slot.CpuPct;
            mem = slot.MemPct;
            gpu = slot.GpuPct;
            vram = slot.VramMb;
            circuit = slot.CircuitOpen;
        }
        LlmServerDescriptor? desc;
        lock (_topologyLock)
        {
            desc = _topology.FirstOrDefault(d => d.ServerId == slot.ServerId);
        }
        var inflight = inflightByServer.TryGetValue(slot.ServerId, out var list)
            ? (IReadOnlyList<InflightRequest>)list
            : Array.Empty<InflightRequest>();
        return new LlmServerActivity(
            ServerId: slot.ServerId,
            Name: desc?.Name ?? $"server:{slot.ServerId}",
            LoadedModels: desc?.LoadedModels,
            Health: health ?? "Unknown",
            QueueDepth: queueDepth,
            ActiveCount: activeCount,
            CpuPct: cpu,
            MemPct: mem,
            GpuPct: gpu,
            VramMb: vram,
            CircuitOpen: circuit,
            Inflight: inflight,
            Recent: recent);
    }

    private LlmAggregates ComputeAggregates()
    {
        int active;
        double tps;
        lock (_inflightLock)
        {
            active = _inflight.Count;
            tps = 0;
            foreach (var e in _inflight.Values)
                tps += e.LastTpsInst;
        }
        int queueDepth = 0;
        foreach (var slot in _servers.Values)
        {
            lock (slot.Lock)
            {
                queueDepth += slot.QueueDepth;
            }
        }
        var (req60, fail60) = CountCompletionsInWindow();
        return new LlmAggregates(
            ActiveRequests: active,
            QueueDepth: queueDepth,
            TokensPerSecond: tps,
            RequestsLast60s: req60,
            FailuresLast60s: fail60,
            AsOfUtc: DateTime.UtcNow);
    }

    private void RecordCompletion(DateTime utc, bool failed)
    {
        lock (_completionLogLock)
        {
            _completionLog.AddLast(new CompletionEntry(utc, failed));
            TrimCompletionLog_UnderLock();
        }
    }

    private (int Reqs, int Fails) CountCompletionsInWindow()
    {
        lock (_completionLogLock)
        {
            TrimCompletionLog_UnderLock();
            var reqs = 0;
            var fails = 0;
            foreach (var c in _completionLog)
            {
                reqs++;
                if (c.Failed)
                    fails++;
            }
            return (reqs, fails);
        }
    }

    private void TrimCompletionLog_UnderLock()
    {
        var cutoff = DateTime.UtcNow - CompletionWindow;
        while (_completionLog.First is { } first && first.Value.At < cutoff)
            _completionLog.RemoveFirst();
        // Hard cap as safety net under burst load.
        while (_completionLog.Count > CompletionLogCap)
            _completionLog.RemoveFirst();
    }

    private void EvictExcess()
    {
        if (_inflight.Count <= InflightCap)
            return;
        var oldest = _inflight.Values
            .OrderBy(e => e.QueuedAtUtc)
            .First();
        _inflight.Remove(oldest.RequestId);
    }

    private static InflightRequest ToWire(InflightEntry e) => new(
        RequestId: e.RequestId,
        ServerId: e.ServerId,
        Caller: e.Caller,
        Op: e.Op,
        Capability: e.Capability,
        Priority: e.Priority,
        Model: e.Model,
        PromptPreview: e.PromptPreview,
        QueuedAtUtc: e.QueuedAtUtc,
        StartedAtUtc: e.StartedAtUtc,
        FirstTokenAtUtc: e.FirstTokenAtUtc,
        OutputTokens: e.OutputTokens,
        ThinkingTokens: e.ThinkingTokens,
        LastTpsInst: e.LastTpsInst);

    private static string? GetString(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String
            ? p.GetString()
            : null;

    private static int? GetInt(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var p))
            return null;
        if (p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var v))
            return v;
        return null;
    }

    private static double? GetDouble(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var p))
            return null;
        if (p.ValueKind == JsonValueKind.Number && p.TryGetDouble(out var v))
            return v;
        return null;
    }

    // ── internal mutable types ─────────────────────────────────

    private sealed class ServerSlot
    {
        public int ServerId { get; }
        public object Lock { get; } = new();
        public LinkedList<ActivityEventEnvelope> Ring { get; } = new();
        public string? Health { get; set; }
        public int QueueDepth { get; set; }
        public int ActiveCount { get; set; }
        public double? CpuPct { get; set; }
        public double? MemPct { get; set; }
        public double? GpuPct { get; set; }
        public int? VramMb { get; set; }
        public bool CircuitOpen { get; set; }
        public DateTime? LastLoadAtUtc { get; set; }

        public ServerSlot(int id)
        {
            ServerId = id;
        }
    }

    private sealed class InflightEntry
    {
        public required string RequestId { get; set; }
        public int? ServerId { get; set; }
        public string? Caller { get; set; }
        public string? Op { get; set; }
        public string? Capability { get; set; }
        public string? Priority { get; set; }
        public string? Model { get; set; }
        public string? PromptPreview { get; set; }
        public DateTime QueuedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime? StartedAtUtc { get; set; }
        public DateTime? FirstTokenAtUtc { get; set; }
        public int OutputTokens { get; set; }
        public int ThinkingTokens { get; set; }
        public double LastTpsInst { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    private readonly record struct CompletionEntry(DateTime At, bool Failed);
}
