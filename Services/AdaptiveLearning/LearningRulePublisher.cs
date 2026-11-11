using System.Text.Json;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.Monitoring;
using SailNexus.Services.Scrapers;
using StackExchange.Redis;

namespace SailNexus.Services.AdaptiveLearning;

/// <summary>
/// Redis-Streams implementation of <see cref="ILearningRulePublisher"/>.
/// Writes XADD envelopes to <see cref="ScraperStreamConsumerService.StreamLearningRules"/>
/// using the same wire format Python uses, so both sides land in the
/// same consumer group on the .NET side.
///
/// <para>
/// W4-10 hardening (Escalate strategy): on Redis publish failure we
/// (a) log a structured Error (not Warning) so the failure surfaces in
/// the admin error feed, (b) increment a <see cref="IMetricsService"/>
/// counter so dashboards see the rate, and (c) update
/// <see cref="ILearningRulePublishHealth"/> so the admin diagnostics
/// endpoint can show "last failure at X, N failures since boot". The
/// publish is not retried — the DB write the caller already committed
/// represents the truth and consumers will re-pick-up state on next
/// rule activity. We escalate so operators see the divergence instead
/// of swallowing it.
/// </para>
/// </summary>
public sealed class LearningRulePublisher : ILearningRulePublisher
{
    private const int MaxStreamLength = 100_000;
    private const string FailureMetric = "learning_rule_publish_failed";
    private const string SuccessMetric = "learning_rule_publish_succeeded";

    private readonly IConnectionMultiplexer _redis;
    private readonly IMetricsService _metrics;
    private readonly ILearningRulePublishHealth _health;
    private readonly ILogger<LearningRulePublisher> _logger;

    private static readonly JsonSerializerOptions PayloadJson = new()
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    public LearningRulePublisher(
        IConnectionMultiplexer redis,
        IMetricsService metrics,
        ILearningRulePublishHealth health,
        ILogger<LearningRulePublisher> logger)
    {
        _redis = redis;
        _metrics = metrics;
        _health = health;
        _logger = logger;
    }

    public Task<string?> PublishRuleProposedAsync(
        LearningRuleProposedPayload payload,
        CancellationToken cancellationToken = default)
        => PublishAsync(LearningRuleKinds.RuleProposed, payload.ScraperId, payload, cancellationToken);

    public Task<string?> PublishRuleDeactivatedAsync(
        LearningRuleDeactivatedPayload payload,
        CancellationToken cancellationToken = default)
        => PublishAsync(LearningRuleKinds.RuleDeactivated, scraperId: null, payload, cancellationToken);

    public Task<string?> PublishRuleMetricUpdatedAsync(
        LearningRuleMetricUpdatedPayload payload,
        CancellationToken cancellationToken = default)
        => PublishAsync(LearningRuleKinds.RuleMetricUpdated, scraperId: null, payload, cancellationToken);

    private async Task<string?> PublishAsync<TPayload>(
        string kind,
        int? scraperId,
        TPayload payload,
        CancellationToken cancellationToken) where TPayload : notnull
    {
        cancellationToken.ThrowIfCancellationRequested();
        var correlationId = Guid.NewGuid().ToString("N");
        try
        {
            var db = _redis.GetDatabase();
            var payloadJson = JsonSerializer.Serialize(payload, PayloadJson);
            var occurredAt = DateTime.UtcNow.ToString("O");

            var entries = new[]
            {
                new NameValueEntry("kind", kind),
                new NameValueEntry("run_id", 0), // .NET-published rules don't belong to a scraper run
                new NameValueEntry("scraper_id", scraperId.HasValue ? scraperId.Value.ToString() : ""),
                new NameValueEntry("correlation_id", correlationId),
                new NameValueEntry("occurred_at", occurredAt),
                new NameValueEntry("payload", payloadJson),
            };

            var id = await db.StreamAddAsync(
                ScraperStreamConsumerService.StreamLearningRules,
                entries,
                maxLength: MaxStreamLength,
                useApproximateMaxLength: true);

            _logger.LogDebug(
                "Published {Kind} envelope to {Stream} id={MessageId} bytes={Bytes} correlation={CorrelationId}",
                kind, ScraperStreamConsumerService.StreamLearningRules, id, payloadJson.Length, correlationId);

            _health.RecordSuccess();
            await _metrics.IncrementCounterAsync(SuccessMetric, new Dictionary<string, string>
            {
                ["kind"] = kind,
            });

            return id.ToString();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Escalate, do not swallow. The rule's DB row was already written
            // by the caller; failing to publish means downstream consumers
            // (Python rule cache, AdaptiveLearningEventConsumer) won't see
            // the change. We log structured Error, increment a metric, and
            // record on the health tracker so the admin diagnostics page
            // exposes the divergence.
            _logger.LogError(ex,
                "scraper:learning_rules publish FAILED kind={Kind} scraperId={ScraperId} correlation={CorrelationId} — DB state may diverge from stream consumers until publish recovers",
                kind, scraperId, correlationId);

            _health.RecordFailure(kind, ex);
            try
            {
                await _metrics.IncrementCounterAsync(FailureMetric, new Dictionary<string, string>
                {
                    ["kind"] = kind,
                    ["exception"] = ex.GetType().Name,
                });
            }
            catch (Exception metricsEx)
            {
                // Metrics backend failing during a publish failure is a
                // separate problem; logging it doesn't help the caller, so
                // we just trace and continue.
                _logger.LogDebug(metricsEx, "metrics publish failed during learning_rule failure path");
            }

            return null;
        }
    }
}
