using SailNexus.Models.Configuration;

namespace SailNexus.Services.Configuration;

/// <summary>
/// In-process snapshot of <see cref="SystemSettings"/>. Provides a thread-safe
/// view of the latest persisted settings without going to the database, plus a
/// change event that in-process subscribers (the scraper concurrency gate, the
/// PythonScraperService Polly policies, etc.) use to react to admin updates
/// without restarts.
///
/// The store is hydrated from the database on startup by
/// <see cref="SystemSettingsLiveStoreInitializer"/> and updated by
/// <see cref="SailNexus.Managers.Concrete.ConfigurationManager"/> after every
/// successful save / rollback / reset.
/// </summary>
public interface ISystemSettingsLiveStore
{
    /// <summary>
    /// Latest snapshot. Reads are atomic via <c>Volatile.Read</c>. Returns a
    /// stub instance with model defaults if the store has not been hydrated
    /// yet (so callers never see null).
    /// </summary>
    SystemSettings Current { get; }

    /// <summary>
    /// Replace the current snapshot with <paramref name="settings"/> and fire
    /// <see cref="Changed"/> synchronously. Subscribers should be cheap
    /// (resize a semaphore, rebuild a Polly policy) — they run on the caller's
    /// thread.
    /// </summary>
    void Update(SystemSettings settings);

    /// <summary>
    /// Fired synchronously inside <see cref="Update"/> after the snapshot has
    /// been swapped. Subscribers receive the new value.
    /// </summary>
    event Action<SystemSettings>? Changed;
}
