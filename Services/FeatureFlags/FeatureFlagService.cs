using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.FeatureFlags;
using SailNexus.Models.FeatureFlags;

namespace SailNexus.Services.FeatureFlags;

/// <summary>
/// DB-backed feature flag service. Singleton — owns the in-memory cache;
/// resolves a scoped <see cref="SailboatNexusContext"/> from the service
/// provider for each write.
/// </summary>
public sealed class FeatureFlagService : IFeatureFlagService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<FeatureFlagService> _logger;
    private readonly FeatureFlagBroadcaster _broadcaster;
    private readonly ConcurrentDictionary<FeatureFlagKey, FlagEntry> _cache = new();

    public event EventHandler<FeatureFlagChangedEventArgs>? Changed;

    public FeatureFlagService(
        IServiceScopeFactory scopeFactory,
        ILogger<FeatureFlagService> logger,
        FeatureFlagBroadcaster broadcaster)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _broadcaster = broadcaster;

        // Pre-populate with registry defaults so reads work before InitializeAsync.
        foreach (var def in FeatureFlagRegistry.All)
            _cache[def.Key] = new FlagEntry(def.Default, IsOverridden: false, UpdatedAtUtc: null, UpdatedByUserName: null);
    }

    public async Task InitializeAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var rows = await db.FeatureFlagStates.AsNoTracking().ToListAsync(ct);

        foreach (var def in FeatureFlagRegistry.All)
        {
            var row = rows.FirstOrDefault(r => string.Equals(r.Name, def.Name, StringComparison.OrdinalIgnoreCase));
            if (row is null)
            {
                _cache[def.Key] = new FlagEntry(def.Default, IsOverridden: false, UpdatedAtUtc: null, UpdatedByUserName: null);
            }
            else
            {
                var parsed = FeatureFlagRegistry.Parse(def, row.Value);
                _cache[def.Key] = new FlagEntry(parsed, IsOverridden: true, row.UpdatedAtUtc, row.UpdatedByUserName);
            }
        }

        _logger.LogInformation(
            "FeatureFlagService initialised: {Total} flags ({Overridden} overridden, {Default} default)",
            _cache.Count,
            _cache.Values.Count(e => e.IsOverridden),
            _cache.Values.Count(e => !e.IsOverridden));
    }

    public bool IsEnabled(FeatureFlagKey key)
    {
        var def = FeatureFlagRegistry.Get(key);
        if (def.Kind != FeatureFlagValueKind.Bool)
            throw new InvalidOperationException($"Flag {key} is {def.Kind}, not Bool.");

        var entry = _cache[key];
        return entry.Value is bool b && b;
    }

    public string? GetString(FeatureFlagKey key)
    {
        var def = FeatureFlagRegistry.Get(key);
        if (def.Kind != FeatureFlagValueKind.String)
            throw new InvalidOperationException($"Flag {key} is {def.Kind}, not String.");

        var entry = _cache[key];
        return entry.Value as string;
    }

    public Task<FeatureFlagSnapshot> GetAsync(FeatureFlagKey key, CancellationToken ct)
    {
        var def = FeatureFlagRegistry.Get(key);
        return Task.FromResult(BuildSnapshot(def, _cache[key]));
    }

    public Task<IReadOnlyList<FeatureFlagSnapshot>> GetAllAsync(CancellationToken ct)
    {
        IReadOnlyList<FeatureFlagSnapshot> result = FeatureFlagRegistry.All
            .Select(def => BuildSnapshot(def, _cache[def.Key]))
            .ToList();
        return Task.FromResult(result);
    }

    public async Task<FeatureFlagSnapshot> SetAsync(
        FeatureFlagKey key,
        object? newValue,
        string? changedByUserId,
        string? changedByUserName,
        string? reason,
        CancellationToken ct)
    {
        var def = FeatureFlagRegistry.Get(key);
        var storedValue = FeatureFlagRegistry.ValidateAndNormalize(def, newValue);

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var now = DateTime.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var existing = await db.FeatureFlagStates.FirstOrDefaultAsync(r => r.Name == def.Name, ct);
        var oldStored = existing?.Value;

        if (existing is null)
        {
            db.FeatureFlagStates.Add(new FeatureFlagState
            {
                Name = def.Name,
                Value = storedValue,
                UpdatedAtUtc = now,
                UpdatedByUserId = changedByUserId,
                UpdatedByUserName = changedByUserName,
            });
        }
        else
        {
            existing.Value = storedValue;
            existing.UpdatedAtUtc = now;
            existing.UpdatedByUserId = changedByUserId;
            existing.UpdatedByUserName = changedByUserName;
        }

        db.FeatureFlagAuditEntries.Add(new FeatureFlagAuditEntry
        {
            FlagName = def.Name,
            OldValue = oldStored,
            NewValue = storedValue,
            ChangedAtUtc = now,
            ChangedByUserId = changedByUserId,
            ChangedByUserName = changedByUserName,
            Reason = reason,
        });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var typedValue = FeatureFlagRegistry.Parse(def, storedValue);
        var previous = _cache[key].Value;
        var entry = new FlagEntry(typedValue, IsOverridden: true, now, changedByUserName);
        _cache[key] = entry;

        var snapshot = BuildSnapshot(def, entry);
        RaiseChanged(key, typedValue, previous);
        await _broadcaster.BroadcastChangedAsync(snapshot, ct);

        _logger.LogInformation(
            "Feature flag {Flag} set to {Value} by {User} (reason: {Reason})",
            def.Name, storedValue, changedByUserName ?? "<system>", reason ?? "<none>");

        return snapshot;
    }

    public async Task<FeatureFlagSnapshot> ResetAsync(
        FeatureFlagKey key,
        string? changedByUserId,
        string? changedByUserName,
        string? reason,
        CancellationToken ct)
    {
        var def = FeatureFlagRegistry.Get(key);

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var now = DateTime.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var existing = await db.FeatureFlagStates.FirstOrDefaultAsync(r => r.Name == def.Name, ct);
        var oldStored = existing?.Value;

        if (existing is not null)
            db.FeatureFlagStates.Remove(existing);

        db.FeatureFlagAuditEntries.Add(new FeatureFlagAuditEntry
        {
            FlagName = def.Name,
            OldValue = oldStored,
            NewValue = $"<default:{FormatDefault(def)}>",
            ChangedAtUtc = now,
            ChangedByUserId = changedByUserId,
            ChangedByUserName = changedByUserName,
            Reason = reason,
        });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var previous = _cache[key].Value;
        var entry = new FlagEntry(def.Default, IsOverridden: false, UpdatedAtUtc: null, UpdatedByUserName: null);
        _cache[key] = entry;

        var snapshot = BuildSnapshot(def, entry);
        RaiseChanged(key, def.Default, previous);
        await _broadcaster.BroadcastChangedAsync(snapshot, ct);

        _logger.LogInformation(
            "Feature flag {Flag} reset to default ({Default}) by {User} (reason: {Reason})",
            def.Name, FormatDefault(def), changedByUserName ?? "<system>", reason ?? "<none>");

        return snapshot;
    }

    public async Task<IReadOnlyList<FeatureFlagAuditEntryDto>> GetHistoryAsync(
        FeatureFlagKey? key,
        int skip,
        int take,
        CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var query = db.FeatureFlagAuditEntries.AsNoTracking();
        if (key.HasValue)
        {
            var name = key.Value.ToString();
            query = query.Where(e => e.FlagName == name);
        }

        var rows = await query
            .OrderByDescending(e => e.ChangedAtUtc)
            .Skip(Math.Max(0, skip))
            .Take(Math.Clamp(take, 1, 500))
            .ToListAsync(ct);

        return rows.Select(e => new FeatureFlagAuditEntryDto(
            e.Id, e.FlagName, e.OldValue, e.NewValue, e.ChangedAtUtc,
            e.ChangedByUserId, e.ChangedByUserName, e.Reason)).ToList();
    }

    private void RaiseChanged(FeatureFlagKey key, object? newValue, object? previous)
    {
        try
        {
            Changed?.Invoke(this, new FeatureFlagChangedEventArgs
            {
                Key = key,
                NewValue = newValue,
                PreviousValue = previous,
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Subscriber to FeatureFlagService.Changed threw for flag {Flag}", key);
        }
    }

    private static FeatureFlagSnapshot BuildSnapshot(FeatureFlagDefinition def, FlagEntry entry) =>
        new(
            Name: def.Name,
            Category: def.Category,
            Kind: def.Kind.ToString(),
            CurrentValue: entry.Value,
            DefaultValue: def.Default,
            IsOverridden: entry.IsOverridden,
            Description: def.Description,
            RequiresFlag: def.RequiresFlag?.ToString(),
            UpdatedAtUtc: entry.UpdatedAtUtc,
            UpdatedByUserName: entry.UpdatedByUserName);

    private static string FormatDefault(FeatureFlagDefinition def) => def.Default switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        string s => s,
        _ => def.Default.ToString() ?? "null",
    };

    private sealed record FlagEntry(object? Value, bool IsOverridden, DateTime? UpdatedAtUtc, string? UpdatedByUserName);
}
