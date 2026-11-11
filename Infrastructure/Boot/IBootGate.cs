namespace SailNexus.Infrastructure.Boot;

/// <summary>
/// Cross-cutting boot-phase coordination. Every hosted service / middleware
/// / probe that needs to know "is dependency X still warming up" goes
/// through this interface so the policy is centralized and configurable
/// via <see cref="BootGateOptions"/>.
///
/// Two complementary mechanisms are exposed:
///
/// <list type="bullet">
/// <item>
///   <description>
///     <b>Named signals</b> — services that own a readiness lifecycle (the
///     managed-LLM reconciler completing its first sweep, the python-scraper
///     becoming reachable, …) call <see cref="Signal"/> when they're done.
///     Downstream consumers <see cref="WaitForSignalAsync"/> to block until
///     a signal fires, or <see cref="IsSignaled"/> for a non-blocking check.
///     Signals are idempotent — firing the same signal twice is a no-op.
///   </description>
/// </item>
/// <item>
///   <description>
///     <b>Grace windows</b> — time-based windows configured per grace key in
///     <see cref="BootGateOptions.Grace"/>. <see cref="IsInGrace"/> returns
///     true while the window is open; <see cref="ShouldLogAsWarning"/>
///     wraps a "is this a real warning or boot noise?" decision used by
///     log-level downgrades. Time-based fallback for cases where there's no
///     natural signal to fire (external LAN-reachable LLM servers, etc.).
///   </description>
/// </item>
/// </list>
///
/// Implementations are singletons. The boot timestamp is captured when the
/// singleton is constructed, which the DI container does during host
/// startup, giving an honest reference for "since boot."
/// </summary>
public interface IBootGate
{
    /// <summary>UTC instant when the host considered itself "booting."</summary>
    DateTime BootStartedAtUtc { get; }

    /// <summary>Convenience: <c>DateTime.UtcNow - BootStartedAtUtc</c>.</summary>
    TimeSpan SinceBoot { get; }

    /// <summary>
    /// Aggregate phase derived from <see cref="BootGateOptions.CoreSignals"/>.
    /// </summary>
    BootPhase Phase { get; }

    /// <summary>
    /// Wait until <paramref name="name"/> has been signaled. Returns
    /// immediately if it's already fired. Honors <paramref name="ct"/>.
    /// </summary>
    Task WaitForSignalAsync(string name, CancellationToken ct);

    /// <summary>Non-blocking check: has <paramref name="name"/> been signaled?</summary>
    bool IsSignaled(string name);

    /// <summary>
    /// Fire the named signal. Idempotent — subsequent calls are no-ops.
    /// Wakes every awaiter on the matching <see cref="WaitForSignalAsync"/>.
    /// </summary>
    void Signal(string name);

    /// <summary>
    /// True while the grace window keyed by <paramref name="graceKey"/> is
    /// still open (<c>SinceBoot &lt; window.Initial</c>). Falls back to
    /// <see cref="BootGateOptions.DefaultGraceKey"/> when the key is unknown.
    /// Always returns false when <see cref="BootGateOptions.Enabled"/> is
    /// false.
    /// </summary>
    bool IsInGrace(string graceKey);

    /// <summary>
    /// True when a per-instance load grace is still open for an instance
    /// started at <paramref name="instanceStartedAtUtc"/> under
    /// <paramref name="graceKey"/>. Uses <see cref="GraceWindow.PerInstanceLoad"/>;
    /// returns false when the grace key has no per-instance window or
    /// <paramref name="instanceStartedAtUtc"/> is null.
    /// </summary>
    bool IsInPerInstanceGrace(string graceKey, DateTime? instanceStartedAtUtc);

    /// <summary>
    /// Decision helper for "should I log this dependency failure at WRN or
    /// downgrade to INF?" Returns true (log as WRN) when grace is closed OR
    /// downgrades are disabled in options. Returns false (downgrade to INF)
    /// while grace is open and downgrades are enabled.
    /// </summary>
    bool ShouldLogAsWarning(string graceKey);

    /// <summary>
    /// Snapshot of every signal that has been touched (signaled or merely
    /// awaited). Used by <c>/api/health/boot</c>. Returned dictionary is
    /// immutable — callers can iterate freely.
    /// </summary>
    IReadOnlyDictionary<string, BootSignalStatus> AllSignals { get; }
}
