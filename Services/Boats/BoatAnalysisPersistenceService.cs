using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Boats.Analysis;
using SailNexus.DTOs.Common;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Models.Catalog;
using SailNexus.Services.DomainEvents;
using System.Text.Json;

namespace SailNexus.Services.Boats;

public class BoatAnalysisPersistenceService : IBoatAnalysisPersistenceService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<BoatAnalysisPersistenceService> _logger;
    private readonly ICatalogDomainEventPublisher _domainEvents;
    private readonly IOutboxNotifier _outboxNotifier;

    public BoatAnalysisPersistenceService(
        SailboatNexusContext context,
        ILogger<BoatAnalysisPersistenceService> logger,
        ICatalogDomainEventPublisher domainEvents,
        IOutboxNotifier outboxNotifier)
    {
        _context = context;
        _logger = logger;
        _domainEvents = domainEvents;
        _outboxNotifier = outboxNotifier;
    }

    public async Task<AIAnalysisBundle?> GetStoredAnalysisAsync(int listingId, CancellationToken ct = default)
    {
        var listing = await _context.BoatListings
            .AsNoTracking()
            .Where(b => b.Id == listingId)
            .Select(b => new BoatListing
            {
                Id = b.Id,
                Title = b.Title,
                SourceUrl = b.SourceUrl,
                Source = b.Source,
                ConditionAnalysisJson = b.ConditionAnalysisJson,
                MarketAnalysisJson = b.MarketAnalysisJson,
                NegotiationAnalysisJson = b.NegotiationAnalysisJson,
                AuthenticityAnalysisJson = b.AuthenticityAnalysisJson,
                ConditionAnalyzedAt = b.ConditionAnalyzedAt,
                MarketAnalyzedAt = b.MarketAnalyzedAt,
                NegotiationAnalyzedAt = b.NegotiationAnalyzedAt,
                AuthenticityAnalyzedAt = b.AuthenticityAnalyzedAt
            })
            .FirstOrDefaultAsync(ct);

        if (listing == null) return null;

        return AIAnalysisBundle.FromListing(listing);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<int, AIAnalysisBundle>> GetStoredAnalysesAsync(
        IReadOnlyCollection<int> listingIds,
        CancellationToken ct = default)
    {
        if (listingIds == null || listingIds.Count == 0)
        {
            return new Dictionary<int, AIAnalysisBundle>();
        }

        var distinctIds = listingIds.Distinct().ToList();

        var rows = await _context.BoatListings
            .AsNoTracking()
            .Where(b => distinctIds.Contains(b.Id))
            .Select(b => new BoatListing
            {
                Id = b.Id,
                Title = b.Title,
                SourceUrl = b.SourceUrl,
                Source = b.Source,
                ConditionAnalysisJson = b.ConditionAnalysisJson,
                MarketAnalysisJson = b.MarketAnalysisJson,
                NegotiationAnalysisJson = b.NegotiationAnalysisJson,
                AuthenticityAnalysisJson = b.AuthenticityAnalysisJson,
                ConditionAnalyzedAt = b.ConditionAnalyzedAt,
                MarketAnalyzedAt = b.MarketAnalyzedAt,
                NegotiationAnalyzedAt = b.NegotiationAnalyzedAt,
                AuthenticityAnalyzedAt = b.AuthenticityAnalyzedAt
            })
            .ToListAsync(ct);

        var result = new Dictionary<int, AIAnalysisBundle>(rows.Count);
        foreach (var listing in rows)
        {
            var bundle = AIAnalysisBundle.FromListing(listing);
            if (bundle != null)
            {
                result[listing.Id] = bundle;
            }
        }
        return result;
    }

    public async Task<StatusTransition> SaveComponentResultAsync(
        int listingId, Guid batchId, AnalysisComponent component,
        object result, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(result);
        var now = DateTime.UtcNow;

        var (jsonCol, tsCol) = ColumnNames(component);
        var scoreUpdate = component switch
        {
            AnalysisComponent.Condition when result is BoatConditionAnalysis c =>
                $", [ConditionScore] = {c.ConditionScore}",
            AnalysisComponent.Market when result is DealAnalysisResult m =>
                $", [DealScore] = {m.DealScore}, [MarketPosition] = '{DeriveMarketPosition(m.DealScore)}'",
            AnalysisComponent.Authenticity when result is ListingAuthenticityScore a =>
                $", [AuthenticityScore] = {a.AuthenticityScore}",
            _ => ""
        };

        var sql = BuildAtomicUpdateSql(jsonCol, tsCol, scoreUpdate, isSuccess: true);

        var transition = await ExecuteAtomicUpdate(sql, listingId, batchId, json, now, ct);

        if (transition.WasStaleBatch)
        {
            _logger.LogDebug(
                "Stale batch for listing {ListingId} component {Component} — batch {BatchId} superseded",
                listingId, component, batchId);
            return transition;
        }

        if (component == AnalysisComponent.Market && result is DealAnalysisResult deal)
        {
            await HandleDealScoreChange(listingId, deal.DealScore, ct);
        }

        _logger.LogDebug(
            "Saved {Component} result for listing {ListingId} batch {BatchId} — {Old} → {New}",
            component, listingId, batchId, transition.OldStatus, transition.NewStatus);

        return transition;
    }

    public async Task<StatusTransition> SaveComponentFailureAsync(
        int listingId, Guid batchId, AnalysisComponent component,
        string errorMessage, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var (_, tsCol) = ColumnNames(component);
        var message = $"[{component}] {Truncate(errorMessage, 480)}";

        // Read prior status BEFORE the update, scoped to the active batch.
        // If the batch is already superseded, we treat this as a stale-batch no-op.
        var prior = await _context.BoatListings
            .AsNoTracking()
            .Where(b => b.Id == listingId && b.AnalysisBatchId == batchId)
            .Select(b => new
            {
                b.AnalysisStatus,
                ConditionAt = b.ConditionAnalyzedAt,
                MarketAt = b.MarketAnalyzedAt,
                NegotiationAt = b.NegotiationAnalyzedAt,
                AuthenticityAt = b.AuthenticityAnalyzedAt
            })
            .FirstOrDefaultAsync(ct);

        if (prior == null)
        {
            _logger.LogDebug(
                "Stale batch for listing {ListingId} component {Component} failure — batch {BatchId} superseded",
                listingId, component, batchId);
            return new StatusTransition(AnalysisStatus.Queued, AnalysisStatus.Queued, WasStaleBatch: true);
        }

        // Idempotency guard: if this component's timestamp is already set for this
        // batch, the failure was already recorded on a prior Hangfire attempt.
        // Returning a no-op transition prevents AnalysisFailureCount double-counting.
        var componentAlreadyRecorded = component switch
        {
            AnalysisComponent.Condition => prior.ConditionAt.HasValue,
            AnalysisComponent.Market => prior.MarketAt.HasValue,
            AnalysisComponent.Negotiation => prior.NegotiationAt.HasValue,
            AnalysisComponent.Authenticity => prior.AuthenticityAt.HasValue,
            _ => false
        };

        var oldStatus = ParseStatus(prior.AnalysisStatus);

        if (componentAlreadyRecorded)
        {
            _logger.LogDebug(
                "Idempotent skip: listing {ListingId} component {Component} failure already recorded for batch {BatchId}",
                listingId, component, batchId);
            return new StatusTransition(oldStatus, oldStatus, WasStaleBatch: false);
        }

        // ExecuteSqlRawAsync runs the UPDATE and returns affected row count.
        // The WHERE clause includes the timestamp-null guard so a concurrent
        // retry that lost the race becomes a 0-row no-op rather than a
        // double-increment.
        var sql = $@"
UPDATE [BoatListings]
SET [{tsCol}] = @now,
    [AnalysisFailureCount] = [AnalysisFailureCount] + 1,
    [LastAnalysisErrorMessage] = @errorMsg,
    [AnalysisStatus] = {TerminalStatusCaseExpression(tsCol)}
WHERE [Id] = @id AND [AnalysisBatchId] = @batchId AND [{tsCol}] IS NULL";

        var parameters = new[]
        {
            new SqlParameter("@id", listingId),
            new SqlParameter("@batchId", batchId),
            new SqlParameter("@now", now),
            new SqlParameter("@errorMsg", message),
            new SqlParameter("@json", DBNull.Value)
        };

        var affected = await _context.Database.ExecuteSqlRawAsync(sql, parameters, ct);

        if (affected == 0)
        {
            // Lost the race to a concurrent writer (or batch flipped). Re-read
            // the current status; if the batch is gone, surface a stale result.
            var current = await _context.BoatListings
                .AsNoTracking()
                .Where(b => b.Id == listingId && b.AnalysisBatchId == batchId)
                .Select(b => b.AnalysisStatus)
                .FirstOrDefaultAsync(ct);

            if (current == null)
            {
                return new StatusTransition(AnalysisStatus.Queued, AnalysisStatus.Queued, WasStaleBatch: true);
            }

            return new StatusTransition(oldStatus, ParseStatus(current), WasStaleBatch: false);
        }

        var newStatusRaw = await _context.BoatListings
            .AsNoTracking()
            .Where(b => b.Id == listingId && b.AnalysisBatchId == batchId)
            .Select(b => b.AnalysisStatus)
            .FirstOrDefaultAsync(ct);

        return new StatusTransition(oldStatus, ParseStatus(newStatusRaw), WasStaleBatch: false);
    }

    public async Task<(AnalysisStatus Status, Guid? BatchId)> OpenBatchAsync(
        int listingId, Guid batchId, CancellationToken ct = default)
    {
        var prior = await _context.BoatListings
            .Where(b => b.Id == listingId)
            .Select(b => new { b.AnalysisStatus, b.AnalysisBatchId })
            .FirstOrDefaultAsync(ct);

        if (prior == null)
            throw new InvalidOperationException($"Listing {listingId} not found");

        var priorStatus = ParseStatus(prior.AnalysisStatus);

        await _context.BoatListings
            .Where(b => b.Id == listingId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.AnalysisBatchId, batchId)
                .SetProperty(b => b.AnalysisStatus, nameof(AnalysisStatus.Queued))
                .SetProperty(b => b.ConditionAnalyzedAt, (DateTime?)null)
                .SetProperty(b => b.MarketAnalyzedAt, (DateTime?)null)
                .SetProperty(b => b.NegotiationAnalyzedAt, (DateTime?)null)
                .SetProperty(b => b.AuthenticityAnalyzedAt, (DateTime?)null)
                .SetProperty(b => b.ConditionAnalysisJson, (string?)null)
                .SetProperty(b => b.MarketAnalysisJson, (string?)null)
                .SetProperty(b => b.NegotiationAnalysisJson, (string?)null)
                .SetProperty(b => b.AuthenticityAnalysisJson, (string?)null)
                .SetProperty(b => b.LastAnalysisErrorMessage, (string?)null)
                .SetProperty(b => b.AnalysisFailureCount, 0), ct);

        _logger.LogInformation(
            "Opened analysis batch {BatchId} for listing {ListingId} (prior status: {PriorStatus})",
            batchId, listingId, priorStatus);

        return (priorStatus, prior.AnalysisBatchId);
    }

    public async Task InvalidateAnalysisAsync(int listingId, CancellationToken ct = default)
    {
        await _context.BoatListings
            .Where(b => b.Id == listingId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.AnalysisStatus, nameof(AnalysisStatus.NeverAnalyzed))
                .SetProperty(b => b.AnalysisBatchId, (Guid?)null)
                .SetProperty(b => b.ConditionAnalyzedAt, (DateTime?)null)
                .SetProperty(b => b.MarketAnalyzedAt, (DateTime?)null)
                .SetProperty(b => b.NegotiationAnalyzedAt, (DateTime?)null)
                .SetProperty(b => b.AuthenticityAnalyzedAt, (DateTime?)null)
                .SetProperty(b => b.ConditionAnalysisJson, (string?)null)
                .SetProperty(b => b.MarketAnalysisJson, (string?)null)
                .SetProperty(b => b.NegotiationAnalysisJson, (string?)null)
                .SetProperty(b => b.AuthenticityAnalysisJson, (string?)null)
                .SetProperty(b => b.LastAnalysisErrorMessage, (string?)null)
                .SetProperty(b => b.AnalysisFailureCount, 0), ct);

        _logger.LogDebug("Invalidated AI analysis for listing {ListingId}", listingId);
    }

    public async Task<List<int>> GetListingsNeedingAnalysisAsync(int batchSize = 100, CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-30);

        var listingIds = await _context.BoatListings
            .Where(b => b.IsActive && !b.IsDeleted)
            .Where(b =>
                b.ConditionAnalyzedAt == null || b.ConditionAnalyzedAt < cutoff
                || b.MarketAnalyzedAt == null || b.MarketAnalyzedAt < cutoff
                || b.NegotiationAnalyzedAt == null || b.NegotiationAnalyzedAt < cutoff
                || b.AuthenticityAnalyzedAt == null || b.AuthenticityAnalyzedAt < cutoff)
            .Where(b => b.AnalysisStatus != nameof(AnalysisStatus.Queued)
                     && b.AnalysisStatus != nameof(AnalysisStatus.InProgress))
            .OrderByDescending(b => b.LastSeenDate)
            .ThenByDescending(b => b.Id)
            .Take(batchSize)
            .Select(b => b.Id)
            .ToListAsync(ct);

        _logger.LogDebug("Found {Count} listings needing AI analysis refresh", listingIds.Count);
        return listingIds;
    }

    // ── Internals ──────────────────────────────────────────────────────────

    private async Task<StatusTransition> ExecuteAtomicUpdate(
        string sql, int listingId, Guid batchId, string json, DateTime now, CancellationToken ct)
    {
        // EF Core's SqlQueryRaw cannot run an UPDATE … OUTPUT statement: the
        // provider wraps the user SQL in a SELECT projection and injects an
        // internal `@json` parameter for change tracking, which produces
        // "Must declare the scalar variable '@json'" / "Incorrect syntax near
        // 'OUTPUT'" SqlExceptions and triggers Hangfire retry storms (T-0383).
        // SaveComponentFailureAsync sidesteps this with ExecuteSqlRawAsync
        // because it does not need the (oldStatus, newStatus) rowset; the
        // success path here does, so we drop down to raw ADO via the EF
        // connection.
        var connection = _context.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await connection.OpenAsync(ct);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.Parameters.Add(new SqlParameter("@id", listingId));
            command.Parameters.Add(new SqlParameter("@batchId", batchId));
            command.Parameters.Add(new SqlParameter("@json", json));
            command.Parameters.Add(new SqlParameter("@now", now));

            await using var reader = await command.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct))
            {
                return new StatusTransition(AnalysisStatus.Queued, AnalysisStatus.Queued, WasStaleBatch: true);
            }

            var oldOrdinal = reader.GetOrdinal("OldStatus");
            var newOrdinal = reader.GetOrdinal("NewStatus");
            var oldStatus = reader.IsDBNull(oldOrdinal) ? null : reader.GetString(oldOrdinal);
            var newStatus = reader.IsDBNull(newOrdinal) ? null : reader.GetString(newOrdinal);

            return new StatusTransition(ParseStatus(oldStatus), ParseStatus(newStatus), WasStaleBatch: false);
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static string BuildAtomicUpdateSql(string jsonCol, string tsCol, string extraSets, bool isSuccess)
    {
        var jsonSet = isSuccess ? $"[{jsonCol}] = @json," : "";

        return $@"
UPDATE [BoatListings]
SET {jsonSet}
    [{tsCol}] = @now
    {extraSets},
    [AnalysisStatus] = {TerminalStatusCaseExpression(tsCol)}
OUTPUT deleted.[AnalysisStatus] AS [OldStatus], inserted.[AnalysisStatus] AS [NewStatus]
WHERE [Id] = @id AND [AnalysisBatchId] = @batchId";
    }

    private static string TerminalStatusCaseExpression(string currentTsCol)
    {
        var cols = new[] { "ConditionAnalyzedAt", "MarketAnalyzedAt", "NegotiationAnalyzedAt", "AuthenticityAnalyzedAt" };
        var jsonCols = new[] { "ConditionAnalysisJson", "MarketAnalysisJson", "NegotiationAnalysisJson", "AuthenticityAnalysisJson" };

        var allTimestampsPresent = string.Join("\n         AND ",
            cols.Select(c => c == currentTsCol
                ? "@now IS NOT NULL"
                : $"[{c}] IS NOT NULL"));

        var allJsonPresent = string.Join("\n             AND ",
            jsonCols.Select((c, i) => cols[i] == currentTsCol
                ? "CASE WHEN @json IS NOT NULL THEN 1 ELSE 0 END = 1"
                : $"[{c}] IS NOT NULL"));

        var allJsonNull = string.Join("\n             AND ",
            jsonCols.Select((c, i) => cols[i] == currentTsCol
                ? "CASE WHEN @json IS NOT NULL THEN 0 ELSE 1 END = 1"
                : $"[{c}] IS NULL"));

        return $@"CASE
        WHEN {allTimestampsPresent}
        THEN (
            CASE
                WHEN {allJsonPresent}
                THEN '{nameof(AnalysisStatus.Completed)}'
                WHEN {allJsonNull}
                THEN '{nameof(AnalysisStatus.Failed)}'
                ELSE '{nameof(AnalysisStatus.PartiallyCompleted)}'
            END
        )
        ELSE [AnalysisStatus]
    END";
    }

    private async Task HandleDealScoreChange(int listingId, decimal newScore, CancellationToken ct)
    {
        var listing = await _context.BoatListings
            .Where(b => b.Id == listingId)
            .Select(b => new { b.Id, b.DealScore, b.MarketPosition })
            .FirstOrDefaultAsync(ct);

        if (listing == null) return;

        var oldScore = listing.DealScore;
        if (oldScore == newScore) return;

        var crossedUp = !oldScore.HasValue || newScore > oldScore.Value;

        _domainEvents.Stage(
            CatalogEventType.DealScoreChanged,
            boatListingId: listingId,
            payloadJson: JsonSerializer.Serialize(new
            {
                from = oldScore,
                to = (decimal?)newScore,
                crossedUp,
                marketPosition = DeriveMarketPosition(newScore).ToString(),
                source = "SaveComponentResultAsync"
            }));
        _outboxNotifier.KickDrain();
    }

    private static (string jsonCol, string tsCol) ColumnNames(AnalysisComponent component) => component switch
    {
        AnalysisComponent.Condition => ("ConditionAnalysisJson", "ConditionAnalyzedAt"),
        AnalysisComponent.Market => ("MarketAnalysisJson", "MarketAnalyzedAt"),
        AnalysisComponent.Negotiation => ("NegotiationAnalysisJson", "NegotiationAnalyzedAt"),
        AnalysisComponent.Authenticity => ("AuthenticityAnalysisJson", "AuthenticityAnalyzedAt"),
        _ => throw new ArgumentOutOfRangeException(nameof(component))
    };

    private static MarketPosition DeriveMarketPosition(decimal dealScore)
    {
        if (dealScore >= 80) return MarketPosition.Undervalued;
        if (dealScore >= 60) return MarketPosition.Fair;
        if (dealScore >= 40) return MarketPosition.SlightlyOverpriced;
        return MarketPosition.Overpriced;
    }

    private static AnalysisStatus ParseStatus(string? raw)
        => Enum.TryParse<AnalysisStatus>(raw, out var s) ? s : AnalysisStatus.NeverAnalyzed;

    private static string Truncate(string s, int max)
        => string.IsNullOrEmpty(s) ? s : (s.Length <= max ? s : s[..max]);
}

