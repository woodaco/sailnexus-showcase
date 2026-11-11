using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models.Subscription;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Admin-only views into subscription state. The three frontend pages
/// under <c>/admin/subscriptions/</c> (overview, plans, users) call this
/// surface; before this controller existed, those pages 200'd on the
/// SvelteKit SPA-fallback HTML and silently rendered zeros.
///
/// READ endpoints are fully implemented. <c>PUT plans/{id}</c> is
/// intentionally NotImplemented — plan definitions live in code
/// (<see cref="SubscriptionPlanCatalog.PredefinedPlans"/>), so editing
/// a plan requires a code change + redeploy. The admin UI surfaces
/// that explicitly rather than silently dropping the write.
/// </summary>
[ApiController]
[Route("api/admin/subscriptions")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[Produces("application/json")]
public class AdminSubscriptionsController : ControllerBase
{
    private readonly SailboatNexusContext _context;
    private readonly ISubscriptionPlanService _planService;
    private readonly IAdminAuditWriter _auditWriter;
    private readonly ILogger<AdminSubscriptionsController> _logger;

    public AdminSubscriptionsController(
        SailboatNexusContext context,
        ISubscriptionPlanService planService,
        IAdminAuditWriter auditWriter,
        ILogger<AdminSubscriptionsController> logger)
    {
        _context = context;
        _planService = planService;
        _auditWriter = auditWriter;
        _logger = logger;
    }

    public class AdminSubscriptionStatsDto
    {
        public int Total { get; set; }
        public int Free { get; set; }
        public int Basic { get; set; }
        public int Pro { get; set; }
        public int Enterprise { get; set; }
        public decimal MonthlyRevenue { get; set; }
        public int ActiveTrials { get; set; }
        public decimal ChurnRate { get; set; }
    }

    public class AdminUserSubscriptionDto
    {
        public string UserId { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string PlanId { get; set; } = "free";
        public string Status { get; set; } = "active";
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        /// <summary>S12: <c>stripe</c> (paid), <c>admin_grant</c> (complimentary), or null (no row: Free).</summary>
        public string? Source { get; set; }
        public int FavoritesUsed { get; set; }
        public int AlertsUsed { get; set; }
        public int SavedSearchesUsed { get; set; }
    }

    public class UpdateUserPlanRequest
    {
        public string PlanId { get; set; } = string.Empty;
    }

    /// <summary>S12: the outcome of a plan grant — <see cref="Changed"/> is false when
    /// nothing needed to change (Free for a user with no complimentary plan).</summary>
    public sealed record AdminPlanGrantResultDto(string AspNetUserId, string PlanId, bool Changed);

    [HttpGet("stats")]
    public async Task<ActionResult<ApiResponse<AdminSubscriptionStatsDto>>> GetStats(CancellationToken ct = default)
    {
        try
        {
            var totalUsers = await _context.Users.CountAsync(ct);

            // Active subscriptions grouped by plan. Users without a row =
            // free tier — frontend overview banner shows that distinction.
            var activeSubs = await _context.UserSubscriptions
                .ActiveSubscriptions()
                .Select(s => new { s.PlanId, s.Status, s.AmountCents })
                .ToListAsync(ct);

            var byPlan = activeSubs
                .GroupBy(s => (s.PlanId ?? "free").ToLowerInvariant())
                .ToDictionary(g => g.Key, g => g.Count());

            var basic = byPlan.GetValueOrDefault("basic");
            var pro = byPlan.GetValueOrDefault("pro");
            var enterprise = byPlan.GetValueOrDefault("enterprise");
            var paidTotal = basic + pro + enterprise;
            var free = Math.Max(0, totalUsers - paidTotal);

            var monthlyRevenue = activeSubs
                .Where(s => s.Status == SubscriptionStatus.Active)
                .Sum(s => s.AmountCents) / 100m;

            var activeTrials = activeSubs.Count(s => s.Status == SubscriptionStatus.Trialing);

            // Churn = canceled in last 30 days / active 30 days ago. With no
            // historical snapshot we approximate from CanceledAt timestamps
            // on UserSubscriptions where the column exists, otherwise 0.
            var cutoff = DateTime.UtcNow.AddDays(-30);
            var canceledRecent = await _context.UserSubscriptions
                .CountAsync(s => s.Status == SubscriptionStatus.Canceled
                    && s.UpdatedAt >= cutoff, ct);
            var activeAtStart = paidTotal + canceledRecent;
            var churn = activeAtStart > 0 ? (decimal)canceledRecent / activeAtStart * 100m : 0m;

            return Ok(ApiResponse<AdminSubscriptionStatsDto>.Ok(new AdminSubscriptionStatsDto
            {
                Total = totalUsers,
                Free = free,
                Basic = basic,
                Pro = pro,
                Enterprise = enterprise,
                MonthlyRevenue = monthlyRevenue,
                ActiveTrials = activeTrials,
                ChurnRate = Math.Round(churn, 2),
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to compute admin subscription stats");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to load subscription statistics.", "STATS_FAILED"));
        }
    }

    [HttpGet("plans")]
    public async Task<ActionResult<ApiResponse<List<SubscriptionPlanDto>>>> GetPlans()
    {
        try
        {
            var plans = await _planService.GetAvailablePlansAsync();
            return Ok(ApiResponse<List<SubscriptionPlanDto>>.Ok(plans));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list subscription plans for admin view");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to load plans.", "PLANS_FAILED"));
        }
    }

    [HttpPut("plans/{id}")]
    public IActionResult UpdatePlan(string id, [FromBody] SubscriptionPlanDto _plan)
    {
        // Plan definitions live in SubscriptionPlanCatalog.PredefinedPlans
        // (a static dictionary). They are deliberately code-managed so the
        // pricing/feature matrix is reviewable in source control and survives
        // restarts. Surface a clear NotImplemented response so the admin UI
        // can tell its operator instead of silently appearing to succeed.
        _logger.LogInformation("Admin plan-edit attempt rejected (plans are code-managed): {PlanId}", id);
        return StatusCode(StatusCodes.Status501NotImplemented, ApiResponse<object>.Fail(
            "Subscription plan definitions are managed in source code, not via the admin UI. " +
            "Edit Services/Users/SubscriptionPlanCatalog.cs::PredefinedPlans and redeploy.",
            "PLANS_READ_ONLY"));
    }

    [HttpGet("users")]
    public async Task<ActionResult<ApiResponse<PagedResult<AdminUserSubscriptionDto>>>> GetUsers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        try
        {
            var users = await _context.Users
                .AsNoTracking()
                .Select(u => new
                {
                    u.Id,
                    u.AspNetUserId,
                    u.Email,
                    u.FirstName,
                    u.LastName,
                })
                .ToListAsync(ct);

            var subs = await _context.UserSubscriptions
                .AsNoTracking()
                .ToListAsync(ct);
            // S02 review: show the row that entitles the user (the shared
            // ActiveSubscriptions rule, newest first); only when none does,
            // fall back to the newest row so an ended/canceled plan is visible.
            var nowUtc = DateTime.UtcNow;
            var subByUserId = subs
                .GroupBy(s => s.UserId)
                .ToDictionary(g => g.Key,
                    g => g.AsQueryable().ActiveSubscriptions(nowUtc)
                             .OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id)
                             .FirstOrDefault()
                         ?? g.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id).First());

            // Pre-aggregate usage counts in three index-friendly grouped
            // queries instead of N+1 lookups per user.
            var favCounts = await _context.UserFavorites
                .GroupBy(f => f.UserId)
                .Select(g => new { UserId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);
            var alertCounts = await _context.AlertSubscriptions
                .GroupBy(a => a.UserId)
                .Select(g => new { UserId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);
            var savedSearchCounts = await _context.SavedSearches
                .GroupBy(s => s.UserId)
                .Select(g => new { UserId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);

            var result = users.Select(u =>
            {
                subByUserId.TryGetValue(u.Id, out var sub);
                return new AdminUserSubscriptionDto
                {
                    UserId = u.AspNetUserId,
                    Email = u.Email ?? string.Empty,
                    DisplayName = string.Join(" ",
                        new[] { u.FirstName, u.LastName }.Where(s => !string.IsNullOrWhiteSpace(s)))
                        .Trim(),
                    PlanId = sub?.PlanId ?? "free",
                    Status = sub?.Status ?? "active",
                    StartDate = sub?.CurrentPeriodStart,
                    EndDate = sub?.CurrentPeriodEnd,
                    Source = sub?.Source,
                    FavoritesUsed = favCounts.GetValueOrDefault(u.Id),
                    AlertsUsed = alertCounts.GetValueOrDefault(u.Id),
                    SavedSearchesUsed = savedSearchCounts.GetValueOrDefault(u.Id),
                };
            }).ToList();

            return Ok(ApiResponse<PagedResult<AdminUserSubscriptionDto>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list user subscriptions for admin view");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to load user subscriptions.", "USERS_FAILED"));
        }
    }

    /// <summary>S12: 409 code — the user pays through Stripe; a grant would not change what Stripe bills.</summary>
    public const string StripeSubscriptionActiveCode = "STRIPE_SUBSCRIPTION_ACTIVE";

    /// <summary>S12: audit actions for complimentary plans.</summary>
    public static class GrantAuditActions
    {
        public const string Granted = "AdminSubscriptionGrant";
        public const string Changed = "AdminSubscriptionGrantChange";
        public const string Revoked = "AdminSubscriptionGrantRevoke";
        public const string Refused = "AdminSubscriptionGrantRefused";
        public const string EntityType = "UserSubscription";
    }

    /// <summary>
    /// S12 (FIND-105): grant, change or end a user's complimentary plan.
    /// <list type="bullet">
    /// <item>A paid plan (<c>basic</c>/<c>pro</c>/<c>enterprise</c>) creates a complimentary
    /// <c>Source = admin_grant</c> row with no Stripe ids, or changes (and, if its month ran
    /// out, renews) the user's live grant.</item>
    /// <item><c>free</c> ends every live grant (<c>EndedAt</c>) — also beside a live Stripe row, which
/// it leaves untouched; with no grant it changes nothing (or, beside a Stripe row, is refused as below).</item>
    /// <item>A user with a live <c>Source = stripe</c> row (active, trialing, past_due or unpaid,
    /// not ended — even one whose period ran out locally because a renewal webhook is late) is
    /// refused with 409 <c>STRIPE_SUBSCRIPTION_ACTIVE</c> for anything but ending a grant: no field of the Stripe row is ever
    /// rewritten here, and no grant is created beside it, since Stripe would keep billing and the
    /// next webhook would undo the change. Change or cancel it at Stripe first (owner decision Q2).</item>
    /// </list>
    /// Every outcome that changes a row, and every refusal, is written to the admin audit log.
    /// </summary>
    [HttpPut("users/{aspNetUserId}/plan")]
    public async Task<IActionResult> UpdateUserPlan(
        string aspNetUserId,
        [FromBody] UpdateUserPlanRequest request,
        CancellationToken ct = default)
    {
        var planId = request.PlanId?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrEmpty(planId))
        {
            return BadRequest(ApiResponse<object>.Fail("planId is required.", "VALIDATION_ERROR"));
        }

        // Only public catalog plans: a purchasable plan, or Free (which ends a grant). Internal
        // fixture plans and unknown ids are not grantable.
        if (!SubscriptionPlanCatalog.PredefinedPlans.TryGetValue(planId, out var plan)
            || !(plan.Purchasable || planId == SubscriptionPlanCatalog.FreePlanId))
        {
            return BadRequest(ApiResponse<object>.Fail($"Unknown plan '{request.PlanId}'.", "INVALID_PLAN"));
        }

        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.AspNetUserId == aspNetUserId, ct);
        if (user == null)
        {
            return NotFound(ApiResponse<object>.NotFound($"User {aspNetUserId} not found."));
        }

        var now = DateTime.UtcNow;

        // Only LIVE rows are candidates (S02 review): an ended row (a superseded grant, a
        // canceled Stripe subscription) is history and is never resurrected.
        var liveRows = await _context.UserSubscriptions
            .Where(s => s.UserId == user.Id)
            .LiveSubscriptions()
            .NewestFirst()
            .ToListAsync(ct);

        var paid = liveRows.FirstOrDefault(s => s.Source == SubscriptionSource.Stripe);
        var liveGrants = liveRows.Where(s => s.Source == SubscriptionSource.AdminGrant).ToList();
        var grant = liveGrants.FirstOrDefault();

        // Free ends every live grant, whatever else the user has (S02 follow-up 2). Ending a grant
        // never touches a Stripe row, so it is allowed beside a live one: that is how an admin
        // clears a grant left next to a Stripe subscription that no renewal webhook will end
        // (the Stripe row stays unpaid, or past_due beyond its grace period).
        if (planId == SubscriptionPlanCatalog.FreePlanId && liveGrants.Count > 0)
        {
            foreach (var live in liveGrants)
            {
                var before = Snapshot(live);
                live.ApplyStatus(SubscriptionStatus.Canceled, now, TimeSpan.Zero);
                live.CanceledAt = now;
                live.EndedAt = now;
                live.CancelAtPeriodEnd = false;
                live.UpdatedAt = now;
                await _context.SaveChangesAsync(ct);

                await AuditAsync(GrantAuditActions.Revoked, live.Id,
                    $"Ended complimentary '{live.PlanId}' for {user.Email} ({aspNetUserId})",
                    before, Snapshot(live));
                _logger.LogInformation("Admin ended complimentary plan: user={UserId} row={RowId}", aspNetUserId, live.Id);
            }

            return Ok(ApiResponse<AdminPlanGrantResultDto>.Ok(new AdminPlanGrantResultDto(aspNetUserId, planId, Changed: true),
                paid == null
                    ? "Complimentary plan ended; the user is on Free."
                    : "Complimentary plan ended; the user's Stripe subscription is unchanged."));
        }

        // Any other change for a user with a live Stripe row is Stripe's: refuse. That includes a
        // row whose period has run out locally (S02 follow-up): active, past_due or unpaid with no
        // EndedAt means Stripe still bills or recovers it — typically its renewal webhook is simply
        // late. A grant beside it would leave the user with two entitled rows once the webhook moves
        // the period, and every reader (status, plan change, cancel, upcoming billing) would pick the
        // grant. This endpoint never edits a Stripe row either: plan, status and period are all
        // Stripe-owned, and the next webhook would overwrite any of them.
        if (paid != null)
        {
            const string message =
                "This user pays for their plan through Stripe, so a complimentary plan cannot replace it here. " +
                "Cancel or change the subscription in the Stripe dashboard first; when it has ended, grant the plan again.";
            await AuditAsync(GrantAuditActions.Refused, paid.Id,
                $"Refused complimentary '{planId}' for {user.Email} ({aspNetUserId}): live Stripe subscription on '{paid.PlanId}'",
                oldValues: Snapshot(paid), newValues: null, isSuccessful: false, errorMessage: StripeSubscriptionActiveCode);
            return Conflict(ApiResponse<object>.Fail(message, StripeSubscriptionActiveCode,
                new { planId = paid.PlanId, status = paid.Status, currentPeriodEnd = paid.CurrentPeriodEnd }));
        }

        if (planId == SubscriptionPlanCatalog.FreePlanId)
        {
            return Ok(ApiResponse<AdminPlanGrantResultDto>.Ok(new AdminPlanGrantResultDto(aspNetUserId, planId, Changed: false),
                "The user has no complimentary plan; nothing changed."));
        }

        if (grant != null)
        {
            var before = Snapshot(grant);
            grant.PlanId = planId;
            grant.ApplyStatus(SubscriptionStatus.Active, now, TimeSpan.Zero);
            grant.UpdatedAt = now;
            // S02 review 2: a grant whose month ran out is live but not entitled; renew it so
            // the answer (200) matches what the user gets.
            if (grant.CurrentPeriodEnd <= now)
            {
                grant.CurrentPeriodStart = now;
                grant.CurrentPeriodEnd = now.AddMonths(1);
            }
            await _context.SaveChangesAsync(ct);

            await AuditAsync(GrantAuditActions.Changed, grant.Id,
                $"Changed complimentary plan for {user.Email} ({aspNetUserId}) from '{before.PlanId}' to '{planId}'",
                before, Snapshot(grant));
            _logger.LogInformation("Admin changed complimentary plan: user={UserId} row={RowId} plan={PlanId}",
                aspNetUserId, grant.Id, planId);
            return Ok(ApiResponse<AdminPlanGrantResultDto>.Ok(new AdminPlanGrantResultDto(aspNetUserId, planId, Changed: true),
                "Complimentary plan updated."));
        }

        // A complimentary row carries no Stripe ids (S12): nothing about it exists at Stripe.
        // Source = admin_grant keeps every webhook handler and the lapse job off it (W1-6).
        grant = new UserSubscription
        {
            AspNetUserId = aspNetUserId,
            UserId = user.Id,
            PlanId = planId,
            Status = SubscriptionStatus.Active,
            CurrentPeriodStart = now,
            CurrentPeriodEnd = now.AddMonths(1),
            CancelAtPeriodEnd = false,
            AmountCents = 0,
            Amount = 0m,
            CreatedAt = now,
            UpdatedAt = now,
            StripeSubscriptionId = null,
            StripeCustomerId = null,
            StripePriceId = null,
            Source = SubscriptionSource.AdminGrant,
        };
        _context.UserSubscriptions.Add(grant);
        await _context.SaveChangesAsync(ct);

        await AuditAsync(GrantAuditActions.Granted, grant.Id,
            $"Granted complimentary '{planId}' to {user.Email} ({aspNetUserId})",
            oldValues: null, Snapshot(grant));
        _logger.LogInformation("Admin granted complimentary plan: user={UserId} row={RowId} plan={PlanId}",
            aspNetUserId, grant.Id, planId);

        return Ok(ApiResponse<AdminPlanGrantResultDto>.Ok(new AdminPlanGrantResultDto(aspNetUserId, planId, Changed: true),
            "Complimentary plan granted."));
    }

    private sealed record GrantSnapshot(
        int RowId, string PlanId, string Status, string Source,
        DateTime CurrentPeriodStart, DateTime CurrentPeriodEnd, DateTime? EndedAt);

    private static GrantSnapshot Snapshot(UserSubscription s) =>
        new(s.Id, s.PlanId, s.Status, s.Source, s.CurrentPeriodStart, s.CurrentPeriodEnd, s.EndedAt);

    private Task AuditAsync(
        string action, int entityId, string details,
        GrantSnapshot? oldValues, GrantSnapshot? newValues,
        bool isSuccessful = true, string? errorMessage = null)
    {
        var principal = HttpContext?.User;
        return _auditWriter.LogAdminActionAsync(
            principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown",
            principal?.FindFirstValue(ClaimTypes.Email) ?? "unknown",
            action,
            GrantAuditActions.EntityType,
            entityId,
            details,
            oldValues is null ? null : JsonSerializer.Serialize(oldValues),
            newValues is null ? null : JsonSerializer.Serialize(newValues),
            HttpContext?.Connection.RemoteIpAddress?.ToString(),
            HttpContext?.Request.Headers.UserAgent.ToString(),
            isSuccessful,
            errorMessage);
    }
}
