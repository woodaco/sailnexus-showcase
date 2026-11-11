using System.Text;
using SailNexus.DTOs.Journey;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Concrete.Journey;
using SailNexus.Managers.Concrete.Journey.Collectors;
using SailNexus.Services;
using SailNexus.Services.Journey;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Aggregates voyage timeline events from every registered
/// <see cref="IJourneyEventCollector"/> and returns a sorted, paginated slice.
/// </summary>
public class JourneyManager : IJourneyManager
{
    private const int SummaryEventBudget = 5000;
    private static readonly TimeSpan SummaryLookback = TimeSpan.FromDays(365 * 3);

    private readonly IEnumerable<IJourneyEventCollector> _collectors;
    private readonly IUserService _userService;
    private readonly JourneyStageCalculator _stageCalculator;
    private readonly JourneyMilestoneCalculator _milestoneCalculator;
    private readonly JourneyInsightsCalculator _insightsCalculator;
    private readonly JourneyThreadBuilder _threadBuilder;
    private readonly JourneyEventCache? _cache;
    private readonly ILogger<JourneyManager> _logger;

    public JourneyManager(
        IEnumerable<IJourneyEventCollector> collectors,
        IUserService userService,
        JourneyStageCalculator stageCalculator,
        JourneyMilestoneCalculator milestoneCalculator,
        JourneyInsightsCalculator insightsCalculator,
        JourneyThreadBuilder threadBuilder,
        ILogger<JourneyManager> logger,
        JourneyEventCache? cache = null)
    {
        _collectors = collectors;
        _userService = userService;
        _stageCalculator = stageCalculator;
        _milestoneCalculator = milestoneCalculator;
        _insightsCalculator = insightsCalculator;
        _threadBuilder = threadBuilder;
        _logger = logger;
        _cache = cache;
    }

    public async Task<JourneyResponse> GetJourneyAsync(
        string aspNetUserId,
        JourneyQuery query,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(aspNetUserId))
        {
            throw new ArgumentException("aspNetUserId is required", nameof(aspNetUserId));
        }

        var limit = Math.Clamp(query.Limit <= 0 ? 50 : query.Limit, 1, 200);
        var userId = await _userService.GetUserIdAsync(aspNetUserId);

        // Over-fetch by 1 so we can tell if there's a next page without issuing
        // a separate count query.
        var perCollectorLimit = limit + 1;

        var active = _collectors
            .Where(c => query.Types is null || query.Types.Count == 0 || c.HandledTypes.Any(query.Types.Contains))
            .ToList();

        // W8-1: push the boat/thread filter into the collectors so each one
        // can constrain its SQL — no more round-trip-then-discard.
        var filter = new JourneyCollectorFilter(query.BoatListingId, query.ThreadKey);

        // Collectors run sequentially because they share a request-scoped DbContext,
        // which is not thread-safe. Sequential execution matches the pattern used in
        // DashboardManager and is fine for dashboard-scale workloads.
        var all = new List<JourneyEvent>(capacity: active.Count * perCollectorLimit);
        foreach (var collector in active)
        {
            try
            {
                var rows = await collector.CollectAsync(
                    userId,
                    aspNetUserId,
                    query.Since,
                    query.Until,
                    perCollectorLimit,
                    filter,
                    ct);
                all.AddRange(rows);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // One noisy source must not blow up the whole voyage. Log and continue
                // so the user still sees the rest of their timeline.
                _logger.LogError(ex,
                    "Journey collector {Collector} failed for user {UserId}",
                    collector.GetType().Name, userId);
            }
        }

        // Primary sort: timestamp descending. Break ties on event id for stable
        // cursor pagination.
        all.Sort((a, b) =>
        {
            var t = b.Timestamp.CompareTo(a.Timestamp);
            return t != 0 ? t : string.CompareOrdinal(b.Id, a.Id);
        });

        // Apply cursor.
        var startIndex = 0;
        if (TryDecodeCursor(query.Cursor, out var cursorTimestamp, out var cursorId))
        {
            for (var i = 0; i < all.Count; i++)
            {
                var e = all[i];
                if (e.Timestamp < cursorTimestamp ||
                    (e.Timestamp == cursorTimestamp && string.CompareOrdinal(e.Id, cursorId) < 0))
                {
                    startIndex = i;
                    break;
                }
                startIndex = i + 1;
            }
        }

        var page = all
            .Skip(startIndex)
            .Take(limit + 1)
            .ToList();

