using System.Data;
using System.Text.Json;
using Hangfire;
using Microsoft.Data.SqlClient;

namespace SailNexus.Infrastructure.Hangfire;

/// <summary>
/// Startup hook that deletes Hangfire job records whose serialized type
/// name no longer resolves to a concrete class in this build.
///
/// <para>
/// When code is refactored, renamed, or deleted, any queued/scheduled
/// Hangfire jobs referencing the old type name become un-executable. The
/// worker would normally probe the resolver, fail, and log a confusing
/// error every poll cycle. We pre-clean the DB once at startup so the
/// worker never sees those rows.
/// </para>
///
/// <para>
/// Scope: only touches rows in the default HangFire schema's
/// <c>HangFire.Job</c> table. Only deletes rows whose stored type
/// <see cref="HangfireJobTypeRegistry.Resolve(string)"/> returns null for.
/// No side effects on currently-executing jobs (Hangfire holds a lock).
/// </para>
/// </summary>
public static class StaleJobPurger
{
    /// <summary>
    /// Run the purge against the configured Hangfire SQL Server connection.
    /// Safe to call at every boot; a no-op when no stale rows exist.
    /// </summary>
    /// <param name="connectionString">
    /// SQL Server connection string pointing at the same database Hangfire
    /// is using. Typically <c>builder.Configuration.GetConnectionString("DefaultConnection")</c>.
    /// </param>
    /// <param name="logger">Logger for info/warn output.</param>
    /// <returns>Number of job rows deleted.</returns>
    public static async Task<int> PurgeAsync(string connectionString, ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            logger.LogDebug("StaleJobPurger: no connection string — skipping");
            return 0;
        }

        // Ensure the registry has built its maps and log the count. This
        // also triggers the assembly scan before Hangfire starts its worker
        // loop, so the first real job resolution is a dictionary hit.
        var registeredCount = HangfireJobTypeRegistry.Count;
        logger.LogInformation(
            "HangfireJobTypeRegistry: registered {Count} job types from SailNexus assembly",
            registeredCount);

        if (registeredCount == 0)
        {
            logger.LogWarning(
                "StaleJobPurger: type registry is empty; skipping purge to avoid " +
                "deleting every Hangfire job row. Check assembly scan logic.");
            return 0;
        }

