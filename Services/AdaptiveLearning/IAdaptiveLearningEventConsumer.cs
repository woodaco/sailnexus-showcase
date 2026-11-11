using SailNexus.DTOs.Scrapers.Streams;

namespace SailNexus.Services.AdaptiveLearning;

/// <summary>
/// Persists the four variants of the scraper:learning_rules stream
/// into the .NET adaptive-learning tables. Idempotency on duplicate
/// stream messages is enforced upstream by IScraperIdempotencyService;
/// this consumer assumes it only sees each (stream, message-id) once.
///
/// Each Handle* method may also broadcast via ISemanticBroadcaster so
/// admin UIs flash the rule list live.
/// </summary>
public interface IAdaptiveLearningEventConsumer
{
    Task HandleRuleProposedAsync(
        StreamEnvelope<LearningRuleProposedPayload> envelope,
        CancellationToken cancellationToken = default);

    Task HandleRuleAppliedAsync(
        StreamEnvelope<LearningRuleAppliedPayload> envelope,
        CancellationToken cancellationToken = default);

    Task HandleRuleDeactivatedAsync(
        StreamEnvelope<LearningRuleDeactivatedPayload> envelope,
        CancellationToken cancellationToken = default);

    Task HandleRuleMetricUpdatedAsync(
        StreamEnvelope<LearningRuleMetricUpdatedPayload> envelope,
        CancellationToken cancellationToken = default);
}
