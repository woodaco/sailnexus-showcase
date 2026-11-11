namespace SailNexus.Infrastructure.Boot;

/// <summary>
/// Overall boot lifecycle phase of the application host.
///
/// Phase transitions are derived from <see cref="BootGateOptions.CoreSignals"/>:
/// when zero core signals have fired the host is <see cref="Cold"/>, when
/// some-but-not-all have fired it is <see cref="Warming"/>, and when every
/// core signal has fired it is <see cref="Ready"/>. The phase is read-only —
/// it advances purely as a function of which signals have been raised.
///
/// Hosted services and middleware consult the phase to decide whether
/// dependency failures should be treated as cold-boot noise or real
/// production warnings.
/// </summary>
public enum BootPhase
{
    /// <summary>No core boot signals have fired yet. Most dependencies are still warming up.</summary>
    Cold,
    /// <summary>At least one core signal has fired but not all. Mixed-state — some deps are up, others are not.</summary>
    Warming,
    /// <summary>Every core boot signal has fired. Steady-state operation.</summary>
    Ready,
}
