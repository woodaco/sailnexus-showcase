#nullable enable
using System.Text.Json;
using SailNexus.DTOs.Enrichment;
using StackExchange.Redis;

namespace SailNexus.Services.Enrichment;

public sealed class RedisEnrichmentTransport : IEnrichmentTransport
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisEnrichmentTransport> _logger;

    public RedisEnrichmentTransport(
        IConnectionMultiplexer redis,
        ILogger<RedisEnrichmentTransport> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    public async Task PublishRequestAsync(EnrichmentRequestPayload payload, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var json = JsonSerializer.Serialize(payload, JsonOptions);

        var messageId = await db.StreamAddAsync(
            EnrichmentStreams.RequestsStream,
            new NameValueEntry[] { new("payload", json) },
            maxLength: EnrichmentStreams.MaxStreamLength,
            useApproximateMaxLength: true);

        _logger.LogInformation(
            "Published enrichment request jobId={JobId} correlationId={CorrelationId} streamId={StreamId}",
            payload.JobId, payload.CorrelationId, messageId);
    }
}
