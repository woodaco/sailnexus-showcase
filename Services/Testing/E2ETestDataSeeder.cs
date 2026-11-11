using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Auth;
using SailNexus.Testing.Contracts;

namespace SailNexus.Services.Testing;

/// <summary>
/// Orchestrator. Drops + recreates both EF schemas, then runs every
/// registered <see cref="IE2EPartialSeeder"/> whose
/// <see cref="IE2EPartialSeeder.Scenarios"/> set contains the active
/// scenario, in <see cref="IE2EPartialSeeder.Order"/> order. Returns
/// the populated <see cref="E2ESeedSnapshot"/>.
///
/// Concurrency: a process-wide <see cref="SemaphoreSlim"/> serializes
/// resets so two scenarios racing each other can't corrupt the shared
/// SQL state. The semaphore is fine-grained — it only covers the
/// reset+seed; ordinary read-only requests keep flowing.
/// </summary>
public sealed class E2ETestDataSeeder : IE2ETestDataSeeder
{
    private static readonly SemaphoreSlim s_resetGate = new(1, 1);

    private readonly SailboatNexusContext _db;
    private readonly IdentityContext _identityDb;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IEnumerable<IE2EPartialSeeder> _partialSeeders;
    private readonly ILogger<E2ETestDataSeeder> _logger;

    private E2ESeedSnapshot _lastSnapshot = E2ESeedSnapshot.Empty;

    public E2ETestDataSeeder(
        SailboatNexusContext db,
        IdentityContext identityDb,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IEnumerable<IE2EPartialSeeder> partialSeeders,
        ILogger<E2ETestDataSeeder> logger)
    {
        _db = db;
        _identityDb = identityDb;
        _userManager = userManager;
        _roleManager = roleManager;
        _partialSeeders = partialSeeders;
        _logger = logger;

        // Boot-time log of the registered pipeline so CI artifacts make
        // it obvious which seeders participate in which scenario without
        // having to run a scenario to find out.
        var ordered = _partialSeeders.OrderBy(s => s.Order).ToList();
        _logger.LogInformation(
            "E2E seeder pipeline registered: {Count} seeders. " +
            "Per-scenario participation: {Map}",
            ordered.Count,
            string.Join("; ", Enum.GetValues<E2ESeedScenario>()
                .Select(sc => $"{sc}=[{string.Join(",",
                    ordered.Where(s => s.Scenarios.Contains(sc))
                        .Select(s => $"{s.Order}:{s.GetType().Name}"))}]")));
    }

