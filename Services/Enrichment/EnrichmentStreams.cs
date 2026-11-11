#nullable enable
namespace SailNexus.Services.Enrichment;

/// <summary>Constants shared between the transport publisher and the consumer.
/// Keep in sync with <c>scraper_service/streams/enrichment_stream_consumer.py</c>.</summary>
internal static class EnrichmentStreams
{
    public const string RequestsStream = "enrichment:requests";
    public const string ResultsStream = "enrichment:results";
    public const string DeadLetterStream = "enrichment:results:dlq";
    public const string DotnetConsumerGroup = "dotnet-enrichment";
    public const string PythonConsumerGroup = "python-enricher";
    public const int MaxStreamLength = 100_000;
    public const int MaxDeliveryAttempts = 3;
}
