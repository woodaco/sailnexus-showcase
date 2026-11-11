using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using SailNexus.Constants;
using SailNexus.Models.Configuration;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Services.UrlClassification;

/// <summary>
/// Concrete implementation of <see cref="IUrlExclusionService"/>.
///
/// Caches the full active rule set for 60 s. This is acceptable latency for
/// admin-edited rules (the admin UI calls <see cref="InvalidateCache"/> on
/// every write so edits are immediate for the acting user, and propagate to
/// other instances within 60 s).
/// </summary>
public class UrlExclusionService : IUrlExclusionService
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);

    private const string WwwPrefix = "www.";
    private const string WildcardDomainLogValue = "*";

    private readonly IUrlExclusionRuleRepository _repository;
    private readonly ILogger<UrlExclusionService> _logger;

    // Snapshot cache: rules + expiration. Locked-read/replace to keep the
    // cache atomic even under concurrent invalidations.
    private CachedSnapshot? _snapshot;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    // Compiled regex cache so each rule is only compiled once.
    private readonly ConcurrentDictionary<int, Regex> _compiledRegexCache = new();

    public UrlExclusionService(
        IUrlExclusionRuleRepository repository,
        ILogger<UrlExclusionService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<List<UrlExclusionRule>> ListAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        return await _repository.GetAllAsync(includeInactive, cancellationToken);
    }

    public async Task<UrlExclusionRule?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _repository.GetByIdAsync(id, cancellationToken);
    }

    public async Task<UrlExclusionRule> CreateAsync(UrlExclusionRule rule, CancellationToken cancellationToken = default)
    {
        rule.CreatedAt = DateTime.UtcNow;
        rule.UpdatedAt = rule.CreatedAt;
        _repository.Add(rule);
        await _repository.SaveChangesAsync(cancellationToken);
        InvalidateCache();
        _logger.LogInformation(
            "Created URL exclusion rule {Id}: {RuleType} '{Pattern}' (domain={Domain})",
            rule.Id, rule.RuleType, rule.Pattern, rule.Domain ?? WildcardDomainLogValue);
        return rule;
    }

    public async Task<UrlExclusionRule> UpdateAsync(int id, Action<UrlExclusionRule> mutate, CancellationToken cancellationToken = default)
    {
        var rule = await _repository.GetByIdAsync(id, cancellationToken)
                   ?? throw new KeyNotFoundException($"UrlExclusionRule {id} not found");
        mutate(rule);
        _repository.Update(rule);
        await _repository.SaveChangesAsync(cancellationToken);
        InvalidateCache();
        _logger.LogInformation("Updated URL exclusion rule {Id}", id);
        return rule;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var rule = await _repository.GetByIdAsync(id, cancellationToken);
        if (rule is null)
        {
            return false;
        }
        _repository.Remove(rule);
        await _repository.SaveChangesAsync(cancellationToken);
        InvalidateCache();
        _logger.LogInformation("Deleted URL exclusion rule {Id}", id);
        return true;
    }

    public async Task<bool> IsExcludedAsync(string url, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        var snapshot = await GetSnapshotAsync(cancellationToken);
        var (host, path) = ExtractHostAndPath(url);
        if (host is null)
        {
            // Unparseable URL — let the caller decide; we don't force-exclude.
            return false;
        }

        foreach (var rule in snapshot.Rules)
        {
            if (rule.Domain is not null &&
                !string.Equals(rule.Domain, host, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (Matches(rule, url, path))
            {
                return true;
            }
        }

        return false;
    }

    public void InvalidateCache()
    {
        _snapshot = null;
    }

    // ── Internals ───────────────────────────────────────────────────────────

    private async Task<CachedSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var current = _snapshot;
        if (current is not null && current.ExpiresAt > DateTime.UtcNow)
        {
            return current;
        }

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            // Double-check after acquiring the lock — another thread may
            // have refreshed while we waited.
            current = _snapshot;
            if (current is not null && current.ExpiresAt > DateTime.UtcNow)
            {
                return current;
            }

            var rules = await _repository.GetAllAsync(includeInactive: false, cancellationToken);
            current = new CachedSnapshot(rules, DateTime.UtcNow + CacheTtl);
            _snapshot = current;
            return current;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private bool Matches(UrlExclusionRule rule, string fullUrl, string path)
    {
        switch (rule.RuleType)
        {
            case UrlClassificationDefaults.ExclusionRuleType.Keyword:
                return path.Contains(rule.Pattern, StringComparison.OrdinalIgnoreCase);

            case UrlClassificationDefaults.ExclusionRuleType.PathPattern:
                return GetOrCompile(rule).IsMatch(path);

            case UrlClassificationDefaults.ExclusionRuleType.Regex:
                return GetOrCompile(rule).IsMatch(fullUrl);

            default:
                _logger.LogWarning(
                    "Unknown UrlExclusionRule.RuleType '{RuleType}' on rule {Id}",
                    rule.RuleType, rule.Id);
                return false;
        }
    }

    private Regex GetOrCompile(UrlExclusionRule rule)
    {
        return _compiledRegexCache.GetOrAdd(rule.Id, _ =>
            new Regex(rule.Pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled));
    }

    private static (string? Host, string Path) ExtractHostAndPath(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return (null, url);
        }
        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith(WwwPrefix, StringComparison.Ordinal))
        {
            host = host[WwwPrefix.Length..];
        }
        return (host, uri.AbsolutePath);
    }

    private sealed record CachedSnapshot(List<UrlExclusionRule> Rules, DateTime ExpiresAt);
}
