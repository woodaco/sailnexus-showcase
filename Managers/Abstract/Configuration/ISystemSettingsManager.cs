// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 2 — Config family).
// Owns the SystemSettings row + the SystemSettingsHistory table (every
// update creates a new versioned history entry; the live in-process
// ISystemSettingsLiveStore mirrors the row for synchronous subscriber
// reads from the concurrency-gate and Polly policies).
// Note: NotifyPythonServiceConfigReloadAsync was extracted into
// IPythonConfigReloadNotifier so the ~15 cross-partial callers don't have
// to depend on the full settings surface just to fire the reload webhook.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration;

public interface ISystemSettingsManager
{
    Task<SystemSettings> GetSystemSettingsAsync(CancellationToken cancellationToken = default);

    Task<SystemSettings> UpdateSystemSettingsAsync(UpdateSystemSettingsRequest request, string? userId = null, string? userName = null, string? ipAddress = null, string? userAgent = null, CancellationToken cancellationToken = default);

    Task<SystemSettings> ResetSystemSettingsToDefaultsAsync(string? userId = null, string? userName = null, string? ipAddress = null, CancellationToken cancellationToken = default);

    Task<SystemSettingsHistoryPagedResponse> GetSystemSettingsHistoryAsync(int page = 1, int pageSize = 20, CancellationToken cancellationToken = default);

    Task<SystemSettingsHistoryDto?> GetSystemSettingsVersionAsync(int version, CancellationToken cancellationToken = default);

    Task<SystemSettings> RollbackSystemSettingsAsync(int version, string? userId = null, string? userName = null, string? ipAddress = null, string? reason = null, CancellationToken cancellationToken = default);

    Task<VersionComparisonDto?> CompareSystemSettingsVersionsAsync(int oldVersion, int newVersion, CancellationToken cancellationToken = default);

    Task<SystemSettingsHistoryDto?> MarkVersionAsStableAsync(int historyId, bool isStable, string? notes = null, CancellationToken cancellationToken = default);

    Task<SystemSettingsHistoryDto?> GetLatestStableVersionAsync(CancellationToken cancellationToken = default);

    void InvalidateConfigurationCache();
}
