using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Alerts;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Services.Alerts;
using SailNexus.Services.Users;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Implementation of <see cref="IAlertSubscriptionManager"/>. Validates
/// per-Kind criteria JSON at write time, enforces Pro-tier gating, writes
/// audit rows, and handles the unique-index collision path for duplicate
/// subscriptions.
/// </summary>
public sealed class AlertSubscriptionManager : IAlertSubscriptionManager
{
    private readonly SailboatNexusContext _context;
    private readonly ISubscriptionEnforcementService _subscriptionEnforcement;
    private readonly ILogger<AlertSubscriptionManager> _logger;
    private readonly IHubContext<NotificationHub> _hubContext;

    // Reuse the canonical CriteriaSerializer options so JSON written by this
    // manager is byte-identical to JSON written by any other write path
    // (SavedSearchController, DashboardRepository, BoatListingsManager). This
    // keeps the filtered-unique CriteriaHash dedup index working across all
    // entry points. The audit serialization below uses these same options for
    // consistency — audits are cosmetic, but cheaper to keep uniform.
    private static JsonSerializerOptions JsonOptions => CriteriaSerializer.Options;

    // SQL Server error numbers for unique-constraint violations:
    //   2601 — duplicate key row in object with unique index
    //   2627 — violation of UNIQUE KEY / PRIMARY KEY constraint
    private const int SqlErrorDuplicateKeyRow = 2601;
    private const int SqlErrorUniqueConstraint = 2627;

    // Default pause window when caller does not supply an explicit "until" date.
    private static readonly TimeSpan DefaultPauseDuration = TimeSpan.FromDays(7);

    public AlertSubscriptionManager(
        SailboatNexusContext context,
        ISubscriptionEnforcementService subscriptionEnforcement,
        ILogger<AlertSubscriptionManager> logger,
        IHubContext<NotificationHub> hubContext)
    {
        _context = context;
        _subscriptionEnforcement = subscriptionEnforcement;
        _logger = logger;
        _hubContext = hubContext;
    }

    public async Task<List<AlertSubscriptionDto>> ListAsync(
        int userId,
        AlertSubscriptionKind? kindFilter,
        CancellationToken cancellationToken)
    {
        var query = _context.AlertSubscriptions
            .AsNoTracking()
            .Where(s => s.UserId == userId);
        if (kindFilter.HasValue)
            query = query.Where(s => s.Kind == kindFilter.Value);

        var rows = await query
            .OrderByDescending(s => s.LastMatchedAt ?? s.CreatedAt)
            .ToListAsync(cancellationToken);

        return rows.Select(Project).ToList();
    }

