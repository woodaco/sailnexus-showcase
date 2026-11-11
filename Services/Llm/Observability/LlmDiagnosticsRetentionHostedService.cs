using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;

namespace SailNexus.Services.Llm.Observability;

/// <summary>
/// Options for <see cref="LlmDiagnosticsRetentionHostedService"/>. Bound from
/// the <c>LlmDiagnosticsRetention</c> configuration section. Defaults keep
/// 30 days of LLM request logs and server health logs.
/// </summary>
public sealed class LlmDiagnosticsRetentionOptions
{
    public const string SectionName = "LlmDiagnosticsRetention";

    /// <summary>Retention threshold in days for <c>LlmRequestLogs</c>.</summary>
    public int RequestLogRetentionDays { get; set; } = 30;

    /// <summary>Retention threshold in days for <c>LlmServerHealthLogs</c>.</summary>
    public int ServerHealthLogRetentionDays { get; set; } = 30;

    /// <summary>How often the retention sweep runs.</summary>
    public TimeSpan SweepInterval { get; set; } = TimeSpan.FromHours(6);

    /// <summary>
    /// Per-batch row cap so a single sweep on a large backlog doesn't lock
    /// the table or blow up the transaction log. Sweeps loop within a pass
    /// until no rows older than the threshold remain.
    /// </summary>
    public int BatchSize { get; set; } = 5_000;
}

/// <summary>
/// Periodic retention sweep for the LLM diagnostics tables. Without this,
/// <c>LlmRequestLogs</c> and <c>LlmServerHealthLogs</c> grow unboundedly —
/// activity-stream traffic alone can produce tens of thousands of rows per
/// day on a busy install. Threshold is operator-configurable via
/// <see cref="LlmDiagnosticsRetentionOptions"/> (default 30 days).
/// </summary>
public sealed class LlmDiagnosticsRetentionHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IOptionsMonitor<LlmDiagnosticsRetentionOptions> _options;
    private readonly ILogger<LlmDiagnosticsRetentionHostedService> _logger;

    public LlmDiagnosticsRetentionHostedService(
        IServiceScopeFactory scopes,
        IOptionsMonitor<LlmDiagnosticsRetentionOptions> options,
        ILogger<LlmDiagnosticsRetentionHostedService> logger)
    {
        _scopes = scopes;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Stagger initial sweep so we don't run during boot-time congestion.
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "LlmDiagnosticsRetention sweep failed");
            }

            try
            {
                await Task.Delay(_options.CurrentValue.SweepInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    private async Task SweepOnceAsync(CancellationToken ct)
    {
        var opts = _options.CurrentValue;
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var requestCutoff = DateTime.UtcNow - TimeSpan.FromDays(opts.RequestLogRetentionDays);
        var healthCutoff = DateTime.UtcNow - TimeSpan.FromDays(opts.ServerHealthLogRetentionDays);

        var requestDeleted = await DeleteInBatchesAsync(
            "LlmRequestLogs",
            () => db.LlmRequestLogs
                .Where(l => l.RequestTimestamp < requestCutoff)
                .OrderBy(l => l.Id)
                .Take(opts.BatchSize),
            db, ct);

        var healthDeleted = await DeleteInBatchesAsync(
            "LlmServerHealthLogs",
            () => db.LlmServerHealthLogs
                .Where(l => l.Timestamp < healthCutoff)
                .OrderBy(l => l.Id)
                .Take(opts.BatchSize),
            db, ct);

        if (requestDeleted > 0 || healthDeleted > 0)
        {
            _logger.LogInformation(
                "LlmDiagnosticsRetention sweep: deleted {Requests} LlmRequestLog rows (>{RequestDays}d) and {Health} LlmServerHealthLog rows (>{HealthDays}d)",
                requestDeleted, opts.RequestLogRetentionDays,
                healthDeleted, opts.ServerHealthLogRetentionDays);
        }
        else
        {
            _logger.LogDebug("LlmDiagnosticsRetention sweep: no rows past retention threshold");
        }
    }

    private static async Task<int> DeleteInBatchesAsync<TEntity>(
        string tableLabel,
        Func<IQueryable<TEntity>> batchQuery,
        SailboatNexusContext db,
        CancellationToken ct)
        where TEntity : class
    {
        var total = 0;
        while (!ct.IsCancellationRequested)
        {
            var batch = await batchQuery().ToListAsync(ct);
            if (batch.Count == 0) break;

            db.Set<TEntity>().RemoveRange(batch);
            total += await db.SaveChangesAsync(ct);

            // Yield between batches so we don't hog the connection.
            await Task.Yield();
        }
        return total;
    }
}
