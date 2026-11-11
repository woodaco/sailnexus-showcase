using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Scrapers;
using SailNexus.Services.AdaptiveLearning;
using SailNexus.Services.Semantic;
using System.IO.Compression;
using System.Text.Json;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Scoped impl of <see cref="IStreamMessageDispatcher"/>. Owns envelope
/// parsing, per-stream + per-kind routing, and envelope-to-request DTO
/// mapping for all scraper streams.
///
/// Behavioral parity with the old <c>ScraperStreamConsumerService.Dispatch
/// /Dlq</c> partials (T-0688 Wave D) is required: terminal-status cancel
/// signal clear is preserved in <see cref="DispatchStatusAsync"/>;
/// idempotency + ACK still live on
/// <see cref="ScraperStreamConsumerService.ProcessMessageAsync"/> (the
/// caller). Compressed-payload decompression + envelope schema are
/// unchanged.
///
/// T-0688 Wave E: the single <c>IScraperCallbackManager</c> dep was split
/// into three narrow services (<see cref="IScraperStatusCallbackService"/>,
/// <see cref="IScraperSemanticCallbackService"/>,
/// <see cref="IScraperFixtureCallbackService"/>) — every call site here
/// now targets the narrow service that owns the relevant payload kind.
/// </summary>
public sealed class StreamMessageDispatcher : IStreamMessageDispatcher
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IScraperStatusCallbackService _statusService;
    private readonly IScraperSemanticCallbackService _semanticService;
    private readonly IScraperFixtureCallbackService _fixtureService;
    private readonly ISemanticBroadcaster _broadcaster;
    private readonly IAdaptiveLearningEventConsumer _adaptiveLearningConsumer;
    private readonly IScraperCancellationSignal? _cancellationSignal;
    private readonly ILogger<StreamMessageDispatcher> _logger;

    public StreamMessageDispatcher(
        IScraperStatusCallbackService statusService,
        IScraperSemanticCallbackService semanticService,
        IScraperFixtureCallbackService fixtureService,
        ISemanticBroadcaster broadcaster,
        IAdaptiveLearningEventConsumer adaptiveLearningConsumer,
        ILogger<StreamMessageDispatcher> logger,
        IScraperCancellationSignal? cancellationSignal = null)
    {
        _statusService = statusService;
        _semanticService = semanticService;
        _fixtureService = fixtureService;
        _broadcaster = broadcaster;
        _adaptiveLearningConsumer = adaptiveLearningConsumer;
        _logger = logger;
        _cancellationSignal = cancellationSignal;
    }

    public async Task DispatchAsync(
        string stream,
        Dictionary<string, string> fields,
        CancellationToken cancellationToken)
    {
        var kind = fields.GetValueOrDefault("kind") ?? "";

        switch (stream)
        {
            case ScraperStreamConsumerService.StreamStatus:
                await DispatchEnvelopeAsync<StatusPayload>(fields, DispatchStatusAsync);
                break;

            case ScraperStreamConsumerService.StreamListings:
                await DispatchListingsAsync(kind, fields);
                break;

            case ScraperStreamConsumerService.StreamSemantic:
                await DispatchSemanticAsync(kind, fields);
                break;

            case ScraperStreamConsumerService.StreamErrors:
                await DispatchEnvelopeAsync<ErrorPayload>(fields, async env =>
                {
                    var p = env.Payload;
                    _logger.LogError(
                        "scraper:errors envelope. RunId={RunId} ScraperId={ScraperId} ErrorType={ErrorType} ErrorCode={ErrorCode} Url={Url} WorkerId={WorkerId} TsUtc={TsUtc} Message={Message}",
                        env.RunId, env.ScraperId, p.ErrorType, p.ErrorCode,
                        p.Url, p.WorkerId, p.TsUtc, p.Message);
                    await _fixtureService.RecordErrorAsync(env.RunId, env.ScraperId, p);
                });
                break;

            case ScraperStreamConsumerService.StreamEnrichment:
                await DispatchEnrichmentAsync(kind, fields);
                break;

            case ScraperStreamConsumerService.StreamFixture:
                await DispatchFixtureAsync(kind, fields);
                break;

            case ScraperStreamConsumerService.StreamWorker:
                await DispatchEnvelopeAsync<WorkerFailedPayload>(fields, async env =>
                {
                    await _fixtureService.ProcessWorkerFailedAsync(env.Payload);
                });
                break;

            case ScraperStreamConsumerService.StreamLearningRules:
                await DispatchLearningRulesAsync(kind, fields);
                break;

            default:
                _logger.LogWarning("Unknown stream: {Stream}", stream);
                break;
        }
    }

    // ------------------------------------------------------------------
    // Per-stream dispatch
    // ------------------------------------------------------------------

    private async Task DispatchStatusAsync(StreamEnvelope<StatusPayload> env)
    {
        var request = BuildStatusUpdate(env);
        var result = await _statusService.UpdateStatusAsync(request);

        if (!result.Success && !result.Duplicate)
        {
            throw new InvalidOperationException(
                $"Status update failed for run {request.RunId}: {result.Message}");
        }

        if (TerminalStatuses.Contains(request.Status))
        {
            try
            {
                if (_cancellationSignal is not null)
                {
                    await _cancellationSignal.ClearAsync(request.RunId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to clear cancellation signal for run {RunId} after terminal status {Status}",
                    request.RunId, request.Status);
            }
        }
    }

    private static readonly HashSet<string> TerminalStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "completed", "failed", "cancelled", "canceled", "stopped"
    };

    private async Task DispatchListingsAsync(string kind, Dictionary<string, string> fields)
    {
        switch (kind)
        {
            case "boat":
                await DispatchEnvelopeAsync<ListingsPayload>(fields, async env =>
                {
                    var req = new PythonScraperListingsUpdate
                    {
                        RunId = env.RunId,
                        Listings = MapListings(env.Payload)
                    };
                    var result = await _statusService.ProcessListingsAsync(req);
                    if (!result.Success && !result.Duplicate)
                    {
                        throw new InvalidOperationException(
                            $"Listings processing failed for run {env.RunId}: {result.Message}");
                    }
                });
                break;

            case "discovery":
                // W4-8: log-only by design.
                // Discovery payloads enumerate candidate listing URLs the worker
                // intends to fetch next; they are an observability signal, not a
                // primary data product. Each URL the worker actually visits will
                // emit its own "boat" kind on this same stream (handled above)
                // which goes through the full listings pipeline and lands in
                // BoatListings. Persisting the discovery payload separately would
                // duplicate that data with no consumer to read it. Keep the
                // structured log so operators can audit run breadth (count +
                // source URL) without adding a parallel table.
                await DispatchEnvelopeAsync<DiscoveryPayload>(fields, env =>
                {
                    _logger.LogInformation(
                        "Discovery payload received. RunId={RunId}, ScraperId={ScraperId}, SourceUrl={SourceUrl}, Count={Count}",
                        env.RunId, env.Payload.ScraperId, env.Payload.SourceUrl,
                        env.Payload.DiscoveredBoats.Count);
                    return Task.CompletedTask;
                });
                break;

            default:
                _logger.LogWarning("Unknown listings kind: {Kind}", kind);
                break;
        }
    }

    private async Task DispatchSemanticAsync(string kind, Dictionary<string, string> fields)
    {
        switch (kind)
        {
            case "semantic_analysis":
                await DispatchEnvelopeAsync<SemanticAnalysisPayload>(fields, async env =>
                {
                    var req = BuildSemanticAnalysisRequest(env);
                    var r = await _semanticService.ProcessSemanticAnalysisAsync(req);
                    if (!r.Success)
                        throw new InvalidOperationException($"Semantic analysis failed: {r.Message}");
                });
                break;

            case "market_intelligence":
                await DispatchEnvelopeAsync<MarketIntelligencePayload>(fields, async env =>
                {
                    var req = BuildMarketIntelligenceRequest(env);
                    // W4-7: was previously swallowing the result — a Python-side
                    // success-false would silently ACK and never retry. Now throws
                    // so the outer ProcessMessageAsync catch skips ACK and XAUTOCLAIM
                    // can redeliver. Behavior now matches Status + Listings +
                    // SemanticAnalysis branches above.
                    var r = await _semanticService.ProcessMarketIntelligenceAsync(req);
                    if (!r.Success)
                        throw new InvalidOperationException(
                            $"Market intelligence processing failed for run {env.RunId}: {r.Message}");
                });
                break;

            case "recommendations":
                await DispatchEnvelopeAsync<RecommendationsPayload>(fields, async env =>
                {
                    var req = BuildRecommendationsRequest(env);
                    var r = await _semanticService.ProcessRecommendationsAsync(req);
                    if (!r.Success)
                        throw new InvalidOperationException(
                            $"Recommendations processing failed for run {env.RunId}: {r.Message}");
                });
                break;

            case "learning_feedback":
                await DispatchEnvelopeAsync<LearningFeedbackPayload>(fields, async env =>
                {
                    var req = BuildLearningFeedbackRequest(env);
                    var r = await _semanticService.ProcessLearningFeedbackAsync(req);
                    if (!r.Success)
                        throw new InvalidOperationException(
                            $"Learning feedback processing failed for run {env.RunId}: {r.Message}");
                });
                break;

            // The legacy "adaptive_learning" envelope kind on scraper:semantic
            // was removed during the Adaptive Learning rebuild — all rule
            // data now flows through the scraper:learning_rules stream
            // (StreamLearningRules). See LearningRulePayload.cs.

            case "analysis_progress":
                await DispatchBroadcastAsync<AnalysisProgressPayload>(fields,
                    (p, ct) => _broadcaster.BroadcastAnalysisProgressAsync(p, ct));
                break;

            case "analysis_complete":
                await DispatchBroadcastAsync<AnalysisCompletePayload>(fields,
                    (p, ct) => _broadcaster.BroadcastAnalysisCompleteAsync(p, ct));
                break;

            case "market_update":
                await DispatchBroadcastAsync<MarketUpdatePayload>(fields,
                    (p, ct) => _broadcaster.BroadcastMarketUpdateAsync(p, ct));
                break;

            case "recommendation_generated":
                await DispatchBroadcastAsync<RecommendationGeneratedPayload>(fields,
                    (p, ct) => _broadcaster.BroadcastRecommendationGeneratedAsync(p, ct));
                break;

            case "learning_event":
                await DispatchBroadcastAsync<LearningEventPayload>(fields,
                    (p, ct) => _broadcaster.BroadcastLearningEventAsync(p, ct));
                break;

            case "quality_prediction":
                await DispatchBroadcastAsync<QualityPredictionPayload>(fields,
                    (p, ct) => _broadcaster.BroadcastQualityPredictionAsync(p, ct));
                break;

            default:
                _logger.LogWarning("Unknown semantic kind: {Kind}", kind);
                break;
        }
    }

    private async Task DispatchLearningRulesAsync(string kind, Dictionary<string, string> fields)
    {
        switch (kind)
        {
            case LearningRuleKinds.RuleProposed:
                await DispatchEnvelopeAsync<LearningRuleProposedPayload>(fields, env =>
                    _adaptiveLearningConsumer.HandleRuleProposedAsync(env, CancellationToken.None));
                break;

            case LearningRuleKinds.RuleApplied:
                await DispatchEnvelopeAsync<LearningRuleAppliedPayload>(fields, env =>
                    _adaptiveLearningConsumer.HandleRuleAppliedAsync(env, CancellationToken.None));
                break;

            case LearningRuleKinds.RuleDeactivated:
                await DispatchEnvelopeAsync<LearningRuleDeactivatedPayload>(fields, env =>
                    _adaptiveLearningConsumer.HandleRuleDeactivatedAsync(env, CancellationToken.None));
                break;

            case LearningRuleKinds.RuleMetricUpdated:
                await DispatchEnvelopeAsync<LearningRuleMetricUpdatedPayload>(fields, env =>
                    _adaptiveLearningConsumer.HandleRuleMetricUpdatedAsync(env, CancellationToken.None));
                break;

            default:
                _logger.LogWarning("Unknown learning_rules kind: {Kind}", kind);
                break;
        }
    }

    private async Task DispatchEnrichmentAsync(string kind, Dictionary<string, string> fields)
    {
        switch (kind)
        {
            case "dom_capture":
                await DispatchEnvelopeAsync<DomCapturePayload>(fields, async env =>
                {
                    await _fixtureService.ProcessDomCaptureAsync(env.RunId, env.Payload);
                });
                break;

            default:
                _logger.LogWarning("Unknown enrichment kind: {Kind}", kind);
                break;
        }
    }

    private async Task DispatchFixtureAsync(string kind, Dictionary<string, string> fields)
    {
        switch (kind)
        {
            case "pipeline_completed":
                await DispatchEnvelopeAsync<FixturePipelinePayload>(fields, async env =>
                {
                    await _fixtureService.ProcessFixturePipelineAsync(env.Payload);
                });
                break;

            case "seed_item":
                await DispatchEnvelopeAsync<FixtureSeedItemPayload>(fields, async env =>
                {
                    await _fixtureService.ProcessFixtureSeedItemAsync(env.Payload);
                });
                break;

            default:
                _logger.LogWarning("Unknown fixture kind: {Kind}", kind);
                break;
        }
    }

    // ------------------------------------------------------------------
    // Generic dispatch helpers
    // ------------------------------------------------------------------

    /// <summary>
    /// Parse the envelope and run the handler. If parsing fails this throws
    /// so the outer catch in <c>ProcessMessageAsync</c> skips ACK and the
    /// message is reclaimed on the next pending sweep.
    /// </summary>
    private async Task DispatchEnvelopeAsync<TPayload>(
        Dictionary<string, string> fields,
        Func<StreamEnvelope<TPayload>, Task> handler)
        where TPayload : notnull
    {
        var envelope = ParseEnvelope<TPayload>(fields)
            ?? throw new InvalidOperationException(
                $"Failed to parse envelope of type {typeof(TPayload).Name}");

        await handler(envelope);
    }

    private async Task DispatchBroadcastAsync<TPayload>(
        Dictionary<string, string> fields,
        Func<TPayload, CancellationToken, Task> handler)
        where TPayload : notnull
    {
        var envelope = ParseEnvelope<TPayload>(fields)
            ?? throw new InvalidOperationException(
                $"Failed to parse envelope of type {typeof(TPayload).Name}");

        await handler(envelope.Payload, CancellationToken.None);
    }

    // ------------------------------------------------------------------
    // Envelope parsing
    // ------------------------------------------------------------------

    private static StreamEnvelope<TPayload>? ParseEnvelope<TPayload>(Dictionary<string, string> fields)
        where TPayload : notnull
    {
        var kind = fields.GetValueOrDefault("kind");
        if (string.IsNullOrEmpty(kind))
            return null;

        if (!fields.TryGetValue("run_id", out var runIdStr) ||
            !int.TryParse(runIdStr, out var runId))
            return null;

        int? scraperId = null;
        if (fields.TryGetValue("scraper_id", out var sid) && int.TryParse(sid, out var parsedSid))
            scraperId = parsedSid;

        var correlationId = fields.GetValueOrDefault("correlation_id") ?? "";

        DateTime occurredAt = DateTime.UtcNow;
        if (fields.TryGetValue("occurred_at", out var occurredStr) &&
            DateTime.TryParse(occurredStr, null,
                System.Globalization.DateTimeStyles.RoundtripKind, out var parsedOccurred))
        {
            occurredAt = parsedOccurred;
        }

        if (!fields.TryGetValue("payload", out var payloadField) || payloadField is null)
            return null;

        string payloadJson = payloadField;
        if (fields.TryGetValue("payload_compressed", out var compressed) && compressed == "1")
        {
            try
            {
                var bytes = Convert.FromBase64String(payloadField);
                using var ms = new MemoryStream(bytes);
                using var gz = new GZipStream(ms, CompressionMode.Decompress);
                using var reader = new StreamReader(gz);
                payloadJson = reader.ReadToEnd();
            }
            catch
            {
                return null;
            }
        }

        TPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<TPayload>(payloadJson, JsonOpts);
        }
        catch
        {
            return null;
        }

        if (payload is null)
            return null;

        return new StreamEnvelope<TPayload>(kind, runId, scraperId, correlationId, occurredAt, payload);
    }

    // ------------------------------------------------------------------
    // Envelope → legacy request-DTO builders
    // ------------------------------------------------------------------

    private static PythonScraperStatusUpdate BuildStatusUpdate(StreamEnvelope<StatusPayload> env)
    {
        var p = env.Payload;

        var request = new PythonScraperStatusUpdate
        {
            RunId = env.RunId,
            ScraperConfigurationId = env.ScraperId ?? p.ScraperConfigurationId,
            Status = p.Status,
            SessionId = p.SessionId,
            ErrorMessage = p.ErrorMessage,
            StackTrace = p.StackTrace
        };

        if (p.Details is { Count: > 0 })
        {
            var details = new Dictionary<string, object>();
            foreach (var kv in p.Details)
            {
                details[kv.Key] = JsonElementToObject(kv.Value);
            }
            request.Details = details;
        }

        if (p.Results is not null)
        {
            request.Results = new CrawlResultDto
            {
                Url = p.Results.Url ?? "",
                Success = p.Results.Success,
                StatusCode = p.Results.StatusCode,
                ExtractedContent = p.Results.ExtractedContent,
                Duration = p.Results.DurationSeconds.HasValue
                    ? p.Results.DurationSeconds * 1000.0
                    : null
            };
        }

        return request;
    }

    private static List<ExtractedListingDto> MapListings(ListingsPayload payload)
    {
        var result = new List<ExtractedListingDto>(payload.Listings.Count);
        foreach (var l in payload.Listings)
        {
            var extracted = new Dictionary<string, object>
            {
                ["url"] = l.Url
            };
            if (l.Title is not null) extracted["title"] = l.Title;
            if (l.Price is not null) extracted["price"] = l.Price;
            if (l.Currency is not null) extracted["currency"] = l.Currency;
            if (l.Year is not null) extracted["year"] = l.Year;
            if (l.Make is not null) extracted["make"] = l.Make;
            if (l.Model is not null) extracted["model"] = l.Model;
            if (l.LengthFt is not null) extracted["length_ft"] = l.LengthFt;
            if (l.Location is not null) extracted["location"] = l.Location;
            if (l.Description is not null) extracted["description"] = l.Description;
            if (l.ImageUrls.Count > 0) extracted["image_urls"] = l.ImageUrls;

            foreach (var kv in l.RawFields)
            {
                extracted.TryAdd(kv.Key, JsonElementToObject(kv.Value));
            }

            result.Add(new ExtractedListingDto
            {
                Url = l.Url,
                ExtractedContent = extracted
            });
        }
        return result;
    }

    private static SemanticAnalysisCallbackRequest BuildSemanticAnalysisRequest(
        StreamEnvelope<SemanticAnalysisPayload> env)
    {
        var clusters = new List<ClusterResult>();
        foreach (var raw in env.Payload.Clusters)
        {
            clusters.Add(MapStreamCluster(raw));
        }

        var insightsSummary = string.Empty;
        if (env.Payload.Insights.TryGetValue("summary", out var summaryEl) &&
            summaryEl.ValueKind == JsonValueKind.String)
        {
            insightsSummary = summaryEl.GetString() ?? string.Empty;
        }

        return new SemanticAnalysisCallbackRequest
        {
            RunId = env.RunId,
            ScraperId = env.Payload.ScraperId,
            Timestamp = env.OccurredAt.ToString("O"),
            Success = true,
            AnalysisResults = new AnalysisResults
            {
                AnalysisId = env.Payload.AnalysisId,
                AnalysisType = "clustering",
                Success = true,
                ConfidenceScore = ReadDecimal(env.Payload.Metrics, "confidence_score", 0.8m),
                ProcessingTimeMs = (long)ReadDecimal(env.Payload.Metrics, "processing_time_ms", 0m),
                InsightsSummary = insightsSummary,
                ComponentsUsed = new List<string> { "semantic_clustering_engine" },
                ClusteringResults = new ClusteringResults
                {
                    Success = true,
                    Clusters = clusters,
                    ClustersFound = clusters.Count,
                    AlgorithmUsed = ReadString(env.Payload.Metrics, "algorithm_used") ?? "hybrid",
                    SilhouetteScore = ReadDecimal(env.Payload.Metrics, "silhouette_score", 0m),
                    ConfidenceScore = ReadDecimal(env.Payload.Metrics, "confidence_score", 0.8m),
                    ProcessingTimeMs = (long)ReadDecimal(env.Payload.Metrics, "processing_time_ms", 0m),
                }
            }
        };
    }

    private static ClusterResult MapStreamCluster(IReadOnlyDictionary<string, JsonElement> raw)
    {
        var cluster = new ClusterResult
        {
            ClusterId = ReadString(raw, "cluster_id") ?? Guid.NewGuid().ToString(),
            Label = ReadString(raw, "label") ?? "Unnamed Cluster",
            Size = (int)ReadDecimal(raw, "size", 0m),
            CoherenceScore = ReadDecimal(raw, "coherence_score", 0m),
            MarketCategory = ReadString(raw, "market_category") ?? string.Empty,
        };

        if (raw.TryGetValue("centroid_features", out var centroidEl) &&
            centroidEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in centroidEl.EnumerateObject())
            {
                if (TryReadDecimalElement(prop.Value, out var val))
                    cluster.CentroidFeatures[prop.Name] = val;
            }
        }

        if (raw.TryGetValue("key_themes", out var themesEl) &&
            themesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var t in themesEl.EnumerateArray())
            {
                if (t.ValueKind == JsonValueKind.String)
                    cluster.KeyThemes.Add(t.GetString() ?? string.Empty);
            }
        }

        if (raw.TryGetValue("representative_items", out var repEl) &&
            repEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in repEl.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var rep = new RepresentativeItem
                {
                    ItemId = ReadStringFromElement(item, "item_id") ?? string.Empty,
                    Title = ReadStringFromElement(item, "title") ?? string.Empty,
                    SimilarityScore = ReadDecimalFromElement(item, "similarity_score", 0m),
                };
                if (item.TryGetProperty("properties", out var propsEl) &&
                    propsEl.ValueKind == JsonValueKind.Object)
                {
                    foreach (var p in propsEl.EnumerateObject())
                    {
                        rep.Properties[p.Name] = p.Value.ValueKind == JsonValueKind.String
                            ? (p.Value.GetString() ?? string.Empty)
                            : p.Value.ToString();
                    }
                }
                cluster.RepresentativeItems.Add(rep);
            }
        }

        return cluster;
    }

    private static decimal ReadDecimal(
        IReadOnlyDictionary<string, JsonElement> map, string key, decimal fallback)
    {
        return map.TryGetValue(key, out var el) && TryReadDecimalElement(el, out var v) ? v : fallback;
    }

    private static string? ReadString(
        IReadOnlyDictionary<string, JsonElement> map, string key)
    {
        if (!map.TryGetValue(key, out var el)) return null;
        return el.ValueKind == JsonValueKind.String ? el.GetString() : el.ToString();
    }

    private static bool TryReadDecimalElement(JsonElement el, out decimal value)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.Number:
                if (el.TryGetDecimal(out value)) return true;
                if (el.TryGetDouble(out var d))
                {
                    value = (decimal)d;
                    return true;
                }
                break;
            case JsonValueKind.String:
                return decimal.TryParse(el.GetString(), System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out value);
        }
        value = 0m;
        return false;
    }

    private static string? ReadStringFromElement(JsonElement parent, string key)
    {
        if (!parent.TryGetProperty(key, out var el)) return null;
        return el.ValueKind == JsonValueKind.String ? el.GetString() : el.ToString();
    }

    private static decimal ReadDecimalFromElement(JsonElement parent, string key, decimal fallback)
    {
        if (!parent.TryGetProperty(key, out var el)) return fallback;
        return TryReadDecimalElement(el, out var v) ? v : fallback;
    }

    private static MarketIntelligenceCallbackRequest BuildMarketIntelligenceRequest(
        StreamEnvelope<MarketIntelligencePayload> env)
    {
        return new MarketIntelligenceCallbackRequest
        {
            RunId = env.RunId,
            ScraperId = env.Payload.ScraperId,
            Timestamp = env.OccurredAt.ToString("O")
        };
    }

    private static RecommendationsCallbackRequest BuildRecommendationsRequest(
        StreamEnvelope<RecommendationsPayload> env)
    {
        return new RecommendationsCallbackRequest
        {
            RunId = env.RunId,
            ScraperId = env.Payload.ScraperId,
            Timestamp = env.OccurredAt.ToString("O")
        };
    }

    private static LearningFeedbackCallbackRequest BuildLearningFeedbackRequest(
        StreamEnvelope<LearningFeedbackPayload> env)
    {
        return new LearningFeedbackCallbackRequest
        {
            RunId = env.RunId,
            ScraperId = env.Payload.ScraperId,
            Timestamp = env.OccurredAt.ToString("O")
        };
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private static object JsonElementToObject(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString() ?? "",
            JsonValueKind.Number => element.TryGetInt64(out var l) ? l : element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null!,
            _ => element.GetRawText()
        };
    }
}
