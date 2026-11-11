using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Subscription;

/// <summary>
/// Constants for Stripe subscription status values
/// </summary>
public static class SubscriptionStatus
{
    public const string Active = "active";
    public const string Trialing = "trialing";
    public const string PastDue = "past_due";
    public const string Canceled = "canceled";
    public const string Incomplete = "incomplete";
    public const string IncompleteExpired = "incomplete_expired";
    public const string Unpaid = "unpaid";
}

/// <summary>
/// W1-6: provenance for a <see cref="UserSubscription"/> row. Webhook handlers
/// must skip rows whose <see cref="UserSubscription.Source"/> is not
/// <see cref="Stripe"/>. An admin grant is complimentary: it has no Stripe ids (S12),
/// never lapses at Stripe, and only an admin (or a paid checkout, S02) ends it.
/// </summary>
public static class SubscriptionSource
{
    public const string Stripe = "stripe";
    public const string AdminGrant = "admin_grant";
}

/// <summary>
/// Represents a user's subscription with complete Stripe integration
/// </summary>
public class UserSubscription
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the user
    /// </summary>
    [Required]
    [MaxLength(450)]
    public required string AspNetUserId { get; set; }

    /// <summary>
    /// User ID property for business entity relationships (matches User.Id type)
    /// </summary>
    [Required]
    public int UserId { get; set; }

    /// <summary>
    /// Navigation property to User entity (via User.Id foreign key)
    /// </summary>
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    // S12 (FIND-105): the three Stripe ids are null on a row Stripe did not issue
    // (Source = AdminGrant). A complimentary grant has no Stripe subscription, customer or
    // price, so it carries none rather than synthetic admin_… / price_… placeholders that
    // look like Stripe ids to every reader and reporting query.

    /// <summary>Stripe subscription id (<c>sub_…</c>); null on an admin grant.</summary>
    [MaxLength(255)]
    public string? StripeSubscriptionId { get; set; }

    /// <summary>Stripe customer id (<c>cus_…</c>); null on an admin grant.</summary>
    [MaxLength(255)]
    public string? StripeCustomerId { get; set; }

    /// <summary>Stripe price id (<c>price_…</c>); null on an admin grant.</summary>
    [MaxLength(255)]
    public string? StripePriceId { get; set; }

    /// <summary>
    /// Plan ID
    /// </summary>
    [Required]
    [MaxLength(255)]
    public required string PlanId { get; set; }

    /// <summary>
    /// Subscription status
    /// </summary>
    [Required]
    [MaxLength(50)]
    public required string Status { get; set; }

    public DateTime CurrentPeriodStart { get; set; }

    public DateTime CurrentPeriodEnd { get; set; }

    /// <summary>
    /// Whether subscription is set to cancel at period end
    /// </summary>
    public bool CancelAtPeriodEnd { get; set; } = false;

    /// <summary>
    /// Trial start date
    /// </summary>
    public DateTime? TrialStart { get; set; }

    /// <summary>
    /// Trial end date
    /// </summary>
    public DateTime? TrialEnd { get; set; }

    /// <summary>
    /// Subscription amount in cents
    /// </summary>
    public long AmountCents { get; set; }

    /// <summary>
    /// Subscription amount as decimal
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    /// <summary>
    /// Currency code
    /// </summary>
    [MaxLength(3)]
    public string Currency { get; set; } = "USD";

    /// <summary>
    /// Billing interval (month, year, etc.)
    /// </summary>
    [MaxLength(20)]
    public string Interval { get; set; } = "month";

    public int IntervalCount { get; set; } = 1;

    /// <summary>
    /// Subscription metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? Metadata { get; set; }

    /// <summary>
    /// Usage tracking data as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? UsageData { get; set; }

    /// <summary>
    /// Plan limits and features as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? PlanFeatures { get; set; }

    /// <summary>
    /// When this subscription was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this subscription was last updated
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When the last payment was processed
    /// </summary>
    public DateTime? LastPaymentAt { get; set; }

    /// <summary>
    /// When this subscription was canceled (if applicable)
    /// </summary>
    public DateTime? CanceledAt { get; set; }

    /// <summary>
    /// When this subscription ended (if applicable)
    /// </summary>
    public DateTime? EndedAt { get; set; }

    /// <summary>
    /// S10 (FIND-103): a downgrade the user asked for that takes effect at the end of the
    /// current period. <see cref="PlanId"/> stays the plan the user paid for until then; a
    /// Stripe Subscription Schedule (<see cref="PendingScheduleId"/>) switches the price at
    /// <see cref="PendingChangeAt"/>, and the <c>customer.subscription.updated</c> webhook that
    /// follows moves <see cref="PlanId"/> and clears these fields. Null when no change is pending.
    /// </summary>
    [MaxLength(255)]
    public string? PendingPlanId { get; set; }

    /// <summary>S10: the billing interval (<c>month</c>/<c>year</c>) the pending plan is billed on.</summary>
    [MaxLength(20)]
    public string? PendingInterval { get; set; }

    /// <summary>S10: when the pending change takes effect (UTC) — the current period's end.</summary>
    public DateTime? PendingChangeAt { get; set; }

    /// <summary>
    /// S10: the Stripe Subscription Schedule (<c>sub_sched_…</c>) that carries the pending
    /// change. A <c>subscription_schedule.released</c>/<c>canceled</c> event for this id (e.g. the
    /// change was undone in the Stripe dashboard) clears the pending change.
    /// </summary>
    [MaxLength(255)]
    public string? PendingScheduleId { get; set; }

    /// <summary>S10: forgets a pending plan change (it took effect, was replaced, or was undone).</summary>
    public void ClearPendingChange()
    {
        PendingPlanId = null;
        PendingInterval = null;
        PendingChangeAt = null;
        PendingScheduleId = null;
    }

    /// <summary>
    /// S08 (FIND-101): while the row is <c>past_due</c> (a renewal payment failed and
    /// Stripe is retrying), the user keeps the plan until this instant. Stamped once, at
    /// the first failure, as that moment plus the configured grace
    /// (<see cref="SubscriptionGraceOptions.PastDueGraceDays"/>); later retries do not
    /// extend it. Kept while the row is <c>unpaid</c> (so the lapse stays explainable),
    /// cleared when the subscription recovers or ends. Null otherwise.
    /// Maintained only through <see cref="ApplyStatus"/>.
    /// </summary>
    public DateTime? PastDueGraceEndsAt { get; set; }

    /// <summary>
    /// S08 (FIND-101): the ONE way code changes <see cref="Status"/> on a known row, so the
    /// past-due grace window follows every transition — webhook, Stripe re-sync or local
    /// update. Entering <c>past_due</c> stamps <see cref="PastDueGraceEndsAt"/> (first
    /// failure only); <c>unpaid</c> keeps it; any other status clears it.
    /// </summary>
    public void ApplyStatus(string status, DateTime nowUtc, TimeSpan pastDueGrace)
    {
        Status = status;
        if (status == SubscriptionStatus.PastDue)
        {
            PastDueGraceEndsAt ??= nowUtc + pastDueGrace;
        }
        else if (status != SubscriptionStatus.Unpaid)
        {
            PastDueGraceEndsAt = null;
        }
    }

    /// <summary>
    /// Whether this subscription currently entitles the user (in memory only).
    /// Computed, NOT mapped: never use it inside a LINQ-to-EF query (FIND-095) —
    /// use <see cref="UserSubscriptionQueries.ActiveSubscriptions(IQueryable{UserSubscription})"/>,
    /// which applies the same rule over persisted columns.
    /// </summary>
    [NotMapped]
    public bool IsActive => UserSubscriptionQueries.IsEntitled(Status, CurrentPeriodEnd, PastDueGraceEndsAt, DateTime.UtcNow);

    /// <summary>
    /// Whether this subscription is in trial period
    /// </summary>
    public bool IsInTrial => TrialStart.HasValue && TrialEnd.HasValue &&
                            DateTime.UtcNow >= TrialStart && DateTime.UtcNow <= TrialEnd;

    public int DaysUntilNextBilling => (int)(CurrentPeriodEnd - DateTime.UtcNow).TotalDays;

    /// <summary>
    /// W1-6: provenance — "stripe" for real Stripe-issued subscriptions,
    /// "admin_grant" for complimentary plans an admin granted (S12: no Stripe ids).
    /// Webhook handlers MUST skip rows where Source != Stripe.
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Source { get; set; } = SubscriptionSource.Stripe;

    [Timestamp]
    public byte[] RowVersion { get; set; } = new byte[] { 0, 0, 0, 0, 0, 0, 0, 1 };
}
