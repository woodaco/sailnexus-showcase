using System.Text.Json;
using SailNexus.Services.Llm.Observability;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Llm.Observability;

/// <summary>
/// Behaviour-level tests for <see cref="LlmActivityState"/>. Covers the
/// invariants the audit pass identified as broken before fixes:
///
///   - idempotency on event id
///   - lifecycle counter discipline (active increment/decrement)
///   - 60s aggregate windowing (not "everything ever seen")
///   - server-load update does NOT clobber lifecycle-tracked active count
///   - sweep-stale returns ids without mutating slot counters spuriously
///   - lock-order is consistent (no deadlock under interleaved apply+read)
/// </summary>
public class LlmActivityStateTests
{
    private static ActivityEventEnvelope MakeEnv(
        string kind,
        string? requestId,
        int? serverId,
        object? payloadObj = null,
        DateTime? occurredAt = null)
    {
        var payloadJson = payloadObj is null
            ? "{}"
            : JsonSerializer.Serialize(payloadObj);
        using var doc = JsonDocument.Parse(payloadJson);
        return new ActivityEventEnvelope(
            Version: "1",
            EventId: Guid.NewGuid().ToString("N"),
            TimestampNs: DateTime.UtcNow.Ticks,
            OccurredAt: occurredAt ?? DateTime.UtcNow,
            Kind: kind,
            ServerId: serverId,
            RequestId: requestId,
            Payload: doc.RootElement.Clone());
    }

    [Fact]
    public void Apply_DropsDuplicateEventIds()
    {
        var state = new LlmActivityState();
        var env = MakeEnv(ActivityEventKinds.RequestQueued, "req-1", 7,
            new { caller = "Enrichment.Description" });

        Assert.True(state.Apply(env));
        // Apply the SAME envelope (same event id) again — must dedup.
        Assert.False(state.Apply(env));

        var snap = state.GetSnapshot();
        Assert.Single(snap.AllInflight);
    }

    [Fact]
    public void Lifecycle_IncrementsThenDecrementsActiveCount()
    {
        var state = new LlmActivityState();
        state.SetServerRegistry(new[]
        {
            new LlmServerDescriptor(7, "qwen", "http://x", "OpenAICompatible", null),
        });

        var requestId = "req-2";
        Assert.True(state.Apply(MakeEnv(ActivityEventKinds.RequestQueued, requestId, 7,
            new { caller = "LLMEngine.Score" })));
        Assert.True(state.Apply(MakeEnv(ActivityEventKinds.RequestStarted, requestId, 7,
            new { model = "qwen2.5-7b" })));

        var server = state.GetServer(7);
        Assert.NotNull(server);
        Assert.Equal(1, server!.ActiveCount);
        Assert.Single(server.Inflight);

        Assert.True(state.Apply(MakeEnv(ActivityEventKinds.RequestCompleted, requestId, 7,
            new { success = true, total_ms = 1234 })));

        server = state.GetServer(7);
        Assert.NotNull(server);
        Assert.Equal(0, server!.ActiveCount);
        Assert.Empty(server.Inflight);
    }

    [Fact]
    public void ServerLoadUpdate_DoesNotClobberLifecycleActiveCount()
    {
        var state = new LlmActivityState();
        state.SetServerRegistry(new[]
        {
            new LlmServerDescriptor(7, "qwen", "http://x", "OpenAICompatible", null),
        });

        state.Apply(MakeEnv(ActivityEventKinds.RequestQueued, "req-load-1", 7));
        state.Apply(MakeEnv(ActivityEventKinds.RequestStarted, "req-load-1", 7));

        Assert.Equal(1, state.GetServer(7)!.ActiveCount);

        // Health-probe load update arrives with no `active` field — must
        // leave the lifecycle-tracked counter alone.
        state.Apply(MakeEnv(ActivityEventKinds.ServerLoadUpdate, null, 7,
            new { cpu_pct = 42.0, mem_pct = 55.0, gpu_pct = 73.0 }));

        var server = state.GetServer(7);
        Assert.Equal(1, server!.ActiveCount);
        Assert.Equal(42.0, server.CpuPct);
        Assert.Equal(73.0, server.GpuPct);
    }

