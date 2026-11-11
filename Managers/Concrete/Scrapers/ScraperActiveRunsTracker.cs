using System.Collections.Concurrent;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// Singleton tracker for in-flight scraper runs initiated by
/// <see cref="ScraperLifecycleManager"/>. Maps scraper-run ID (master DB
/// primary key) → python-side numeric run ID. Read by the polling timer +
/// the admin stop path; written by run start/stop callsites + the stream
/// callback handler's <c>CleanupActiveRun</c>. Replaces the pre-split
/// <c>private readonly ConcurrentDictionary&lt;int,int&gt; _activeRuns</c>
/// field on the god-class so multiple narrow services (Lifecycle, Admin,
/// Health) can share the same in-process state.
/// </summary>
public sealed class ScraperActiveRunsTracker
{
    private readonly ConcurrentDictionary<int, int> _activeRuns = new();

    public void Track(int runId, int pythonRunId) => _activeRuns[runId] = pythonRunId;

    public bool TryRemove(int runId, out int pythonRunId) => _activeRuns.TryRemove(runId, out pythonRunId);

    public bool ContainsKey(int runId) => _activeRuns.ContainsKey(runId);

    public bool TryGetValue(int runId, out int pythonRunId) => _activeRuns.TryGetValue(runId, out pythonRunId);

    public int Count => _activeRuns.Count;

    public List<KeyValuePair<int, int>> ToList() => _activeRuns.ToList();

    public bool Any() => !_activeRuns.IsEmpty;
}
