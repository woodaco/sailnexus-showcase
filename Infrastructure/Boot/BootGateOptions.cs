namespace SailNexus.Infrastructure.Boot;

/// <summary>
/// Bound from the <c>BootGate</c> section of <c>appsettings.json</c>. Single
/// source of truth for every boot-time grace window in the system — nothing
/// here is hard-coded in hosted services or middleware.
///
/// See <see cref="IBootGate"/> for the runtime contract and
/// <see cref="BootPhase"/> for the phase model.
/// </summary>
public sealed class BootGateOptions
{
    public const string SectionName = "BootGate";

    /// <summary>
    /// Master kill-switch. When false, <see cref="IBootGate.IsInGrace"/> always
    /// returns false and warnings are never downgraded — every dependency
    /// probe behaves the way it did before BootGate was introduced. Useful for
    /// debugging steady-state issues where you want every warning loud.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Names of signals that must all fire before <see cref="IBootGate.Phase"/>
    /// reaches <see cref="BootPhase.Ready"/>. Order does not matter — the
    /// phase is computed from the union of fired-vs-pending. Signals not in
    /// this list still work (they can be awaited via
    /// <see cref="IBootGate.WaitForSignalAsync"/>) but they don't gate the
    /// overall phase.
    /// </summary>
    public string[] CoreSignals { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Per-grace-key timing windows. Keys are arbitrary strings chosen by the
    /// caller (e.g. <c>"ManagedLlmRuntime"</c>, <c>"PythonScraper"</c>,
    /// <c>"ExternalLlmServers"</c>). Falls back to the entry under
    /// <see cref="DefaultGraceKey"/> if the requested key is missing.
    /// </summary>
    public Dictionary<string, GraceWindow> Grace { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Fallback key used by <see cref="IBootGate.IsInGrace"/> when the
    /// requested key is not present in <see cref="Grace"/>. Defaults to
    /// <c>"Default"</c> — set to any other key you've defined in
    /// <see cref="Grace"/> to change the default window.
    /// </summary>
    public string DefaultGraceKey { get; set; } = "Default";

    /// <summary>
    /// When true (the default), services that consult
    /// <see cref="IBootGate.ShouldLogAsWarning"/> downgrade their dependency
    /// failure logs from Warning → Information during the grace window. The
    /// failure is still observable (logs are emitted at INF), but it doesn't
    /// pollute the WRN feed with noise from legitimate cold-start states.
    /// </summary>
    public bool DowngradeWarningsDuringGrace { get; set; } = true;
}

/// <summary>
/// Timing window for a single grace key. Both fields are optional; consumers
/// that don't need <see cref="PerInstanceLoad"/> ignore it.
/// </summary>
public sealed class GraceWindow
{
    /// <summary>
    /// Time after host boot during which dependency failures keyed to this
    /// grace are treated as expected. After this elapses, callers fall back
    /// to whatever signal-based gating they implement.
    /// </summary>
    public TimeSpan Initial { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// For grace keys that wrap a class of long-loading resources (the
    /// managed-LLM containers loading multi-GB GGUFs from cold cache), the
    /// per-instance grace from the moment that specific instance was
    /// started. Independent from <see cref="Initial"/>. Null when not
    /// applicable.
    /// </summary>
    public TimeSpan? PerInstanceLoad { get; set; }
}