    public async Task<E2ESeedSnapshot> ResetAndReseedAsync(
        E2ESeedScenario scenario,
        CancellationToken ct = default)
    {
        // Background services (HeartbeatMonitorService, ScraperHealthMonitor)
        // can write to ScraperConfiguration / ScraperRun rows concurrently with
        // a reset. EF then sees a RowVersion mismatch on the seeder's
        // SaveChangesAsync and throws DbUpdateConcurrencyException → HTTP 409.
        // Retry the whole reset+seed pipeline a few times so a single
        // ill-timed heartbeat tick doesn't fail the test.
        const int maxAttempts = 3;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await ResetAndReseedCoreAsync(scenario, ct);
            }
            catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException) when (attempt < maxAttempts)
            {
                _logger.LogWarning(
                    "E2E reset attempt {Attempt}/{Max} hit DbUpdateConcurrencyException; retrying.",
                    attempt, maxAttempts);
                _db.ChangeTracker.Clear();
                _identityDb.ChangeTracker.Clear();
                await Task.Delay(TimeSpan.FromMilliseconds(250 * attempt), ct);
            }
        }
    }

    private async Task<E2ESeedSnapshot> ResetAndReseedCoreAsync(
        E2ESeedScenario scenario,
        CancellationToken ct)
    {
        await s_resetGate.WaitAsync(ct);
        try
        {
            _logger.LogInformation("E2E reset starting: scenario={Scenario}", scenario);
            var startedAt = DateTime.UtcNow;

            // 1. Fast row-level truncate of both contexts. The CI E2E
            //    stack is fresh on every run (no persistent volumes), so
            //    the schema already matches code on first boot — we only
            //    need to wipe rows between scenarios, not drop/recreate.
            //    Drop+migrate via the database admin manager took 30-60s per
            //    feature; row-truncate runs in well under a second.
            await TruncateAllDataAsync(_db, ct);
            await TruncateAllDataAsync(_identityDb, ct);

            // 2. Empty scenario short-circuits — nothing to seed.
            if (scenario == E2ESeedScenario.Empty)
            {
                _lastSnapshot = E2ESeedSnapshot.Empty with
                {
                    Scenario = E2ESeedScenario.Empty,
                    SeededAtUtc = startedAt,
                };
                return _lastSnapshot;
            }

            // 3. Build a fresh seed context + snapshot accumulator.
            var ctx = new E2ESeedContext
            {
                Db = _db,
                IdentityDb = _identityDb,
                UserManager = _userManager,
                RoleManager = _roleManager,
                Scenario = scenario,
                Builder = new E2ETestDataBuilder(),
            };
            var snapshot = new SnapshotBuilder();

            // 4. Run partial seeders in dependency order, filtered by
            //    scenario participation. Each is responsible for its
            //    own SaveChangesAsync — the orchestrator does NOT batch.
            var pipeline = _partialSeeders
                .Where(s => s.Scenarios.Contains(scenario))
                .OrderBy(s => s.Order)
                .ToList();

            _logger.LogInformation(
                "E2E reset: scenario={Scenario} pipeline={Pipeline}",
                scenario,
                string.Join(" → ", pipeline.Select(s => $"{s.Order}:{s.GetType().Name}")));

            foreach (var seeder in pipeline)
            {
                try
                {
                    await seeder.SeedAsync(ctx, snapshot, ct);
                    await _db.SaveChangesAsync(ct);
                }
                catch (Exception exc)
                {
                    _logger.LogError(exc,
                        "E2E partial seeder {SeederType} failed at order {Order}",
                        seeder.GetType().Name, seeder.Order);
                    throw;
                }
            }

            _lastSnapshot = snapshot.Build(scenario, startedAt);

            _logger.LogInformation(
                "E2E reset complete: scenario={Scenario} users={U} boats={B} took={Ms}ms",
                scenario,
                _lastSnapshot.Users.Count,
                _lastSnapshot.Boats.Count,
                (DateTime.UtcNow - startedAt).TotalMilliseconds);

            return _lastSnapshot;
        }
        finally
        {
            s_resetGate.Release();
        }
    }

    public Task<E2ESeedSnapshot> GetCurrentSnapshotAsync(CancellationToken ct = default)
        => Task.FromResult(_lastSnapshot);

    /// <summary>
    /// Disables all FK constraints, deletes every row from every user
    /// table (skipping EF migration history + ASP.NET Identity schema
    /// metadata), then re-enables constraints. Schema-agnostic — safe
    /// to add new tables without updating this code.
    /// </summary>
    /// <summary>
    /// Tables that MUST survive a per-scenario reset. Migration history
    /// is obvious; the managed-LLM infra tables hold rows seeded once
    /// at backend boot by <c>E2ELlmBootstrapHostedService</c> — wiping
    /// them between scenarios would orphan the running llama-server
    /// containers, force the reconciler to kill them, and force a 90s
    /// re-spawn that the next scenario can't wait for. None of these
    /// tables are user-visible test data; no scenario asserts against
    /// them.
    /// </summary>
    private static readonly string[] InfraTablesPreservedAcrossResets =
    [
        "__EFMigrationsHistory",
        "LlmModelFiles",
        "ManagedLlmInstances",
        "LlmServers",
        "LlmServerModelConfigs",
        "LlmServerHealthLogs",
        "ManagedGpuAllocations",
        "DockerEngines",
    ];

    /// <summary>
    /// Schemas never touched by a reset. Hangfire keeps its server
    /// registry, locks and job state in the <c>HangFire</c> schema of
    /// the same database (Program.cs <c>SchemaName = "HangFire"</c>);
    /// wiping it per scenario deleted the live server row, so every
    /// heartbeat logged "considered dead" and restarted the server —
    /// 30-40 times per E2E shard.
    /// </summary>
    private static readonly string[] SchemasPreservedAcrossResets =
    [
        "HangFire",
    ];

    private static async Task TruncateAllDataAsync(DbContext ctx, CancellationToken ct)
    {
        // Build the truncate batch in our session so QUOTED_IDENTIFIER /
        // ANSI_NULLS apply to the DELETEs. sp_MSforeachtable can't be used —
        // it's a stored procedure whose SET options are captured at CREATE
        // time, so setting them in our session has no effect on its DELETEs.
        // Tables with filtered indexes (Identity uses these) reject DELETE
        // unless QUOTED_IDENTIFIER is ON in the executing session.
        var skipList = string.Join(", ",
            InfraTablesPreservedAcrossResets.Select(n => $"N'{n}'"));
        var schemaSkipList = string.Join(", ",
            SchemasPreservedAcrossResets.Select(n => $"N'{n}'"));
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("SET QUOTED_IDENTIFIER ON;");
        sb.AppendLine("SET ANSI_NULLS ON;");
        sb.AppendLine("DECLARE @sql NVARCHAR(MAX) = N'';");
        // Disable FK constraints (skip preserved tables so their FK
        // contracts stay enforced even mid-reset).
        sb.AppendLine($"SELECT @sql = @sql + N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) + N' NOCHECK CONSTRAINT ALL;' FROM sys.tables WHERE is_ms_shipped = 0 AND name NOT IN ({skipList}) AND SCHEMA_NAME(schema_id) NOT IN ({schemaSkipList});");
        sb.AppendLine("EXEC sp_executesql @sql;");
        sb.AppendLine("SET @sql = N'';");
        // DELETE every non-preserved user table. TABLOCKX holds an exclusive
        // table lock until the surrounding transaction commits, so a
        // background writer (the anti-bot DomainStrategyCaches refresher
        // right after boot, for one) cannot slip a row in between the
        // DELETE and the WITH CHECK below — that race surfaced as
        // "ALTER TABLE conflicted with FK_DomainStrategyCaches_…" and
        // failed every scenario of the first feature after a backend start.
        sb.AppendLine($"SELECT @sql = @sql + N'DELETE FROM ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) + N' WITH (TABLOCKX);' FROM sys.tables WHERE is_ms_shipped = 0 AND name NOT IN ({skipList}) AND SCHEMA_NAME(schema_id) NOT IN ({schemaSkipList});");
        sb.AppendLine("EXEC sp_executesql @sql;");
        sb.AppendLine("SET @sql = N'';");
        // Re-enable FK constraints
        sb.AppendLine($"SELECT @sql = @sql + N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) + N' WITH CHECK CHECK CONSTRAINT ALL;' FROM sys.tables WHERE is_ms_shipped = 0 AND name NOT IN ({skipList}) AND SCHEMA_NAME(schema_id) NOT IN ({schemaSkipList});");
        sb.AppendLine("EXEC sp_executesql @sql;");
        sb.AppendLine("SET @sql = N'';");
        // Reseed identity columns on truncated tables only — preserved
        // infra tables keep their counters so existing FKs stay valid.
        sb.AppendLine($"SELECT @sql = @sql + N'DBCC CHECKIDENT(''' + SCHEMA_NAME(t.schema_id) + N'.' + t.name + N''', RESEED, 0);' FROM sys.tables t INNER JOIN sys.identity_columns ic ON ic.object_id = t.object_id WHERE t.is_ms_shipped = 0 AND t.name NOT IN ({skipList}) AND SCHEMA_NAME(t.schema_id) NOT IN ({schemaSkipList});");
        sb.AppendLine("EXEC sp_executesql @sql;");
        var batch = sb.ToString();

        // One transaction around disable → delete → re-enable → reseed:
        // the constraint re-check must see exactly the rows the DELETEs
        // left, and the table locks taken above are released on commit.
        // The SQL Server retrying execution strategy refuses user-initiated
        // transactions outside ExecuteAsync.
        var strategy = ctx.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await ctx.Database.BeginTransactionAsync(ct);
            await ctx.Database.ExecuteSqlRawAsync(batch, ct);
            await tx.CommitAsync(ct);
        });
    }
}
