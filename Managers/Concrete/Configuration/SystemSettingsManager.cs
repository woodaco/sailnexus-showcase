using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Models.Configuration;
using SailNexus.Models.Scheduling;
using SailNexus.Services.Configuration;

namespace SailNexus.Managers.Concrete.Configuration;

/// <summary>
/// Owns the SystemSettings row + the SystemSettingsHistory table —
/// behavior-preserving lift from
/// <c>ConfigurationManager.SystemSettings.cs</c> as part of T-0688
/// (Wave F sub-slice 2 — Config family). The cache-invalidation surface
/// (<see cref="InvalidateConfigurationCache"/>) lives here because the
/// system settings are the central row the
/// <see cref="IDatabaseConfigurationProvider"/> caches by default and
/// every other narrow manager also delegates its
/// <c>InvalidateCache</c> call to the same provider.
/// </summary>
public sealed class SystemSettingsManager : ISystemSettingsManager
{
    private readonly SailboatNexusContext _context;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly ISystemSettingsLiveStore _liveStore;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<SystemSettingsManager> _logger;

    public SystemSettingsManager(
        SailboatNexusContext context,
        IDatabaseConfigurationProvider configProvider,
        ISystemSettingsLiveStore liveStore,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<SystemSettingsManager> logger)
    {
        _context = context;
        _configProvider = configProvider;
        _liveStore = liveStore;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<SystemSettings> GetSystemSettingsAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _context.SystemSettings.OrderBy(s => s.Id).FirstOrDefaultAsync(cancellationToken);

        if (settings == null)
        {
            settings = CreateDefaultSystemSettings();
            _context.SystemSettings.Add(settings);
            await _context.SaveChangesAsync(cancellationToken);

            // Create initial history entry
            await CreateSystemSettingsHistoryAsync(settings, SettingsChangeType.Created, null, null, null, null, "Initial system settings created", null, cancellationToken);
        }

        return settings;
    }

    public async Task<SystemSettings> UpdateSystemSettingsAsync(UpdateSystemSettingsRequest request, string? userId = null, string? userName = null, string? ipAddress = null, string? userAgent = null, CancellationToken cancellationToken = default)
    {
        var settings = await _context.SystemSettings
            .AsTracking()
            .OrderBy(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken);

        bool isNewEntity = settings == null;
        SystemSettings? previousSettings = null;

        if (isNewEntity)
        {
            settings = new SystemSettings { CreatedAt = DateTime.UtcNow };
            _context.SystemSettings.Add(settings);
        }
        else
        {
            // Clone the previous settings for diff comparison
            previousSettings = new SystemSettings
            {
                ApplicationName = settings!.ApplicationName,
                Environment = settings.Environment,
                Timezone = settings.Timezone,
                MaxConcurrentScrapers = settings.MaxConcurrentScrapers,
                DefaultTimeout = settings.DefaultTimeout,
                RetryAttempts = settings.RetryAttempts,
                EnableLogging = settings.EnableLogging,
                LogLevel = settings.LogLevel,
                LoadBalancingStrategy = settings.LoadBalancingStrategy,
                MinDelayBetweenScrapersSeconds = settings.MinDelayBetweenScrapersSeconds
            };
        }

        // Apply all property updates
        settings!.ApplicationName = request.ApplicationName;
        settings.Environment = request.Environment;
        settings.Timezone = request.Timezone;
        settings.MaxConcurrentScrapers = request.MaxConcurrentScrapers;
        settings.DefaultTimeout = request.DefaultTimeout;
        settings.RetryAttempts = request.RetryAttempts;
        settings.EnableLogging = request.EnableLogging;
        settings.LogLevel = request.LogLevel;
        settings.MinDelayBetweenScrapersSeconds = request.MinDelayBetweenScrapersSeconds;

        if (Enum.TryParse<LoadBalancingStrategy>(request.LoadBalancingStrategy, true, out var strategy))
        {
            settings.LoadBalancingStrategy = strategy;
        }

        settings.UpdatedAt = DateTime.UtcNow;

        // Only handle entity state for existing entities (updates)
        if (!isNewEntity)
        {
            var entry = _context.Entry(settings);
            if (entry.State == EntityState.Detached)
            {
                _context.SystemSettings.Update(settings);
            }
            else if (entry.State == EntityState.Unchanged)
            {
                entry.State = EntityState.Modified;
            }
        }

        var savedCount = await _context.SaveChangesAsync(cancellationToken);

        // If SaveChanges returned 0 for an existing entity, try direct SQL as fallback
        // Skip this for in-memory databases (used in tests) which don't support raw SQL
        if (savedCount == 0 && !isNewEntity && !_context.Database.IsInMemory())
        {
            _logger.LogWarning("UpdateSystemSettings: SaveChangesAsync returned 0 - using direct SQL update as fallback.");
            await _context.Database.ExecuteSqlRawAsync(
                "UPDATE SystemSettings SET ApplicationName = {0}, Environment = {1}, Timezone = {2}, MaxConcurrentScrapers = {3}, DefaultTimeout = {4}, RetryAttempts = {5}, EnableLogging = {6}, LogLevel = {7}, LoadBalancingStrategy = {8}, MinDelayBetweenScrapersSeconds = {9}, UpdatedAt = GETUTCDATE() WHERE Id = {10}",
                new object[] { settings.ApplicationName, settings.Environment, settings.Timezone, settings.MaxConcurrentScrapers, settings.DefaultTimeout, settings.RetryAttempts, settings.EnableLogging, settings.LogLevel, settings.LoadBalancingStrategy.ToString(), settings.MinDelayBetweenScrapersSeconds, settings.Id }, cancellationToken);
        }

        // Create history entry with diff
        var changeDescription = isNewEntity ? "Initial system settings created" : GenerateChangeDescription(previousSettings, settings);
        var changesDiff = isNewEntity ? null : GenerateChangesDiff(previousSettings, settings);
        await CreateSystemSettingsHistoryAsync(
            settings,
            isNewEntity ? SettingsChangeType.Created : SettingsChangeType.Updated,
            userId,
            userName,
            ipAddress,
            userAgent,
            changeDescription,
            changesDiff,
            cancellationToken);

        // Publish to in-process live store so subscribers (concurrency gate,
        // PythonScraperService Polly policies) react synchronously before this
        // method returns to the controller.
        _liveStore.Update(settings);

        // Notify Python service of config change with retry (out-of-process).
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return settings;
    }