        try
        {
            await using var conn = new SqlConnection(connectionString);
            await conn.OpenAsync();

            var oneShotDeleted = await PurgeOneShotJobsAsync(conn, logger);
            var recurringDeleted = await PurgeRecurringJobsAsync(conn, logger);

            var total = oneShotDeleted + recurringDeleted;
            logger.LogInformation(
                "StaleJobPurger: complete — purged {OneShot} one-shot + {Recurring} recurring = {Total}",
                oneShotDeleted, recurringDeleted, total);
            return total;
        }
        catch (Exception exc)
        {
            logger.LogWarning(exc, "StaleJobPurger: purge failed — continuing startup");
            return 0;
        }
    }

    /// <summary>
    /// Combined resolvability check: use the registry first (fast path,
    /// no reflection exceptions), then fall back to <see cref="Type.GetType"/>
    /// for types the registry didn't scan (cross-assembly references,
    /// Hangfire-internal types). Only returns false when BOTH sources
    /// say "unknown" — which is the correct signal to purge.
    /// </summary>
    private static bool IsTypeResolvable(string typeName)
    {
        if (HangfireJobTypeRegistry.Resolve(typeName) is not null)
        {
            return true;
        }
        try
        {
            return Type.GetType(typeName, throwOnError: false) is not null;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Purge rows from <c>HangFire.Job</c> (one-shot / scheduled / enqueued
    /// jobs) whose stored InvocationData references a type the registry
    /// cannot resolve.
    /// </summary>
    private static async Task<int> PurgeOneShotJobsAsync(SqlConnection conn, ILogger logger)
    {
        const string jobTable = "[HangFire].[Job]";

        var rows = new List<(long id, string typeName)>();
        await using (var cmd = new SqlCommand(
            $"SELECT Id, InvocationData FROM {jobTable} WHERE StateName IN ('Scheduled','Enqueued','Awaiting','Processing','Failed')",
            conn))
        {
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var id = reader.GetInt64(0);
                var invocationData = reader.IsDBNull(1) ? null : reader.GetString(1);
                if (string.IsNullOrEmpty(invocationData))
                {
                    continue;
                }

                var typeName = ExtractTypeName(invocationData);
                if (!string.IsNullOrEmpty(typeName))
                {
                    rows.Add((id, typeName!));
                }
            }
        }

        var stale = rows.Where(r => !IsTypeResolvable(r.typeName)).ToList();
        if (stale.Count == 0)
        {
            return 0;
        }

        var ids = string.Join(",", stale.Select(r => r.id.ToString()));
        await using var deleteCmd = new SqlCommand(
            $"DELETE FROM {jobTable} WHERE Id IN ({ids})",
            conn);
        var deleted = await deleteCmd.ExecuteNonQueryAsync();

        logger.LogInformation(
            "StaleJobPurger: purged {Count} stale Hangfire one-shot jobs (types: {TypePreview})",
            deleted,
            string.Join(", ", stale.Select(r => r.typeName).Distinct().Take(5)));

        return deleted;
    }

    /// <summary>
    /// Purge recurring jobs whose <c>Job</c> hash entry references a type
    /// the registry cannot resolve.
    ///
    /// <para>
    /// Hangfire stores recurring jobs across two tables:
    /// <list type="bullet">
    /// <item><c>HangFire.Hash</c> — rows with
    ///   <c>Key = 'recurring-job:&lt;id&gt;'</c> carrying the InvocationData
    ///   JSON in <c>Field = 'Job'</c>, plus <c>Cron</c>, <c>NextExecution</c>,
    ///   <c>Queue</c>, <c>TimeZoneId</c>, <c>CreatedAt</c>, etc. as sibling rows.</item>
    /// <item><c>HangFire.Set</c> — rows with <c>Key = 'recurring-jobs'</c>
    ///   and <c>Value = &lt;id&gt;</c> gating which recurring jobs the
    ///   scheduler iterates.</item>
    /// </list>
    /// We remove both so the scheduler stops trying to deserialize the
    /// missing type every 15 seconds.
    /// </para>
    /// </summary>
    private static async Task<int> PurgeRecurringJobsAsync(SqlConnection conn, ILogger logger)
    {
        const string hashTable = "[HangFire].[Hash]";
        const string setTable = "[HangFire].[Set]";

        // Step 1: collect every (recurring-job key, InvocationData) pair.
        var recurring = new List<(string key, string typeName)>();
        await using (var cmd = new SqlCommand(
            $"SELECT [Key], [Value] FROM {hashTable} WHERE [Key] LIKE 'recurring-job:%' AND [Field] = 'Job'",
            conn))
        {
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var key = reader.GetString(0);
                var invocationData = reader.IsDBNull(1) ? null : reader.GetString(1);
                if (string.IsNullOrEmpty(invocationData))
                {
                    continue;
                }

                var typeName = ExtractTypeName(invocationData);
                if (!string.IsNullOrEmpty(typeName))
                {
                    recurring.Add((key, typeName!));
                }
            }
        }

        var stale = recurring.Where(r => !IsTypeResolvable(r.typeName)).ToList();
        if (stale.Count == 0)
        {
            return 0;
        }

        // Step 2: delete Hash rows for each stale recurring job key, and
        // remove the corresponding Set row so the scheduler stops visiting it.
        var deleted = 0;
        foreach (var (key, _) in stale)
        {
            // key format: "recurring-job:<id>" — the Set row carries just "<id>"
            var id = key.StartsWith("recurring-job:", StringComparison.Ordinal)
                ? key["recurring-job:".Length..]
                : key;

            await using (var delHash = new SqlCommand(
                $"DELETE FROM {hashTable} WHERE [Key] = @k",
                conn))
            {
                delHash.Parameters.AddWithValue("@k", key);
                await delHash.ExecuteNonQueryAsync();
            }

            await using (var delSet = new SqlCommand(
                $"DELETE FROM {setTable} WHERE [Key] = 'recurring-jobs' AND [Value] = @v",
                conn))
            {
                delSet.Parameters.AddWithValue("@v", id);
                await delSet.ExecuteNonQueryAsync();
            }

            deleted++;
        }

        logger.LogInformation(
            "StaleJobPurger: purged {Count} stale recurring jobs (ids: {IdPreview}; types: {TypePreview})",
            deleted,
            string.Join(", ", stale.Select(r => r.key.Replace("recurring-job:", "", StringComparison.Ordinal)).Take(10)),
            string.Join(", ", stale.Select(r => r.typeName).Distinct().Take(5)));

        return deleted;
    }

    /// <summary>
    /// Extract the <c>Type</c> field from a Hangfire InvocationData JSON blob.
    /// Returns null if the JSON is malformed or the field is missing.
    /// </summary>
    private static string? ExtractTypeName(string invocationDataJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(invocationDataJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("Type", out var typeElement))
            {
                return typeElement.GetString();
            }
        }
        catch (JsonException)
        {
            // Malformed — treat as unknown, caller will decide whether to delete
        }
        return null;
    }
}
