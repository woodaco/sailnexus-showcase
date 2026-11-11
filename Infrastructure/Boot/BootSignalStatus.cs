namespace SailNexus.Infrastructure.Boot;

/// <summary>
/// Point-in-time status of a single named boot signal. Returned by
/// <see cref="IBootGate.AllSignals"/> for the <c>/api/health/boot</c>
/// endpoint and for diagnostic dumps.
/// </summary>
/// <param name="Signaled">Whether the signal has fired at least once.</param>
/// <param name="SignaledAtUtc">UTC timestamp of the first firing, null when not signaled.</param>
public sealed record BootSignalStatus(bool Signaled, DateTime? SignaledAtUtc);
