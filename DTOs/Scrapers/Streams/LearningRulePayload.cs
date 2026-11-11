using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// Variant tag for the four payload shapes the scraper:learning_rules
/// stream carries. The Python publisher writes the matching string into
/// the envelope <c>kind</c> field, and the dispatch arm in
/// <c>ScraperStreamConsumerService.DispatchLearningRulesAsync</c> picks
/// the right handler.
/// </summary>
public static class LearningRuleKinds
{
    public const string RuleProposed = "rule_proposed";
    public const string RuleApplied = "rule_applied";
    public const string RuleDeactivated = "rule_deactivated";
    public const string RuleMetricUpdated = "rule_metric_updated";
}

/// <summary>
/// kind=rule_proposed — Python derived a candidate rule from rejection
/// patterns. .NET materializes it as an AdaptiveLearningRule row.
/// </summary>
public sealed record LearningRuleProposedPayload
{
    [JsonPropertyName("scraper_id")] public required int ScraperId { get; init; }
    [JsonPropertyName("domain")] public string? Domain { get; init; }
    [JsonPropertyName("field_name")] public string? FieldName { get; init; }
    [JsonPropertyName("rule_name")] public required string RuleName { get; init; }
    [JsonPropertyName("rule_description")] public string? RuleDescription { get; init; }
    [JsonPropertyName("rule_type")] public required string RuleType { get; init; }
    [JsonPropertyName("rule_category")] public string? RuleCategory { get; init; }
    [JsonPropertyName("source_rule_id")] public string? SourceRuleId { get; init; }
    [JsonPropertyName("conditions")] public JsonElement? Conditions { get; init; }
    [JsonPropertyName("actions")] public JsonElement? Actions { get; init; }
    [JsonPropertyName("priority")] public int Priority { get; init; }
    [JsonPropertyName("confidence_score")] public decimal ConfidenceScore { get; init; }
    [JsonPropertyName("impact_score")] public decimal ImpactScore { get; init; }
    [JsonPropertyName("metadata")] public JsonElement? Metadata { get; init; }
}

/// <summary>
/// kind=rule_applied — a single application of a rule during extraction
/// or moderation. .NET persists one AdaptiveLearningRuleApplication row
/// and increments aggregate counters.
/// </summary>
public sealed record LearningRuleAppliedPayload
{
    [JsonPropertyName("source_rule_id")] public required string SourceRuleId { get; init; }
    [JsonPropertyName("scraper_run_id")] public int? ScraperRunId { get; init; }
    [JsonPropertyName("boat_listing_id")] public int? BoatListingId { get; init; }
    [JsonPropertyName("domain")] public string? Domain { get; init; }
    [JsonPropertyName("field_name")] public string? FieldName { get; init; }
    [JsonPropertyName("outcome")] public required string Outcome { get; init; }   // "succeeded" | "failed" | "skipped"
    [JsonPropertyName("before_value")] public string? BeforeValue { get; init; }
    [JsonPropertyName("after_value")] public string? AfterValue { get; init; }
    [JsonPropertyName("failure_reason")] public string? FailureReason { get; init; }
    [JsonPropertyName("duration_ms")] public long DurationMs { get; init; }
    [JsonPropertyName("context")] public JsonElement? Context { get; init; }
}

/// <summary>
/// kind=rule_deactivated — Python's local optimizer (or operator action
/// on the Python side) decided to deactivate a rule. .NET mirrors the
/// IsActive=false transition and stamps DeactivatedAt/DeactivationReason.
/// </summary>
public sealed record LearningRuleDeactivatedPayload
{
    [JsonPropertyName("source_rule_id")] public required string SourceRuleId { get; init; }
    [JsonPropertyName("reason")] public required string Reason { get; init; }
}

/// <summary>
/// kind=rule_metric_updated — periodic confidence/impact re-estimate
/// from Python. .NET applies the EMA update without recomputing
/// success rates from individual applications.
/// </summary>
public sealed record LearningRuleMetricUpdatedPayload
{
    [JsonPropertyName("source_rule_id")] public required string SourceRuleId { get; init; }
    [JsonPropertyName("confidence_score")] public decimal? ConfidenceScore { get; init; }
    [JsonPropertyName("impact_score")] public decimal? ImpactScore { get; init; }
    [JsonPropertyName("performance_score")] public decimal? PerformanceScore { get; init; }
    [JsonPropertyName("priority")] public int? Priority { get; init; }
}
