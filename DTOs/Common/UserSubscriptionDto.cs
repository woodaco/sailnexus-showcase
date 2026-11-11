namespace SailNexus.DTOs.Common;

/// <summary>
/// Subscription summary surfaced on auth/me + /api/subscription/status.
///
/// W13-2: extended with the real, persisted fields the SPA previously
/// synthesized to blank when projecting onto its Subscription interface
/// (id, currentPeriodStart, currentPeriodEnd, amount, isActive,
/// cancelAtPeriodEnd, trial dates). The SPA store now copies these
/// values straight through instead of stamping zeros / empty strings.
/// Free-tier users have no subscription row — those numeric fields
/// stay null and the SPA treats them as "n/a", not "zero".
/// </summary>
public class UserSubscriptionDto
{
    public string Plan { get; set; } = "free";
    public string Status { get; set; } = "active";
    public string? RenewsOn { get; set; }
    public List<string> Features { get; set; } = new();

    /// <summary>Stripe (or local) subscription id; null for free-tier users.</summary>
    public string? Id { get; set; }

    /// <summary>ISO-8601 start of the current billing period. Null for free.</summary>
    public string? CurrentPeriodStart { get; set; }

    /// <summary>ISO-8601 end of the current billing period. Mirrors <see cref="RenewsOn"/>
    /// but in a stable machine-readable shape; null for free.</summary>
    public string? CurrentPeriodEnd { get; set; }

    /// <summary>Amount billed per cycle. Null for free.</summary>
    public decimal? Amount { get; set; }

    /// <summary>Currency code (e.g. "USD"). Null for free.</summary>
    public string? Currency { get; set; }

    /// <summary>True iff the subscription currently entitles the user to its plan (active,
    /// trialing, or past_due inside its grace window — S08).</summary>
    public bool IsActive { get; set; }

    /// <summary>True iff a paid subscription is scheduled to end at the current period boundary.</summary>
    public bool CancelAtPeriodEnd { get; set; }

    /// <summary>ISO-8601 start of trial, if any.</summary>
    public string? TrialStart { get; set; }

    /// <summary>ISO-8601 end of trial, if any.</summary>
    public string? TrialEnd { get; set; }

    /// <summary>S08 (FIND-101): true when a renewal payment failed and is still owed
    /// (Stripe status past_due or unpaid) — inside or past the grace window.</summary>
    public bool PastDue { get; set; }

    /// <summary>S08: <c>past_due</c> or <c>unpaid</c> when <see cref="PastDue"/>; else null.</summary>
    public string? PastDueStatus { get; set; }

    /// <summary>S08: the paid plan at stake when <see cref="PastDue"/> (it may already read
    /// as <see cref="Plan"/> = free once the grace window has ended); else null.</summary>
    public string? PastDuePlan { get; set; }

    /// <summary>S08: ISO-8601 UTC instant the past-due grace window ends (or ended); the
    /// plan is kept until then. Null when not past due.</summary>
    public string? GraceEndsAt { get; set; }

    /// <summary>S10 (FIND-103): the plan a scheduled downgrade moves to at
    /// <see cref="PendingChangeAt"/>. <see cref="Plan"/> is kept until then. Null when no
    /// change is pending.</summary>
    public string? PendingPlan { get; set; }

    /// <summary>S10: the interval (<c>month</c>/<c>year</c>) the pending plan is billed on.</summary>
    public string? PendingInterval { get; set; }

    /// <summary>S10: ISO-8601 UTC instant the pending change takes effect (the current
    /// period's end). Null when no change is pending.</summary>
    public string? PendingChangeAt { get; set; }

    /// <summary>S12 (FIND-105): true when the plan is an admin grant — complimentary, with no
    /// Stripe subscription behind it. The SPA shows "Complimentary" and hides the Stripe
    /// actions (change plan, cancel, payment methods); the server refuses them with 409
    /// <c>COMPLIMENTARY_PLAN</c>.</summary>
    public bool Complimentary { get; set; }
}
