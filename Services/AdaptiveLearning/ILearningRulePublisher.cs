using SailNexus.DTOs.Scrapers.Streams;

namespace SailNexus.Services.AdaptiveLearning;

/// <summary>
/// .NET-side publisher for the scraper:learning_rules Redis stream.
/// Python publishes too — both producers use the same envelope wire
/// format so the .NET AdaptiveLearningEventConsumer handles them
/// uniformly.
///
/// Used by recommendation-side jobs (FeedbackLearningJob) that want
/// to propose new rules from cross-rule drift detection, and by
/// admin tooling (Insights tab "Create rule from insight").
/// </summary>
public interface ILearningRulePublisher
{
    Task<string?> PublishRuleProposedAsync(
        LearningRuleProposedPayload payload,
        CancellationToken cancellationToken = default);

    Task<string?> PublishRuleDeactivatedAsync(
        LearningRuleDeactivatedPayload payload,
        CancellationToken cancellationToken = default);

    Task<string?> PublishRuleMetricUpdatedAsync(
        LearningRuleMetricUpdatedPayload payload,
        CancellationToken cancellationToken = default);
}