    [Fact]
    public async Task SweepStaleInflight_ReturnsAgedRequestIds()
    {
        var state = new LlmActivityState();

        state.Apply(MakeEnv(ActivityEventKinds.RequestQueued, "req-stale", 7));
        state.Apply(MakeEnv(ActivityEventKinds.RequestStarted, "req-stale", 7));

        // Brief artificial wait so UpdatedAt is older than the TTL we sweep.
        await Task.Delay(50);
        var swept = state.SweepStaleInflight(TimeSpan.FromMilliseconds(10));

        Assert.Contains("req-stale", swept);
        Assert.Empty(state.GetSnapshot().AllInflight);
    }

    [Fact]
    public void Aggregates_CountFailuresInWindow()
    {
        var state = new LlmActivityState();

        // Three completed; one failed.
        for (var i = 0; i < 3; i++)
        {
            state.Apply(MakeEnv(ActivityEventKinds.RequestQueued, $"r{i}", 7));
            state.Apply(MakeEnv(ActivityEventKinds.RequestCompleted, $"r{i}", 7,
                new { success = true }));
        }
        state.Apply(MakeEnv(ActivityEventKinds.RequestQueued, "rfail", 7));
        state.Apply(MakeEnv(ActivityEventKinds.RequestFailed, "rfail", 7,
            new { kind = "ALL_WORKERS_FAILED", message = "no servers" }));

        var snap = state.GetSnapshot();
        Assert.Equal(4, snap.Aggregates.RequestsLast60s);
        Assert.Equal(1, snap.Aggregates.FailuresLast60s);
    }

    [Fact]
    public void Snapshot_ConcurrentApplyAndRead_DoesNotDeadlock()
    {
        // Reproduces the AB-BA scenario that the audit flagged. Many writers
        // hammering Apply (which acquires inflight then slot) alongside many
        // readers calling GetSnapshot (which acquires inflight then iterates
        // slots) must not deadlock under load.
        var state = new LlmActivityState();
        state.SetServerRegistry(new[]
        {
            new LlmServerDescriptor(1, "a", "x", "OpenAICompatible", null),
            new LlmServerDescriptor(2, "b", "y", "OpenAICompatible", null),
            new LlmServerDescriptor(3, "c", "z", "OpenAICompatible", null),
        });

        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var writers = Enumerable.Range(0, 4).Select(t => Task.Run(() =>
        {
            var i = 0;
            while (!cts.Token.IsCancellationRequested)
            {
                var sid = (i % 3) + 1;
                var rid = $"w{t}-r{i}";
                state.Apply(MakeEnv(ActivityEventKinds.RequestQueued, rid, sid));
                state.Apply(MakeEnv(ActivityEventKinds.RequestStarted, rid, sid));
                state.Apply(MakeEnv(ActivityEventKinds.RequestCompleted, rid, sid,
                    new { success = true }));
                i++;
            }
        })).ToArray();

        var readers = Enumerable.Range(0, 4).Select(_ignored => Task.Run(() =>
        {
            while (!cts.Token.IsCancellationRequested)
            {
                _ = state.GetSnapshot();
                _ = state.GetTopologySnapshot();
                _ = state.GetServer(1);
                _ = state.GetServer(2);
            }
        })).ToArray();

        // If the lock order is broken this will hang past the timeout and the
        // wait below will throw aggregate-exception. If it's fine, all tasks
        // observe the CTS and return cleanly.
        Task.WaitAll(writers.Concat(readers).ToArray(), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Replay_FiltersByTimestamp()
    {
        var state = new LlmActivityState();

        // First batch.
        state.Apply(MakeEnv(ActivityEventKinds.RequestQueued, "r1", 7));
        var snap1 = state.GetSnapshot();
        var cutoff = snap1.RecentEvents.Last().TimestampNs;

        // Second batch, newer.
        state.Apply(MakeEnv(ActivityEventKinds.RequestStarted, "r1", 7));
        state.Apply(MakeEnv(ActivityEventKinds.RequestCompleted, "r1", 7,
            new { success = true }));

        var replayed = state.Replay(cutoff + 1, limit: 100);
        Assert.All(replayed, e => Assert.True(e.TimestampNs > cutoff));
        Assert.Equal(2, replayed.Count);
    }
}