        string? nextCursor = null;
        if (page.Count > limit)
        {
            var last = page[limit - 1];
            nextCursor = EncodeCursor(last.Timestamp, last.Id);
            page = page.Take(limit).ToList();
        }

        return new JourneyResponse
        {
            Items = page,
            NextCursor = nextCursor,
            TotalCount = null,
        };
    }

    public async Task<JourneySummary> GetSummaryAsync(string aspNetUserId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(aspNetUserId))
        {
            throw new ArgumentException("aspNetUserId is required", nameof(aspNetUserId));
        }

        var events = await CollectAllAsync(aspNetUserId, ct);

        // Stages (ordered oldest→newest for monotonic rule evaluation).
        var chronological = events.OrderBy(e => e.Timestamp).ToList();
        var (stages, currentStage) = _stageCalculator.Calculate(chronological);

        // Annotate each event with the stage-at-event-time for the timeline display.
        AnnotateStages(chronological, stages);

        // Inject derived StageAdvanced events at each stage entry timestamp.
        foreach (var stage in stages.Where(s => s.IsReached && s.EnteredAt.HasValue))
        {
            var synthetic = new JourneyEvent
            {
                Id = $"stage:{stage.Code}",
                Type = JourneyEventType.StageAdvanced,
                Timestamp = stage.EnteredAt!.Value,
                Title = $"Course advanced — {stage.Name}",
                Subtitle = stage.Description,
                StageAtEvent = stage.Code,
            };
            JourneyEventMetadata.Apply(synthetic);
            events.Add(synthetic);
        }

        // Milestones computed from the original event set (without the synthetic stages).
        var milestones = _milestoneCalculator.Calculate(chronological);

        // Inject a MilestoneUnlocked derived event for each earned milestone.
        foreach (var milestone in milestones.Where(m => m.IsUnlocked && m.UnlockedAt.HasValue))
        {
            var synthetic = new JourneyEvent
            {
                Id = $"milestone:{milestone.Code}",
                Type = JourneyEventType.MilestoneUnlocked,
                Timestamp = milestone.UnlockedAt!.Value,
                Title = $"Commendation earned — {milestone.Name}",
                Subtitle = milestone.Description,
                IsMilestone = true,
                MilestoneCode = milestone.Code,
            };
            JourneyEventMetadata.Apply(synthetic);
            events.Add(synthetic);
        }

        // Insights computed from the original events (exclude synthetic markers
        // so counts reflect real activity). W8-3: anchor the story paragraph
        // on User.CreatedDate so it stays stable when the event budget truncates.
        var user = await _userService.GetUserAsync(aspNetUserId, ct);
        var voyageStartedAt = user?.CreatedDate is DateTime created
            ? DateTime.SpecifyKind(created, DateTimeKind.Utc)
            : (DateTime?)null;
        var insights = _insightsCalculator.Calculate(chronological, voyageStartedAt);

        // Threads computed from the original events (boat/search groupings).
        var threads = _threadBuilder.Build(chronological);

        // Stage gate — what do they need to do to reach the next stage?
        var stageGate = _stageCalculator.ComputeNextGate(currentStage, chronological);

        // Narrative callouts — turn a dry event list into a story.
        var callouts = _insightsCalculator.BuildCallouts(chronological, stages, milestones);

        // Final sort: newest first.
        events.Sort((a, b) =>
        {
            var t = b.Timestamp.CompareTo(a.Timestamp);
            return t != 0 ? t : string.CompareOrdinal(b.Id, a.Id);
        });

        return new JourneySummary
        {
            Events = events,
            Threads = threads,
            Milestones = milestones,
            Stages = stages,
            Insights = insights,
            CurrentStage = currentStage,
            StageGate = stageGate,
            Callouts = callouts,
        };
    }

    public async Task<List<JourneyMilestone>> GetMilestonesAsync(string aspNetUserId, CancellationToken ct = default)
    {
        var events = await CollectAllAsync(aspNetUserId, ct);
        var chronological = events.OrderBy(e => e.Timestamp).ToList();
        return _milestoneCalculator.Calculate(chronological);
    }

    public async Task<JourneyInsights> GetInsightsAsync(string aspNetUserId, CancellationToken ct = default)
    {
        var events = await CollectAllAsync(aspNetUserId, ct);
        var chronological = events.OrderBy(e => e.Timestamp).ToList();
        return _insightsCalculator.Calculate(chronological);
    }

    /// <summary>
    /// Runs every registered collector with a bounded lookback window and
    /// returns the de-duplicated, merged event list. Used by every summary-
    /// level operation. Individual collector failures are logged and skipped.
    /// </summary>
    private async Task<List<JourneyEvent>> CollectAllAsync(string aspNetUserId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(aspNetUserId))
        {
            throw new ArgumentException("aspNetUserId is required", nameof(aspNetUserId));
        }

        // W8-5: serve the deduped, budget-truncated event list out of the
        // in-memory cache when warm. The broadcaster invalidates the entry
        // every time a new live event is fanned out for the user, so the
        // 60s TTL only matters when no writes happen for a minute.
        if (_cache is not null)
        {
            var cached = await _cache.GetOrCreateAsync(
                aspNetUserId,
                boatListingId: null,
                threadKey: null,
                factory: ctk => CollectAllUncachedAsync(aspNetUserId, ctk),
                ct);
            // Cache stores IReadOnlyList; copy into a mutable List so
            // GetSummary's synthetic-event injection (StageAdvanced /
            // MilestoneUnlocked) doesn't mutate a shared instance.
            return cached.ToList();
        }

        var fresh = await CollectAllUncachedAsync(aspNetUserId, ct);
        return fresh.ToList();
    }

    /// <summary>
    /// Cache-miss path: actually run every collector and dedupe/truncate.
    /// Returns an <see cref="IReadOnlyList{T}"/> so callers must copy before
    /// mutating — preserves cache-shared-instance safety.
    /// </summary>
    private async Task<IReadOnlyList<JourneyEvent>> CollectAllUncachedAsync(
        string aspNetUserId, CancellationToken ct)
    {
        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        var since = DateTime.UtcNow - SummaryLookback;
        var perCollectorLimit = Math.Max(200, SummaryEventBudget / Math.Max(1, _collectors.Count()));

        var all = new List<JourneyEvent>(SummaryEventBudget);
        foreach (var collector in _collectors)
        {
            try
            {
                var rows = await collector.CollectAsync(
                    userId, aspNetUserId, since, null, perCollectorLimit,
                    JourneyCollectorFilter.None, ct);
                all.AddRange(rows);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Journey collector {Collector} failed for user {UserId}",
                    collector.GetType().Name, userId);
            }
        }

        // Dedupe by id (should be unique already, but defensive).
        var seen = new HashSet<string>(all.Count);
        var deduped = new List<JourneyEvent>(all.Count);
        foreach (var e in all)
        {
            if (seen.Add(e.Id))
            {
                deduped.Add(e);
            }
        }

        // Truncate to the overall budget by keeping the newest events.
        if (deduped.Count > SummaryEventBudget)
        {
            deduped.Sort((a, b) => b.Timestamp.CompareTo(a.Timestamp));
            deduped = deduped.Take(SummaryEventBudget).ToList();
        }

        return deduped;
    }

    private static void AnnotateStages(List<JourneyEvent> chronological, IReadOnlyList<JourneyStage> stages)
    {
        var reachedStages = stages
            .Where(s => s.IsReached && s.EnteredAt.HasValue)
            .OrderBy(s => s.EnteredAt)
            .ToList();

        foreach (var e in chronological)
        {
            // Find the highest stage whose EnteredAt is <= this event's timestamp.
            JourneyStageCode? stage = null;
            for (var i = 0; i < reachedStages.Count; i++)
            {
                if (reachedStages[i].EnteredAt!.Value <= e.Timestamp)
                {
                    stage = reachedStages[i].Code;
                }
                else
                {
                    break;
                }
            }
            e.StageAtEvent = stage;
        }
    }

    internal static string EncodeCursor(DateTime timestamp, string id)
    {
        var raw = $"{timestamp.Ticks}:{id}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
    }

    internal static bool TryDecodeCursor(string? cursor, out DateTime timestamp, out string id)
    {
        timestamp = default;
        id = string.Empty;
        if (string.IsNullOrEmpty(cursor))
        {
            return false;
        }
        try
        {
            var raw = Encoding.UTF8.GetString(Convert.FromBase64String(cursor));
            var idx = raw.IndexOf(':');
            if (idx < 0) return false;
            if (!long.TryParse(raw[..idx], out var ticks)) return false;
            timestamp = new DateTime(ticks, DateTimeKind.Utc);
            id = raw[(idx + 1)..];
            return true;
        }
        catch
        {
            return false;
        }
    }
}