    public async Task<AlertSubscriptionDto?> GetAsync(
        int userId,
        int subscriptionId,
        CancellationToken cancellationToken)
    {
        var row = await _context.AlertSubscriptions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == subscriptionId && s.UserId == userId, cancellationToken);
        return row is null ? null : Project(row);
    }

    public async Task<AlertSubscriptionDto> CreateAsync(
        int userId,
        CreateAlertSubscriptionRequest request,
        string? aspNetUserId,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(typeof(AlertSubscriptionKind), request.Kind) || request.Kind == AlertSubscriptionKind.System)
            throw new InvalidOperationException($"invalid_kind:{request.Kind}");

        // Pro gate — DealWatch, SimilarBoatWatch, MarketWatch are Pro-only.
        if (RequiresPro(request.Kind))
        {
            var allowed = await _subscriptionEnforcement.CanUseAIFeaturesAsync(userId);
            if (!allowed) throw new InvalidOperationException("pro_gate");
        }

        var criteriaJson = SerializeAndValidateCriteria(request.Kind, request.Criteria);
        var preferencesJson = request.PreferencesOverride is not null
            ? JsonSerializer.Serialize(request.PreferencesOverride, JsonOptions)
            : null;

        var sub = new AlertSubscription
        {
            UserId = userId,
            Kind = request.Kind,
            Name = request.Name,
            Description = request.Description,
            IsActive = true,
            RequiresProTier = RequiresPro(request.Kind),
            CriteriaJson = criteriaJson,
            PreferencesOverrideJson = preferencesJson,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _context.AlertSubscriptions.Add(sub);

        // Save the subscription first so it gets a real DB-generated Id.
        // AlertSubscriptionAudit has no navigation property back to the
        // parent, so EF can't resolve the FK from the temporary Id=0.
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            _logger.LogInformation(
                "AlertSubscription create collision for user {UserId}, kind {Kind} — duplicate criteria",
                userId, request.Kind);
            throw new InvalidOperationException("duplicate");
        }

        _context.AlertSubscriptionAudits.Add(new AlertSubscriptionAudit
        {
            AlertSubscriptionId = sub.Id,
            ChangedAt = DateTime.UtcNow,
            ChangedBy = userId,
            ChangeType = "created",
            AfterJson = JsonSerializer.Serialize(new { sub.Kind, sub.Name, sub.CriteriaJson }, JsonOptions)
        });
        await _context.SaveChangesAsync(cancellationToken);

        await BroadcastSubscriptionEventAsync(
            SignalRMethods.Notification.AlertCreated, sub.Id, sub.Kind, aspNetUserId, cancellationToken);

        return Project(sub);
    }

    public async Task<AlertSubscriptionDto?> UpdateAsync(
        int userId,
        int subscriptionId,
        UpdateAlertSubscriptionRequest request,
        string? aspNetUserId,
        CancellationToken cancellationToken)
    {
        var sub = await _context.AlertSubscriptions
            .FirstOrDefaultAsync(s => s.Id == subscriptionId && s.UserId == userId, cancellationToken);
        if (sub is null) return null;

        var beforeSnapshot = JsonSerializer.Serialize(new { sub.Name, sub.Description, sub.CriteriaJson }, JsonOptions);

        if (request.Name is not null) sub.Name = request.Name;
        if (request.Description is not null) sub.Description = request.Description;
        if (request.Criteria is not null)
        {
            sub.CriteriaJson = SerializeAndValidateCriteria(sub.Kind, request.Criteria);
        }
        if (request.PreferencesOverride is not null)
        {
            sub.PreferencesOverrideJson = JsonSerializer.Serialize(request.PreferencesOverride, JsonOptions);
        }
        sub.UpdatedAt = DateTime.UtcNow;

        _context.AlertSubscriptionAudits.Add(new AlertSubscriptionAudit
        {
            AlertSubscriptionId = sub.Id,
            ChangedAt = DateTime.UtcNow,
            ChangedBy = userId,
            ChangeType = "edited",
            BeforeJson = beforeSnapshot,
            AfterJson = JsonSerializer.Serialize(new { sub.Name, sub.Description, sub.CriteriaJson }, JsonOptions)
        });

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            throw new InvalidOperationException("duplicate");
        }

        await BroadcastSubscriptionEventAsync(
            SignalRMethods.Notification.AlertUpdated, sub.Id, sub.Kind, aspNetUserId, cancellationToken);

        return Project(sub);
    }

    public async Task<bool> DeleteAsync(int userId, int subscriptionId, string? aspNetUserId, CancellationToken cancellationToken)
    {
        var sub = await _context.AlertSubscriptions
            .FirstOrDefaultAsync(s => s.Id == subscriptionId && s.UserId == userId, cancellationToken);
        if (sub is null) return false;

        sub.IsActive = false;
        sub.DeletedAt = DateTime.UtcNow;
        sub.UpdatedAt = DateTime.UtcNow;

        _context.AlertSubscriptionAudits.Add(new AlertSubscriptionAudit
        {
            AlertSubscriptionId = sub.Id,
            ChangedAt = DateTime.UtcNow,
            ChangedBy = userId,
            ChangeType = "deleted"
        });

        await _context.SaveChangesAsync(cancellationToken);

        await BroadcastSubscriptionEventAsync(
            SignalRMethods.Notification.AlertDeleted, sub.Id, sub.Kind, aspNetUserId, cancellationToken);

        return true;
    }

    public async Task<AlertSubscriptionDto?> PauseAsync(
        int userId,
        int subscriptionId,
        DateTime? until,
        CancellationToken cancellationToken)
    {
        var sub = await _context.AlertSubscriptions
            .FirstOrDefaultAsync(s => s.Id == subscriptionId && s.UserId == userId, cancellationToken);
        if (sub is null) return null;

        sub.PausedUntil = until ?? DateTime.UtcNow.Add(DefaultPauseDuration);
        sub.UpdatedAt = DateTime.UtcNow;

        _context.AlertSubscriptionAudits.Add(new AlertSubscriptionAudit
        {
            AlertSubscriptionId = sub.Id,
            ChangedAt = DateTime.UtcNow,
            ChangedBy = userId,
            ChangeType = "paused",
            Reason = $"until:{sub.PausedUntil:O}"
        });

        await _context.SaveChangesAsync(cancellationToken);
        return Project(sub);
    }

    public async Task<AlertSubscriptionDto?> ResumeAsync(
        int userId,
        int subscriptionId,
        CancellationToken cancellationToken)
    {
        var sub = await _context.AlertSubscriptions
            .FirstOrDefaultAsync(s => s.Id == subscriptionId && s.UserId == userId, cancellationToken);
        if (sub is null) return null;

        sub.PausedUntil = null;
        sub.IsActive = true;
        sub.UpdatedAt = DateTime.UtcNow;

        _context.AlertSubscriptionAudits.Add(new AlertSubscriptionAudit
        {
            AlertSubscriptionId = sub.Id,
            ChangedAt = DateTime.UtcNow,
            ChangedBy = userId,
            ChangeType = "resumed"
        });

        await _context.SaveChangesAsync(cancellationToken);
        return Project(sub);
    }

    // ===== helpers =====

    /// <summary>
    /// Pushes an alert-subscription CRUD event to the mutating user's
    /// <c>User_{aspNetUserId}</c> SignalR group so the alerts page reconciles
    /// its list live, mirroring the rest of the product's push-over-SignalR
    /// behavior. This is the ONE sanctioned "broadcast from a write path"
    /// exception to the "broadcasts originate inside the stream consumer"
    /// rule — alert-subscription CRUD is a direct user action, not an inbound
    /// scraper stream.
    ///
    /// Broadcasts are best-effort: a transient SignalR failure (e.g. the
    /// connection pool is mid-recycle) logs a warning but does not fail the
    /// already-persisted mutation. A null/empty <paramref name="aspNetUserId"/>
    /// (no Identity linkage) skips the send entirely.
    /// </summary>
    private async Task BroadcastSubscriptionEventAsync(
        string signalRMethod,
        int subscriptionId,
        AlertSubscriptionKind kind,
        string? aspNetUserId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            _logger.LogWarning(
                "AlertSubscription {SignalRMethod} skipping broadcast for sub {SubscriptionId} — no aspNetUserId linkage",
                signalRMethod, subscriptionId);
            return;
        }

        var payload = new { id = subscriptionId, kind = (byte)kind };

        try
        {
            await _hubContext.Clients
                .Group($"User_{aspNetUserId}")
                .SendAsync(signalRMethod, payload, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex,
                "AlertSubscription {SignalRMethod} SignalR invalid state for user {UserId}",
                signalRMethod, aspNetUserId);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
    }

    private static bool RequiresPro(AlertSubscriptionKind kind) => kind switch
    {
        AlertSubscriptionKind.DealWatch => true,
        AlertSubscriptionKind.SimilarBoatWatch => true,
        AlertSubscriptionKind.MarketWatch => true,
        _ => false
    };

    /// <summary>
    /// Deserialize the incoming criteria payload into the typed record for
    /// the given <see cref="AlertSubscriptionKind"/>, then re-serialize for
    /// storage. This round-trip is the validation step — invalid shapes throw
    /// <see cref="JsonException"/> which we surface as HTTP 400 at the
    /// controller.
    /// </summary>
    private static string SerializeAndValidateCriteria(AlertSubscriptionKind kind, object criteria)
    {
        // Normalize the incoming object (which may be a JsonElement or a
        // controller-bound anonymous type) into JSON text so we can redeserialize
        // into the typed record.
        var raw = criteria is JsonElement el
            ? el.GetRawText()
            : JsonSerializer.Serialize(criteria, JsonOptions);

        object typed = kind switch
        {
            AlertSubscriptionKind.BoatWatch =>
                JsonSerializer.Deserialize<BoatWatchCriteria>(raw, JsonOptions)
                    ?? throw new JsonException("boat_watch_criteria_null"),
            AlertSubscriptionKind.SavedSearchWatch =>
                JsonSerializer.Deserialize<SavedSearchWatchCriteria>(raw, JsonOptions)
                    ?? throw new JsonException("saved_search_watch_criteria_null"),
            AlertSubscriptionKind.SimilarBoatWatch =>
                JsonSerializer.Deserialize<SimilarBoatWatchCriteria>(raw, JsonOptions)
                    ?? throw new JsonException("similar_boat_watch_criteria_null"),
            AlertSubscriptionKind.DealWatch =>
                JsonSerializer.Deserialize<DealWatchCriteria>(raw, JsonOptions)
                    ?? throw new JsonException("deal_watch_criteria_null"),
            AlertSubscriptionKind.MarketWatch =>
                JsonSerializer.Deserialize<MarketWatchCriteria>(raw, JsonOptions)
                    ?? throw new JsonException("market_watch_criteria_null"),
            _ => throw new JsonException($"unsupported_kind:{kind}")
        };

        return JsonSerializer.Serialize(typed, typed.GetType(), JsonOptions);
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        var sqlEx = ex.InnerException as Microsoft.Data.SqlClient.SqlException;
        return sqlEx is not null && (sqlEx.Number == SqlErrorDuplicateKeyRow || sqlEx.Number == SqlErrorUniqueConstraint);
    }

    private static AlertSubscriptionDto Project(AlertSubscription s) => new()
    {
        Id = s.Id,
        Kind = s.Kind,
        KindLabel = s.Kind.ToString(),
        Name = s.Name,
        Description = s.Description,
        IsActive = s.IsActive,
        RequiresProTier = s.RequiresProTier,
        PausedUntil = s.PausedUntil,
        CriteriaJson = s.CriteriaJson,
        PreferencesOverrideJson = s.PreferencesOverrideJson,
        LastMatchedAt = s.LastMatchedAt,
        MatchCount = s.MatchCount,
        CreatedAt = s.CreatedAt,
        UpdatedAt = s.UpdatedAt
    };

    public async Task<AlertCountsByGroup> GetCountsByGroupAsync(
        int userId,
        CancellationToken cancellationToken)
    {
        // Soft-deleted rows are filtered by the global HasQueryFilter in
        // AlertSubscriptionMap — no manual DeletedAt predicate needed.
        var rows = await _context.AlertSubscriptions
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .GroupBy(s => s.Kind)
            .Select(g => new { Kind = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        int watched = 0, saved = 0, smart = 0;
        foreach (var row in rows)
        {
            switch (row.Kind)
            {
                case AlertSubscriptionKind.BoatWatch:
                case AlertSubscriptionKind.DreamBoatWatch:
                    watched += row.Count;
                    break;
                case AlertSubscriptionKind.SavedSearchWatch:
                    saved += row.Count;
                    break;
                case AlertSubscriptionKind.DealWatch:
                case AlertSubscriptionKind.SimilarBoatWatch:
                case AlertSubscriptionKind.MarketWatch:
                    smart += row.Count;
                    break;
            }
        }

        return new AlertCountsByGroup(watched, saved, smart);
    }
}