    public async Task<SystemSettings> ResetSystemSettingsToDefaultsAsync(string? userId = null, string? userName = null, string? ipAddress = null, CancellationToken cancellationToken = default)
    {
        var existing = await _context.SystemSettings.OrderBy(s => s.Id).FirstOrDefaultAsync(cancellationToken);
        if (existing != null)
        {
            _context.SystemSettings.Remove(existing);
        }

        var settings = CreateDefaultSystemSettings();
        _context.SystemSettings.Add(settings);
        await _context.SaveChangesAsync(cancellationToken);

        // Create history entry for reset
        await CreateSystemSettingsHistoryAsync(settings, SettingsChangeType.Reset, userId, userName, ipAddress, null, "System settings reset to defaults", null, cancellationToken);

        // Publish to live store + notify Python.
        _liveStore.Update(settings);
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        _logger.LogInformation("System settings reset to defaults");
        return settings;
    }

    private static SystemSettings CreateDefaultSystemSettings()
    {
        return new SystemSettings
        {
            ApplicationName = "SailNexus",
            Environment = "Development",
            Timezone = "UTC",
            MaxConcurrentScrapers = 3,
            DefaultTimeout = 300,
            RetryAttempts = 5,
            EnableLogging = true,
            LogLevel = "Information",
            LoadBalancingStrategy = LoadBalancingStrategy.RoundRobin,
            MinDelayBetweenScrapersSeconds = 30,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    public async Task<SystemSettingsHistoryPagedResponse> GetSystemSettingsHistoryAsync(int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var query = _context.SystemSettingsHistory
            .OrderByDescending(h => h.Version);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var currentVersion = await _context.SystemSettingsHistory
            .OrderByDescending(h => h.Version)
            .Select(h => (int?)h.Version)
            .FirstOrDefaultAsync(cancellationToken);

        var latestStableVersion = await _context.SystemSettingsHistory
            .Where(h => h.IsStable)
            .OrderByDescending(h => h.Version)
            .Select(h => (int?)h.Version)
            .FirstOrDefaultAsync(cancellationToken);

        return new SystemSettingsHistoryPagedResponse
        {
            Items = items.Select(MapHistoryToDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
            CurrentVersion = currentVersion,
            LatestStableVersion = latestStableVersion
        };
    }

    public async Task<SystemSettingsHistoryDto?> GetSystemSettingsVersionAsync(int version, CancellationToken cancellationToken = default)
    {
        var history = await _context.SystemSettingsHistory
            .FirstOrDefaultAsync(h => h.Version == version, cancellationToken);

        return history != null ? MapHistoryToDto(history) : null;
    }

    public async Task<SystemSettings> RollbackSystemSettingsAsync(int version, string? userId = null, string? userName = null, string? ipAddress = null, string? reason = null, CancellationToken cancellationToken = default)
    {
        var historyEntry = await _context.SystemSettingsHistory
            .FirstOrDefaultAsync(h => h.Version == version, cancellationToken);

        if (historyEntry == null)
        {
            throw new InvalidOperationException($"Version {version} not found in history");
        }

        // Get or create current settings
        var settings = await _context.SystemSettings
            .AsTracking()
            .OrderBy(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (settings == null)
        {
            settings = new SystemSettings { CreatedAt = DateTime.UtcNow };
            _context.SystemSettings.Add(settings);
        }

        // Apply the historical values
        settings.ApplicationName = historyEntry.ApplicationName;
        settings.Environment = historyEntry.Environment;
        settings.Timezone = historyEntry.Timezone;
        settings.MaxConcurrentScrapers = historyEntry.MaxConcurrentScrapers;
        settings.DefaultTimeout = historyEntry.DefaultTimeout;
        settings.RetryAttempts = historyEntry.RetryAttempts;
        settings.EnableLogging = historyEntry.EnableLogging;
        settings.LogLevel = historyEntry.LogLevel;
        settings.MinDelayBetweenScrapersSeconds = historyEntry.MinDelayBetweenScrapersSeconds;

        if (Enum.TryParse<LoadBalancingStrategy>(historyEntry.LoadBalancingStrategy, true, out var strategy))
        {
            settings.LoadBalancingStrategy = strategy;
        }

        settings.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        // Create history entry for the rollback
        var changeDescription = $"Rolled back to version {version}" + (string.IsNullOrEmpty(reason) ? "" : $": {reason}");
        await CreateSystemSettingsHistoryAsync(settings, SettingsChangeType.Rollback, userId, userName, ipAddress, null, changeDescription, null, cancellationToken);

        _logger.LogInformation("System settings rolled back to version {Version} by user {UserId}", version, userId);

        // Publish to live store, then notify Python.
        _liveStore.Update(settings);
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return settings;
    }

    public async Task<VersionComparisonDto?> CompareSystemSettingsVersionsAsync(int oldVersion, int newVersion, CancellationToken cancellationToken = default)
    {
        var oldHistory = await _context.SystemSettingsHistory
            .FirstOrDefaultAsync(h => h.Version == oldVersion, cancellationToken);

        var newHistory = await _context.SystemSettingsHistory
            .FirstOrDefaultAsync(h => h.Version == newVersion, cancellationToken);

        if (oldHistory == null || newHistory == null)
        {
            return null;
        }

        var changes = new List<SettingChangeSummary>();

        // Compare each field
        CompareField(changes, "ApplicationName", "Application Name", oldHistory.ApplicationName, newHistory.ApplicationName);
        CompareField(changes, "Environment", "Environment", oldHistory.Environment, newHistory.Environment);
        CompareField(changes, "Timezone", "Timezone", oldHistory.Timezone, newHistory.Timezone);
        CompareField(changes, "MaxConcurrentScrapers", "Max Concurrent Scrapers", oldHistory.MaxConcurrentScrapers.ToString(), newHistory.MaxConcurrentScrapers.ToString());
        CompareField(changes, "DefaultTimeout", "Default Timeout", oldHistory.DefaultTimeout.ToString(), newHistory.DefaultTimeout.ToString());
        CompareField(changes, "RetryAttempts", "Retry Attempts", oldHistory.RetryAttempts.ToString(), newHistory.RetryAttempts.ToString());
        CompareField(changes, "EnableLogging", "Enable Logging", oldHistory.EnableLogging.ToString(), newHistory.EnableLogging.ToString());
        CompareField(changes, "LogLevel", "Log Level", oldHistory.LogLevel, newHistory.LogLevel);
        CompareField(changes, "LoadBalancingStrategy", "Load Balancing Strategy", oldHistory.LoadBalancingStrategy, newHistory.LoadBalancingStrategy);
        CompareField(changes, "MinDelayBetweenScrapersSeconds", "Min Delay Between Scrapers (s)", oldHistory.MinDelayBetweenScrapersSeconds.ToString(), newHistory.MinDelayBetweenScrapersSeconds.ToString());

        return new VersionComparisonDto
        {
            OldVersion = MapHistoryToDto(oldHistory),
            NewVersion = MapHistoryToDto(newHistory),
            Changes = changes
        };
    }

    public async Task<SystemSettingsHistoryDto?> MarkVersionAsStableAsync(int historyId, bool isStable, string? notes = null, CancellationToken cancellationToken = default)
    {
        var history = await _context.SystemSettingsHistory
            .FirstOrDefaultAsync(h => h.Id == historyId, cancellationToken);

        if (history == null)
        {
            return null;
        }

        history.IsStable = isStable;
        if (!string.IsNullOrEmpty(notes))
        {
            history.Notes = notes;
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Version {Version} marked as {StableStatus}", history.Version, isStable ? "stable" : "unstable");

        return MapHistoryToDto(history);
    }

    public async Task<SystemSettingsHistoryDto?> GetLatestStableVersionAsync(CancellationToken cancellationToken = default)
    {
        var history = await _context.SystemSettingsHistory
            .Where(h => h.IsStable)
            .OrderByDescending(h => h.Version)
            .FirstOrDefaultAsync(cancellationToken);

        return history != null ? MapHistoryToDto(history) : null;
    }

    public void InvalidateConfigurationCache()
    {
        _configProvider.InvalidateCache();
    }

    private async Task CreateSystemSettingsHistoryAsync(
        SystemSettings settings,
        string changeType,
        string? userId,
        string? userName,
        string? ipAddress,
        string? userAgent,
        string? changeDescription,
        string? changesDiff = null,
        CancellationToken cancellationToken = default)
    {
        // Get the next version number
        var nextVersion = await _context.SystemSettingsHistory
            .OrderByDescending(h => h.Version)
            .Select(h => h.Version)
            .FirstOrDefaultAsync(cancellationToken) + 1;

        var historyEntry = new SystemSettingsHistory
        {
            Version = nextVersion,
            ChangedByUserId = userId,
            ChangedByUserName = userName,
            ChangeType = changeType,
            ChangeDescription = changeDescription,
            SettingsSnapshot = System.Text.Json.JsonSerializer.Serialize(new
            {
                settings.ApplicationName,
                settings.Environment,
                settings.Timezone,
                settings.MaxConcurrentScrapers,
                settings.DefaultTimeout,
                settings.RetryAttempts,
                settings.EnableLogging,
                settings.LogLevel,
                LoadBalancingStrategy = settings.LoadBalancingStrategy.ToString(),
                settings.MinDelayBetweenScrapersSeconds
            }),
            ChangesDiff = changesDiff,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            CreatedAt = DateTime.UtcNow,
            IsStable = false,

            // Copy snapshot values
            ApplicationName = settings.ApplicationName,
            Environment = settings.Environment,
            Timezone = settings.Timezone,
            MaxConcurrentScrapers = settings.MaxConcurrentScrapers,
            DefaultTimeout = settings.DefaultTimeout,
            RetryAttempts = settings.RetryAttempts,
            EnableLogging = settings.EnableLogging,
            LogLevel = settings.LogLevel,
            LoadBalancingStrategy = settings.LoadBalancingStrategy.ToString(),
            MinDelayBetweenScrapersSeconds = settings.MinDelayBetweenScrapersSeconds
        };

        _context.SystemSettingsHistory.Add(historyEntry);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Created system settings history version {Version} ({ChangeType})", nextVersion, changeType);
    }

    private static string GenerateChangeDescription(SystemSettings? previous, SystemSettings current)
    {
        if (previous == null)
        {
            return "Initial configuration";
        }

        var changes = new List<string>();

        if (previous.ApplicationName != current.ApplicationName)
            changes.Add($"Application name changed to '{current.ApplicationName}'");
        if (previous.Environment != current.Environment)
            changes.Add($"Environment changed to '{current.Environment}'");
        if (previous.Timezone != current.Timezone)
            changes.Add($"Timezone changed to '{current.Timezone}'");
        if (previous.MaxConcurrentScrapers != current.MaxConcurrentScrapers)
            changes.Add($"Max concurrent scrapers changed to {current.MaxConcurrentScrapers}");
        if (previous.DefaultTimeout != current.DefaultTimeout)
            changes.Add($"Default timeout changed to {current.DefaultTimeout}");
        if (previous.RetryAttempts != current.RetryAttempts)
            changes.Add($"Retry attempts changed to {current.RetryAttempts}");
        if (previous.EnableLogging != current.EnableLogging)
            changes.Add($"Logging {(current.EnableLogging ? "enabled" : "disabled")}");
        if (previous.LogLevel != current.LogLevel)
            changes.Add($"Log level changed to '{current.LogLevel}'");
        if (previous.LoadBalancingStrategy != current.LoadBalancingStrategy)
            changes.Add($"Load balancing strategy changed to '{current.LoadBalancingStrategy}'");
        if (previous.MinDelayBetweenScrapersSeconds != current.MinDelayBetweenScrapersSeconds)
            changes.Add($"Min delay between scrapers changed to {current.MinDelayBetweenScrapersSeconds}s");

        return changes.Count > 0 ? string.Join("; ", changes) : "No changes detected";
    }

    private static string? GenerateChangesDiff(SystemSettings? previous, SystemSettings current)
    {
        if (previous == null)
        {
            return null;
        }

        var diff = new Dictionary<string, object>();

        if (previous.ApplicationName != current.ApplicationName)
            diff["ApplicationName"] = new { Old = previous.ApplicationName, New = current.ApplicationName };
        if (previous.Environment != current.Environment)
            diff["Environment"] = new { Old = previous.Environment, New = current.Environment };
        if (previous.Timezone != current.Timezone)
            diff["Timezone"] = new { Old = previous.Timezone, New = current.Timezone };
        if (previous.MaxConcurrentScrapers != current.MaxConcurrentScrapers)
            diff["MaxConcurrentScrapers"] = new { Old = previous.MaxConcurrentScrapers, New = current.MaxConcurrentScrapers };
        if (previous.DefaultTimeout != current.DefaultTimeout)
            diff["DefaultTimeout"] = new { Old = previous.DefaultTimeout, New = current.DefaultTimeout };
        if (previous.RetryAttempts != current.RetryAttempts)
            diff["RetryAttempts"] = new { Old = previous.RetryAttempts, New = current.RetryAttempts };
        if (previous.EnableLogging != current.EnableLogging)
            diff["EnableLogging"] = new { Old = previous.EnableLogging, New = current.EnableLogging };
        if (previous.LogLevel != current.LogLevel)
            diff["LogLevel"] = new { Old = previous.LogLevel, New = current.LogLevel };
        if (previous.LoadBalancingStrategy != current.LoadBalancingStrategy)
            diff["LoadBalancingStrategy"] = new { Old = previous.LoadBalancingStrategy.ToString(), New = current.LoadBalancingStrategy.ToString() };
        if (previous.MinDelayBetweenScrapersSeconds != current.MinDelayBetweenScrapersSeconds)
            diff["MinDelayBetweenScrapersSeconds"] = new { Old = previous.MinDelayBetweenScrapersSeconds, New = current.MinDelayBetweenScrapersSeconds };

        return diff.Count > 0 ? System.Text.Json.JsonSerializer.Serialize(diff) : null;
    }

    private static void CompareField(List<SettingChangeSummary> changes, string fieldName, string displayName, string? oldValue, string? newValue)
    {
        if (oldValue != newValue)
        {
            changes.Add(new SettingChangeSummary
            {
                FieldName = fieldName,
                DisplayName = displayName,
                OldValue = oldValue,
                NewValue = newValue,
                ChangeType = "Modified"
            });
        }
    }

    private static SystemSettingsHistoryDto MapHistoryToDto(SystemSettingsHistory history)
    {
        return new SystemSettingsHistoryDto
        {
            Id = history.Id,
            Version = history.Version,
            ChangedByUserId = history.ChangedByUserId,
            ChangedByUserName = history.ChangedByUserName,
            ChangeType = history.ChangeType,
            ChangeDescription = history.ChangeDescription,
            SettingsSnapshot = history.SettingsSnapshot,
            ChangesDiff = history.ChangesDiff,
            IpAddress = history.IpAddress,
            CreatedAt = history.CreatedAt,
            IsStable = history.IsStable,
            Notes = history.Notes,
            ApplicationName = history.ApplicationName,
            Environment = history.Environment,
            Timezone = history.Timezone,
            MaxConcurrentScrapers = history.MaxConcurrentScrapers,
            DefaultTimeout = history.DefaultTimeout,
            RetryAttempts = history.RetryAttempts,
            EnableLogging = history.EnableLogging,
            LogLevel = history.LogLevel,
            LoadBalancingStrategy = history.LoadBalancingStrategy,
            MinDelayBetweenScrapersSeconds = history.MinDelayBetweenScrapersSeconds
        };
    }
}
