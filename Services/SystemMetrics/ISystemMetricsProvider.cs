using SailNexus.DTOs.Analytics.SystemMetrics;

namespace SailNexus.Services.SystemMetrics;

/// <summary>
/// Composes a multi-source operator snapshot (Docker, Hangfire, Redis, SQL,
/// in-process). Each source fails independently — a missing Docker socket or
/// a Redis blip must never prevent the others from reporting.
/// </summary>
public interface ISystemMetricsProvider
{
    Task<SystemMetricsSnapshot> GetSnapshotAsync(CancellationToken ct = default);
}
