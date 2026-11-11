namespace SailNexus.Infrastructure.Boot;

/// <summary>
/// Centralized signal-name constants. Use these everywhere instead of
/// inlining string literals — refactors that rename a signal then catch
/// every call site at compile time.
///
/// Keep this list in sync with the <c>BootGate:CoreSignals</c> array in
/// <c>appsettings.json</c>. Adding a new signal here without adding it to
/// the array means the phase computation won't gate on it (still
/// awaitable, just doesn't block <see cref="BootPhase.Ready"/>).
/// </summary>
public static class BootSignals
{
    /// <summary>
    /// <see cref="Services.Llm.Managed.ManagedLlmReconcilerHostedService"/>
    /// has finished its first adoption pass (DB ↔ docker reconciliation for
    /// containers that survived the previous host process).
    /// </summary>
    public const string ManagedLlmAdoption = "ManagedLlm.Adoption";

    /// <summary>
    /// Reconciler has finished its first FULL steady-state pass after the
    /// adoption pass — at this point any stale <c>Status=Running</c> row
    /// whose container no longer exists has been transitioned to
    /// <c>Crashed</c>/<c>Stopped</c>. Safe for the idle reaper to act on
    /// DB state.
    /// </summary>
    public const string ManagedLlmInitialReconcile = "ManagedLlm.InitialReconcile";

    /// <summary>
    /// <see cref="Services.Llm.Managed.ManagedLlmAutoStartHostedService"/>
    /// has finished its first pass — every <c>Stopped</c> instance whose
    /// model file is on disk has had <c>StartAsync</c> invoked on it.
    /// A completed signal does NOT mean every container is healthy — just
    /// that auto-start has attempted them. Health-monitor probes can now
    /// be expected to find containers running.
    /// </summary>
    public const string ManagedLlmAutoStart = "ManagedLlm.AutoStart";

    /// <summary>
    /// The python-scraper HTTP endpoint at <c>http://python-scraper:8001</c>
    /// has been reachable at least once since this backend started. Fired
    /// by <see cref="Infrastructure.ServiceDiscoveryService"/>.
    /// </summary>
    public const string PythonScraperReachable = "PythonScraper.Reachable";
}

/// <summary>
/// Centralized grace-key constants matching the keys under
/// <c>BootGate:Grace</c> in <c>appsettings.json</c>. Mirrors the same
/// "compile-time check for typos" goal as <see cref="BootSignals"/>.
/// </summary>
public static class BootGraceKeys
{
    /// <summary>Managed-LLM containers cold-loading GGUFs. Has a per-instance load window.</summary>
    public const string ManagedLlmRuntime = "ManagedLlmRuntime";

    /// <summary>External (non-managed) LLM servers — the fleet gate, BYO endpoints.</summary>
    public const string ExternalLlmServers = "ExternalLlmServers";

    /// <summary>Python scraper service.</summary>
    public const string PythonScraper = "PythonScraper";

    /// <summary>Generic dependency probe with no specific grace window. Falls through to BootGate default.</summary>
    public const string Default = "Default";
}
