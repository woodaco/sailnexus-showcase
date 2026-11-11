namespace SailNexus.Models.Subscription;

/// <summary>
/// S08 (FIND-101): how long a paying subscriber keeps their plan after a renewal payment
/// fails. Bound from the <c>Subscription</c> configuration section
/// (<c>Subscription:PastDueGraceDays</c>). The window starts at the first failure; Stripe's
/// retries inside it do not extend it. Owner decision Q4 (the grace length) — default 7 days.
/// </summary>
public sealed class SubscriptionGraceOptions
{
    public const string SectionName = "Subscription";

    public const int DefaultPastDueGraceDays = 7;

    /// <summary>Grace length in days. Values below zero are treated as zero (no grace).</summary>
    public int PastDueGraceDays { get; set; } = DefaultPastDueGraceDays;

    /// <summary>The grace window as a span, never negative.</summary>
    public TimeSpan PastDueGrace => TimeSpan.FromDays(Math.Max(0, PastDueGraceDays));

    /// <summary>The grace of an options instance, or the default when none is supplied (tests, tools).</summary>
    public static TimeSpan Resolve(Microsoft.Extensions.Options.IOptions<SubscriptionGraceOptions>? options) =>
        (options?.Value ?? new SubscriptionGraceOptions()).PastDueGrace;
}
