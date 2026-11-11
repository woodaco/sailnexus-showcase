using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Managers.Concrete.Configuration;

/// <summary>
/// Shared EF SaveChanges helper extracted from the legacy
/// ConfigurationManager partial-class god-class as part of T-0688
/// (Wave F sub-slice 2 — Config family). Four narrow Config managers
/// (Scraper service, Service URL, Quality thresholds, Resilience) call
/// SaveWithFallbackAsync to work around the EF tracker returning 0 saved
/// rows when an entity was hydrated through a different context — in that
/// case we fall back to a direct UPDATE on the row's UpdatedAt column so
/// the admin UI's "last updated" field still ticks.
///
/// The fallback is skipped for in-memory SQLite (used by the in-process
/// integration-test factory) because in-memory doesn't speak raw SQL.
/// </summary>
internal static class ConfigurationSaveHelpers
{
    /// <summary>
    /// Saves changes with fallback to direct SQL if EF tracking issues
    /// prevent normal saves. Behavior-preserving lift from
    /// <c>ConfigurationManager.SystemSettings.cs</c>'s former private
    /// <c>SaveWithFallbackAsync&lt;T&gt;</c>.
    /// </summary>
    public static async Task SaveWithFallbackAsync<T>(
        SailboatNexusContext context,
        ILogger logger,
        T entity,
        string tableName,
        CancellationToken cancellationToken = default) where T : class
    {
        var entry = context.Entry(entity);

        if (entry.State == EntityState.Detached)
        {
            context.Set<T>().Update(entity);
        }
        else
        {
            entry.State = EntityState.Modified;
        }

        var savedCount = await context.SaveChangesAsync(cancellationToken);

        if (savedCount == 0 && !context.Database.IsInMemory())
        {
            logger.LogWarning("{Table}: SaveChangesAsync returned 0 - using direct SQL update as fallback.", tableName);

            var idProperty = typeof(T).GetProperty("Id");
            if (idProperty != null)
            {
                var id = idProperty.GetValue(entity);
                await context.Database.ExecuteSqlRawAsync(
                    "UPDATE " + tableName + " SET UpdatedAt = GETUTCDATE() WHERE Id = {0}",
                    new object[] { id! }, cancellationToken);
            }
        }
    }
}
