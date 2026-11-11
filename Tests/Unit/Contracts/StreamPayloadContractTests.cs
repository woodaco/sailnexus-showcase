#nullable enable
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.Models.Scrapers;
using Xunit;

namespace SailNexus.Tests.Unit.Contracts;

/// <summary>
/// Wire-contract guard for the Redis stream payload families
/// (<c>scraper:status|progress|listings|semantic|heartbeat|errors|enrichment|
/// fixture|worker|learning_rules</c>).
///
/// The C# records in <c>DTOs/Scrapers/Streams/</c> and the Pydantic models in
/// <c>scraper_service/streams/schemas.py</c> are two hand-maintained halves of
/// one snake_case wire format. Drift between them produces no exception at the
/// boundary — Python's <c>extra="forbid"</c> rejects the envelope, or .NET
/// silently deserializes nulls — only missing data downstream. These tests lock
/// the key set of every payload, the envelope shape, and the
/// <see cref="ScraperErrorCode"/> numbering against both a checked-in golden
/// and the live Python source.
/// </summary>
public class StreamPayloadContractTests
{
    /// <summary>
    /// The exact options <c>StreamMessageDispatcher</c> deserializes with.
    /// </summary>
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly Regex SnakeCase = new("^[a-z][a-z0-9]*(_[a-z0-9]+)*$", RegexOptions.Compiled);

    // ------------------------------------------------------------------
    // Golden: every payload record and its exact wire key set
    // ------------------------------------------------------------------

    /// <summary>
    /// C# record type -> the exact set of JSON keys it serializes. Adding,
    /// removing or renaming a property must break here first.
    /// </summary>
    private static readonly Dictionary<Type, string[]> GoldenKeys = new()
    {
        [typeof(StreamEnvelope<>)] = new[]
            { "kind", "run_id", "scraper_id", "correlation_id", "occurred_at", "payload" },

        [typeof(StatusPayload)] = new[]
        {
            "status", "scraper_configuration_id", "session_id", "items_scraped",
            "error_message", "stack_trace", "error_code", "details", "results"
        },
        [typeof(CrawlResultSummary)] = new[]
        {
            "url", "success", "status_code", "extracted_content",
            "media_count", "link_count", "duration_seconds"
        },
        [typeof(ProgressPayload)] = new[]
        {
            "phase", "subphase", "percent", "message", "items_found", "items_processed",
            "items_added", "items_updated", "items_skipped", "items_errored",
            "urls_visited", "urls_pending", "current_url", "metadata"
        },
        [typeof(ExtractedListing)] = new[]
        {
            "url", "title", "price", "currency", "year", "make", "model",
            "length_ft", "location", "description", "image_urls", "raw_fields"
        },
        [typeof(ListingsPayload)] = new[] { "listings", "count", "dom_capture", "metadata" },
        [typeof(DiscoveredBoat)] = new[] { "url", "title", "snippet", "quality_score" },
        [typeof(DiscoveryPayload)] = new[] { "scraper_id", "discovered_boats", "source_url", "metadata" },
        [typeof(SemanticAnalysisPayload)] = new[]
            { "scraper_id", "analysis_id", "clusters", "insights", "metrics" },
        [typeof(MarketIntelligencePayload)] = new[]
            { "scraper_id", "analysis_id", "segments", "trends", "price_distribution" },
        [typeof(RecommendationsPayload)] = new[]
            { "scraper_id", "analysis_id", "recommendations", "metadata" },
        [typeof(RecommendationGeneratedPayload)] = new[]
            { "user_id", "recommendation_count", "recommendation_types" },
        [typeof(LearningFeedbackPayload)] = new[]
            { "scraper_id", "domain", "event_type", "impact_score", "details" },
        [typeof(LearningEventPayload)] = new[] { "event_type", "domain", "impact" },
        [typeof(AnalysisProgressPayload)] = new[] { "analysis_id", "stage", "percent", "message" },
        [typeof(AnalysisCompletePayload)] = new[] { "analysis_id", "success", "result_summary" },
        [typeof(MarketUpdatePayload)] = new[] { "update_type", "segments", "metadata" },
        [typeof(QualityPredictionPayload)] = new[] { "url", "quality_score", "confidence", "features" },
        [typeof(HeartbeatPayload)] = new[] { "scraper_id", "status", "item_count" },
        [typeof(ErrorPayload)] = new[]
        {
            "error_type", "error_code", "message", "url", "run_id", "scraper_id",
            "worker_id", "retry_after", "stack", "ts_utc", "details"
        },
        [typeof(DomCapturePayload)] = new[]
        {
            "scraper_id", "url", "capture_id", "full_html_base64", "screenshot_base64", "metadata"
        },
        [typeof(FixturePipelinePayload)] = new[]
            { "pipeline_id", "scraper_id", "status", "results", "metadata" },
        [typeof(FixtureSeedItemPayload)] = new[] { "seed_id", "item_data" },
        [typeof(WorkerFailedPayload)] = new[]
            { "worker_id", "scraper_id", "error_message", "error_code", "stack_trace" },
        [typeof(LearningRuleProposedPayload)] = new[]
        {
            "scraper_id", "domain", "field_name", "rule_name", "rule_description", "rule_type",
            "rule_category", "source_rule_id", "conditions", "actions", "priority",
            "confidence_score", "impact_score", "metadata"
        },
        [typeof(LearningRuleAppliedPayload)] = new[]
        {
            "source_rule_id", "scraper_run_id", "boat_listing_id", "domain", "field_name",
            "outcome", "before_value", "after_value", "failure_reason", "duration_ms", "context"
        },
        [typeof(LearningRuleDeactivatedPayload)] = new[] { "source_rule_id", "reason" },
        [typeof(LearningRuleMetricUpdatedPayload)] = new[]
            { "source_rule_id", "confidence_score", "impact_score", "performance_score", "priority" },
    };

    /// <summary>Golden .NET <see cref="ScraperErrorCode"/> numbering.</summary>
    private static readonly Dictionary<string, int> GoldenErrorCodes = new(StringComparer.Ordinal)
    {
        ["Unknown"] = 0,
        ["NetworkError"] = 100,
        ["ConnectionRefused"] = 101,
        ["DnsResolutionFailed"] = 102,
        ["TimeoutError"] = 200,
        ["PageLoadTimeout"] = 201,
        ["ExtractionTimeout"] = 202,
        ["BotDetection"] = 300,
        ["CloudflareBlock"] = 301,
        ["CaptchaRequired"] = 302,
        ["RateLimit"] = 400,
        ["Http429"] = 401,
        ["Http403"] = 402,
        ["ProcessCrash"] = 500,
        ["BrowserCrash"] = 501,
        ["LlmError"] = 600,
        ["LlmTimeout"] = 601,
        ["LlmMalformedResponse"] = 602,
        ["ExtractionError"] = 700,
        ["JsonParseError"] = 701,
        ["SchemaValidationError"] = 702,
        ["HeartbeatTimeout"] = 800,
        ["RunOrphaned"] = 801,
    };

    // ------------------------------------------------------------------
    // Reflection helpers
    // ------------------------------------------------------------------

    private static IEnumerable<Type> PayloadTypes() =>
        typeof(StatusPayload).Assembly
            .GetTypes()
            .Where(t => t.Namespace == "SailNexus.DTOs.Scrapers.Streams")
            .Where(t => t is { IsClass: true, IsEnum: false, IsPublic: true })
            .Where(t => !(t.IsAbstract && t.IsSealed)) // exclude static classes (LearningRuleKinds)
            .Select(t => t.IsGenericType ? t.GetGenericTypeDefinition() : t)
            .Distinct();

    private static PropertyInfo[] WireProperties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(p => p.GetCustomAttribute<JsonIgnoreAttribute>() is null)
            .ToArray();

    private static string[] WireKeys(Type type) =>
        WireProperties(type)
            .Select(p => p.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

    private static string[] Sorted(IEnumerable<string> keys) =>
        keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();

    // ------------------------------------------------------------------
    // Reflection sweep
    // ------------------------------------------------------------------

    [Fact]
    public void EveryStreamDtoProperty_CarriesAnExplicitSnakeCaseJsonPropertyName()
    {
        var violations = new List<string>();

        foreach (var type in PayloadTypes())
        {
            foreach (var prop in WireProperties(type))
            {
                var attr = prop.GetCustomAttribute<JsonPropertyNameAttribute>();
                if (attr is null)
                {
                    violations.Add($"{type.Name}.{prop.Name}: missing [JsonPropertyName] " +
                                   "(System.Text.Json would emit PascalCase and Python's extra=\"forbid\" would reject it)");
                    continue;
                }

                if (!SnakeCase.IsMatch(attr.Name))
                {
                    violations.Add($"{type.Name}.{prop.Name}: wire name \"{attr.Name}\" is not snake_case");
                }
            }
        }

        Assert.Equal(Array.Empty<string>(), violations.ToArray());
    }

    [Fact]
    public void EveryStreamDto_HasAGoldenKeySet()
    {
        // A new payload record must be added to GoldenKeys (and to schemas.py).
        Assert.Equal(
            Sorted(GoldenKeys.Keys.Select(t => t.Name)),
            Sorted(PayloadTypes().Select(t => t.Name)));
    }

    [Fact]
    public void EveryStreamDto_MatchesItsGoldenKeySetExactly()
    {
        var mismatches = new List<string>();

        foreach (var (type, expected) in GoldenKeys)
        {
            var actual = WireKeys(type);
            if (!Sorted(expected).SequenceEqual(actual, StringComparer.Ordinal))
            {
                mismatches.Add($"{type.Name}: expected [{string.Join(", ", Sorted(expected))}] " +
                               $"but got [{string.Join(", ", actual)}]");
            }
        }

        Assert.Equal(Array.Empty<string>(), mismatches.ToArray());
    }

    [Fact]
    public void EveryStreamDto_HasNoDuplicateWireKeys()
    {
        foreach (var type in PayloadTypes())
        {
            var keys = WireKeys(type);
            Assert.Equal(keys.Length, keys.Distinct(StringComparer.Ordinal).Count());
        }
    }

    // ------------------------------------------------------------------
    // Envelope shape
    // ------------------------------------------------------------------

    [Fact]
    public void StreamEnvelope_SerializesExactlyTheSixWireFields()
    {
        var envelope = new StreamEnvelope<StatusPayload>(
            Kind: "status",
            RunId: 17,
            ScraperId: 42,
            CorrelationId: "corr-1",
            OccurredAt: new DateTime(2026, 8, 22, 10, 30, 0, DateTimeKind.Utc),
            Payload: new StatusPayload { Status = "running", ScraperConfigurationId = 42 });

        var json = JsonSerializer.Serialize(envelope, JsonOpts);
        using var doc = JsonDocument.Parse(json);

        Assert.Equal(
            Sorted(new[] { "kind", "run_id", "scraper_id", "correlation_id", "occurred_at", "payload" }),
            Sorted(doc.RootElement.EnumerateObject().Select(p => p.Name)));

        Assert.Equal("status", doc.RootElement.GetProperty("kind").GetString());
        Assert.Equal(17, doc.RootElement.GetProperty("run_id").GetInt32());
        Assert.Equal(42, doc.RootElement.GetProperty("scraper_id").GetInt32());
        Assert.Equal("corr-1", doc.RootElement.GetProperty("correlation_id").GetString());
        Assert.Equal("running", doc.RootElement.GetProperty("payload").GetProperty("status").GetString());
    }

    [Fact]
    public void StreamEnvelope_DeserializesPythonProducedSnakeCaseJson()
    {
        const string json = """
        {
          "kind": "status",
          "run_id": 17,
          "scraper_id": 42,
          "correlation_id": "corr-1",
          "occurred_at": "2026-08-22T10:30:00Z",
          "payload": { "status": "completed", "scraper_configuration_id": 42 }
        }
        """;

        var envelope = JsonSerializer.Deserialize<StreamEnvelope<StatusPayload>>(json, JsonOpts)!;

        Assert.Equal("status", envelope.Kind);
        Assert.Equal(17, envelope.RunId);
        Assert.Equal(42, envelope.ScraperId);
        Assert.Equal("corr-1", envelope.CorrelationId);
        Assert.Equal(new DateTime(2026, 8, 22, 10, 30, 0, DateTimeKind.Utc), envelope.OccurredAt.ToUniversalTime());
        Assert.Equal("completed", envelope.Payload.Status);
        Assert.Equal(42, envelope.Payload.ScraperConfigurationId);
    }

    // ------------------------------------------------------------------
    // StatusPayload: round-trip, python blob, tolerance, required members
    // ------------------------------------------------------------------

    [Fact]
    public void StatusPayload_RoundTripsEveryPropertyThroughJson()
    {
        var original = new StatusPayload
        {
            Status = "completed",
            ScraperConfigurationId = 42,
            SessionId = "s-1",
            ItemsScraped = 7,
            ErrorMessage = null,
            StackTrace = null,
            ErrorCode = 301,
            Details = new Dictionary<string, JsonElement>
            {
                ["attempt"] = JsonSerializer.Deserialize<JsonElement>("3")
            },
            Results = new CrawlResultSummary
            {
                Url = "https://example.test/boat/1",
                Success = false,
                StatusCode = 403,
                ExtractedContent = "{\"title\":\"x\"}",
                MediaCount = 4,
                LinkCount = 9,
                DurationSeconds = 1.25
            }
        };

        var json = JsonSerializer.Serialize(original, JsonOpts);
        var restored = JsonSerializer.Deserialize<StatusPayload>(json, JsonOpts)!;

        Assert.Equal("completed", restored.Status);
        Assert.Equal(42, restored.ScraperConfigurationId);
        Assert.Equal("s-1", restored.SessionId);
        Assert.Equal(7, restored.ItemsScraped);
        Assert.Null(restored.ErrorMessage);
        Assert.Null(restored.StackTrace);
        Assert.Equal(301, restored.ErrorCode);
        Assert.Equal(new[] { "attempt" }, restored.Details.Keys.ToArray());
        Assert.Equal(3, restored.Details["attempt"].GetInt32());

        Assert.NotNull(restored.Results);
        Assert.Equal("https://example.test/boat/1", restored.Results!.Url);
        Assert.False(restored.Results.Success);
        Assert.Equal(403, restored.Results.StatusCode);
        Assert.Equal("{\"title\":\"x\"}", restored.Results.ExtractedContent);
        Assert.Equal(4, restored.Results.MediaCount);
        Assert.Equal(9, restored.Results.LinkCount);
        Assert.Equal(1.25, restored.Results.DurationSeconds);
    }

    /// <summary>
    /// A literal blob in the shape <c>scraper_service/streams/schemas.py</c>
    /// produces. Every snake_case key must land on the matching property.
    /// </summary>
    [Fact]
    public void StatusPayload_DeserializesTheLiteralPythonWireBlob()
    {
        const string json = """
        {
          "status": "completed",
          "scraper_configuration_id": 42,
          "session_id": "sess-9",
          "items_scraped": 7,
          "error_message": "boom",
          "stack_trace": "Traceback...",
          "error_code": 301,
          "details": {"phase": "extract"},
          "results": {
            "url": "https://example.test/x",
            "success": true,
            "status_code": 200,
            "extracted_content": "hello",
            "media_count": 2,
            "link_count": 5,
            "duration_seconds": 3.5
          }
        }
        """;

        var payload = JsonSerializer.Deserialize<StatusPayload>(json, JsonOpts)!;

        Assert.Equal("completed", payload.Status);
        Assert.Equal(42, payload.ScraperConfigurationId);
        Assert.Equal("sess-9", payload.SessionId);
        Assert.Equal(7, payload.ItemsScraped);
        Assert.Equal("boom", payload.ErrorMessage);
        Assert.Equal("Traceback...", payload.StackTrace);
        Assert.Equal((int)ScraperErrorCode.CloudflareBlock, payload.ErrorCode);
        Assert.Equal("extract", payload.Details["phase"].GetString());
        Assert.Equal(200, payload.Results!.StatusCode);
        Assert.Equal(2, payload.Results.MediaCount);
        Assert.Equal(5, payload.Results.LinkCount);
        Assert.Equal(3.5, payload.Results.DurationSeconds);
    }

    [Fact]
    public void StatusPayload_ToleratesUnknownForwardCompatibleKeys()
    {
        const string json = """
        {"status":"running","scraper_configuration_id":42,"items_scraped":3,"future_field":1}
        """;

        var payload = JsonSerializer.Deserialize<StatusPayload>(json, JsonOpts)!;

        Assert.Equal("running", payload.Status);
        Assert.Equal(42, payload.ScraperConfigurationId);
        Assert.Equal(3, payload.ItemsScraped);
    }

    [Fact]
    public void StatusPayload_MissingRequiredStatus_Throws()
    {
        const string json = """{"scraper_configuration_id":42}""";

        var ex = Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize<StatusPayload>(json, JsonOpts));

        Assert.Contains("Status", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StatusPayload_MissingRequiredScraperConfigurationId_Throws()
    {
        const string json = """{"status":"running"}""";

        Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize<StatusPayload>(json, JsonOpts));
    }

    [Fact]
    public void StatusPayload_OmittedOptionalFields_FallBackToDocumentedDefaults()
    {
        const string json = """{"status":"queued","scraper_configuration_id":1}""";

        var payload = JsonSerializer.Deserialize<StatusPayload>(json, JsonOpts)!;

        Assert.Null(payload.SessionId);
        Assert.Equal(0, payload.ItemsScraped);
        Assert.Null(payload.ErrorMessage);
        Assert.Null(payload.StackTrace);
        Assert.Null(payload.ErrorCode);
        Assert.Empty(payload.Details);
        Assert.Null(payload.Results);
    }

    // ------------------------------------------------------------------
    // ErrorPayload specifics
    // ------------------------------------------------------------------

    [Fact]
    public void ErrorPayload_ErrorTypeIsWrittenAsItsStringName()
    {
        var payload = new ErrorPayload
        {
            Message = "blocked",
            ErrorType = ScraperErrorType.ANTI_BOT,
            ErrorCode = (int)ScraperErrorCode.CloudflareBlock
        };

        var json = JsonSerializer.Serialize(payload, JsonOpts);
        using var doc = JsonDocument.Parse(json);

        Assert.Equal("ANTI_BOT", doc.RootElement.GetProperty("error_type").GetString());
        Assert.Equal(301, doc.RootElement.GetProperty("error_code").GetInt32());
    }

    [Fact]
    public void ErrorPayload_DeserializesPythonErrorTypeStrings()
    {
        const string json = """
        {"error_type":"ANTI_BOT","error_code":302,"message":"captcha","stack":"tb","retry_after":30,
         "url":"https://x.test","run_id":"r-1","scraper_id":4,"worker_id":"w-2",
         "ts_utc":"2026-08-22T10:30:00Z","details":{"k":"v"}}
        """;

        var payload = JsonSerializer.Deserialize<ErrorPayload>(json, JsonOpts)!;

        Assert.Equal(ScraperErrorType.ANTI_BOT, payload.ErrorType);
        Assert.Equal((int)ScraperErrorCode.CaptchaRequired, payload.ErrorCode);
        Assert.Equal("captcha", payload.Message);
        Assert.Equal("tb", payload.Stack);
        Assert.Equal(30, payload.RetryAfter);
        Assert.Equal("https://x.test", payload.Url);
        Assert.Equal("r-1", payload.RunId);
        Assert.Equal(4, payload.ScraperId);
        Assert.Equal("w-2", payload.WorkerId);
        Assert.Equal(new DateTime(2026, 8, 22, 10, 30, 0, DateTimeKind.Utc), payload.TsUtc!.Value.ToUniversalTime());
        Assert.Equal("v", payload.Details["k"].GetString());
    }

    [Fact]
    public void ErrorPayload_StackTraceAliasMirrorsStackAndIsNotSerialized()
    {
        var payload = new ErrorPayload { Message = "m", Stack = "the-trace" };

        Assert.Equal("the-trace", payload.StackTrace);

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(payload, JsonOpts));
        Assert.False(doc.RootElement.TryGetProperty("stackTrace", out _));
        Assert.False(doc.RootElement.TryGetProperty("stack_trace", out _));
        Assert.Equal("the-trace", doc.RootElement.GetProperty("stack").GetString());
    }

    [Fact]
    public void ScraperErrorType_HasExactlyTheCoarseClassificationsPythonDefines()
    {
        Assert.Equal(
            Sorted(new[] { "UNKNOWN", "HTTP", "TIMEOUT", "ANTI_BOT", "EXTRACTION", "VALIDATION" }),
            Sorted(Enum.GetNames<ScraperErrorType>()));

        // UNKNOWN must stay the default (value 0) — it is the fallback both sides use.
        Assert.Equal(ScraperErrorType.UNKNOWN, default(ScraperErrorType));
    }

    // ------------------------------------------------------------------
    // Payload family round-trips
    // ------------------------------------------------------------------

    [Fact]
    public void ProgressPayload_RoundTripsAllCounters()
    {
        var original = new ProgressPayload
        {
            Phase = "crawl",
            Subphase = "fetch",
            Percent = 42.5,
            Message = "working",
            ItemsFound = 1,
            ItemsProcessed = 2,
            ItemsAdded = 3,
            ItemsUpdated = 4,
            ItemsSkipped = 5,
            ItemsErrored = 6,
            UrlsVisited = 7,
            UrlsPending = 8,
            CurrentUrl = "https://example.test/p/2"
        };

        var restored = JsonSerializer.Deserialize<ProgressPayload>(
            JsonSerializer.Serialize(original, JsonOpts), JsonOpts)!;

        Assert.Equal("crawl", restored.Phase);
        Assert.Equal("fetch", restored.Subphase);
        Assert.Equal(42.5, restored.Percent);
        Assert.Equal("working", restored.Message);
        Assert.Equal(1, restored.ItemsFound);
        Assert.Equal(2, restored.ItemsProcessed);
        Assert.Equal(3, restored.ItemsAdded);
        Assert.Equal(4, restored.ItemsUpdated);
        Assert.Equal(5, restored.ItemsSkipped);
        Assert.Equal(6, restored.ItemsErrored);
        Assert.Equal(7, restored.UrlsVisited);
        Assert.Equal(8, restored.UrlsPending);
        Assert.Equal("https://example.test/p/2", restored.CurrentUrl);
        Assert.Empty(restored.Metadata);
    }

    [Fact]
    public void ListingsPayload_RoundTripsNestedExtractedListings()
    {
        const string json = """
        {
          "listings": [{
            "url": "https://example.test/b/1",
            "title": "Beneteau 40",
            "price": 129000.5,
            "currency": "USD",
            "year": 2015,
            "make": "Beneteau",
            "model": "Oceanis 40",
            "length_ft": 40.5,
            "location": "Newport, RI",
            "description": "clean",
            "image_urls": ["https://example.test/i/1.jpg"],
            "raw_fields": {"hull": "GRP"}
          }],
          "count": 1,
          "dom_capture": {"capture_id": "c-1"},
          "metadata": {"source": "listing_page"}
        }
        """;

        var payload = JsonSerializer.Deserialize<ListingsPayload>(json, JsonOpts)!;

        Assert.Equal(1, payload.Count);
        var listing = Assert.Single(payload.Listings);
        Assert.Equal("https://example.test/b/1", listing.Url);
        Assert.Equal("Beneteau 40", listing.Title);
        Assert.Equal(129000.5, listing.Price);
        Assert.Equal("USD", listing.Currency);
        Assert.Equal(2015, listing.Year);
        Assert.Equal("Beneteau", listing.Make);
        Assert.Equal("Oceanis 40", listing.Model);
        Assert.Equal(40.5, listing.LengthFt);
        Assert.Equal("Newport, RI", listing.Location);
        Assert.Equal("clean", listing.Description);
        Assert.Equal(new[] { "https://example.test/i/1.jpg" }, listing.ImageUrls.ToArray());
        Assert.Equal("GRP", listing.RawFields["hull"].GetString());
        Assert.Equal("c-1", payload.DomCapture!["capture_id"].GetString());
        Assert.Equal("listing_page", payload.Metadata["source"].GetString());
    }

    [Fact]
    public void WorkerFailedPayload_RoundTripsFromPythonJson()
    {
        const string json = """
        {"worker_id":"w-1","scraper_id":9,"error_message":"crashed","error_code":501,"stack_trace":"tb"}
        """;

        var payload = JsonSerializer.Deserialize<WorkerFailedPayload>(json, JsonOpts)!;

        Assert.Equal("w-1", payload.WorkerId);
        Assert.Equal(9, payload.ScraperId);
        Assert.Equal("crashed", payload.ErrorMessage);
        Assert.Equal((int)ScraperErrorCode.BrowserCrash, payload.ErrorCode);
        Assert.Equal("tb", payload.StackTrace);
    }

    [Fact]
    public void HeartbeatPayload_RoundTripsFromPythonJson()
    {
        var payload = JsonSerializer.Deserialize<HeartbeatPayload>(
            """{"scraper_id":3,"status":"alive","item_count":11}""", JsonOpts)!;

        Assert.Equal(3, payload.ScraperId);
        Assert.Equal("alive", payload.Status);
        Assert.Equal(11, payload.ItemCount);
    }

    [Fact]
    public void LearningRuleProposedPayload_RoundTripsDecimalScoresFromPythonJson()
    {
        const string json = """
        {"scraper_id":5,"domain":"yachtworld.com","field_name":"price","rule_name":"strip-currency",
         "rule_description":"d","rule_type":"normalization","rule_category":"extraction",
         "source_rule_id":"py-1","conditions":{"a":1},"actions":{"b":2},"priority":7,
         "confidence_score":0.82,"impact_score":0.41,"metadata":{"c":3}}
        """;

        var payload = JsonSerializer.Deserialize<LearningRuleProposedPayload>(json, JsonOpts)!;

        Assert.Equal(5, payload.ScraperId);
        Assert.Equal("yachtworld.com", payload.Domain);
        Assert.Equal("price", payload.FieldName);
        Assert.Equal("strip-currency", payload.RuleName);
        Assert.Equal("normalization", payload.RuleType);
        Assert.Equal("extraction", payload.RuleCategory);
        Assert.Equal("py-1", payload.SourceRuleId);
        Assert.Equal(7, payload.Priority);
        Assert.Equal(0.82m, payload.ConfidenceScore);
        Assert.Equal(0.41m, payload.ImpactScore);
        Assert.Equal(1, payload.Conditions!.Value.GetProperty("a").GetInt32());
        Assert.Equal(2, payload.Actions!.Value.GetProperty("b").GetInt32());
        Assert.Equal(3, payload.Metadata!.Value.GetProperty("c").GetInt32());
    }

    [Fact]
    public void LearningRuleKinds_MatchThePythonDispatchTags()
    {
        Assert.Equal("rule_proposed", LearningRuleKinds.RuleProposed);
        Assert.Equal("rule_applied", LearningRuleKinds.RuleApplied);
        Assert.Equal("rule_deactivated", LearningRuleKinds.RuleDeactivated);
        Assert.Equal("rule_metric_updated", LearningRuleKinds.RuleMetricUpdated);
    }

    // ------------------------------------------------------------------
    // ScraperErrorCode parity
    // ------------------------------------------------------------------

    [Fact]
    public void ScraperErrorCode_MatchesTheGoldenNumbering()
    {
        var actual = Enum.GetValues<ScraperErrorCode>()
            .ToDictionary(v => v.ToString(), v => (int)v, StringComparer.Ordinal);

        Assert.Equal(Sorted(GoldenErrorCodes.Keys), Sorted(actual.Keys));
        foreach (var (name, value) in GoldenErrorCodes)
        {
            Assert.Equal(value, actual[name]);
        }
    }

    [Fact]
    public void ScraperErrorCode_MatchesThePythonIntEnum()
    {
        var python = ParsePythonIntEnum(
            Path.Combine(RepoRoot(), "scraper_service", "streams", "stream_constants.py"),
            "ScraperErrorCode");

        var dotnet = Enum.GetValues<ScraperErrorCode>()
            .ToDictionary(v => v.ToString(), v => (int)v, StringComparer.Ordinal);

        Assert.Equal(Sorted(dotnet.Keys), Sorted(python.Keys));
        foreach (var (name, value) in dotnet)
        {
            Assert.True(python[name] == value,
                $"ScraperErrorCode.{name} is {value} in .NET but {python[name]} in stream_constants.py");
        }
    }

    // ------------------------------------------------------------------
    // Cross-language field parity against schemas.py
    // ------------------------------------------------------------------

    [Fact]
    public void EveryStreamDto_HasFieldParityWithThePydanticModel()
    {
        var pythonModels = ParsePydanticModels(
            Path.Combine(RepoRoot(), "scraper_service", "streams", "schemas.py"));

        var mismatches = new List<string>();

        foreach (var type in PayloadTypes())
        {
            var name = type.Name.Split('`')[0];

            if (!pythonModels.TryGetValue(name, out var pythonFields))
            {
                mismatches.Add($"{name}: no matching BaseModel in scraper_service/streams/schemas.py");
                continue;
            }

            var csharpKeys = WireKeys(type);
            var pythonKeys = Sorted(pythonFields);

            if (!csharpKeys.SequenceEqual(pythonKeys, StringComparer.Ordinal))
            {
                mismatches.Add(
                    $"{name}: C# [{string.Join(", ", csharpKeys)}] vs Python [{string.Join(", ", pythonKeys)}]");
            }
        }

        Assert.Equal(Array.Empty<string>(), mismatches.ToArray());
    }

    // ------------------------------------------------------------------
    // Python source parsing helpers
    // ------------------------------------------------------------------

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "SailNexus.csproj")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? Directory.GetCurrentDirectory();
    }

    private static readonly Regex PydanticClass =
        new(@"^class (\w+)\(BaseModel(?:, Generic\[[^\]]+\])?\):", RegexOptions.Compiled);

    private static readonly Regex PydanticField =
        new(@"^    ([a-z_][A-Za-z0-9_]*)\s*:", RegexOptions.Compiled);

    /// <summary>
    /// Extract <c>class Name(BaseModel)</c> -> declared field names from a
    /// Pydantic module, stopping each class at its <c>model_config</c> line.
    /// </summary>
    private static Dictionary<string, List<string>> ParsePydanticModels(string path)
    {
        Assert.True(File.Exists(path), $"Pydantic schema source not found at {path}");

        var models = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        string? current = null;
        var inDocstring = false;

        foreach (var raw in File.ReadAllLines(path))
        {
            var quoteCount = Regex.Matches(raw, "\"\"\"").Count;

            if (inDocstring)
            {
                if (quoteCount % 2 == 1) inDocstring = false;
                continue;
            }

            if (quoteCount % 2 == 1)
            {
                inDocstring = true;
                continue;
            }

            var classMatch = PydanticClass.Match(raw);
            if (classMatch.Success)
            {
                current = classMatch.Groups[1].Value;
                models[current] = new List<string>();
                continue;
            }

            if (current is null) continue;

            if (raw.Length > 0 && !char.IsWhiteSpace(raw[0]))
            {
                current = null;
                continue;
            }

            if (raw.TrimStart().StartsWith("model_config", StringComparison.Ordinal))
            {
                current = null;
                continue;
            }

            var fieldMatch = PydanticField.Match(raw);
            if (fieldMatch.Success)
            {
                models[current].Add(fieldMatch.Groups[1].Value);
            }
        }

        return models;
    }

    private static Dictionary<string, int> ParsePythonIntEnum(string path, string enumName)
    {
        Assert.True(File.Exists(path), $"Python enum source not found at {path}");

        var values = new Dictionary<string, int>(StringComparer.Ordinal);
        var inEnum = false;
        var memberRegex = new Regex(@"^    ([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(\d+)\s*$");

        foreach (var raw in File.ReadAllLines(path))
        {
            if (raw.StartsWith($"class {enumName}(", StringComparison.Ordinal))
            {
                inEnum = true;
                continue;
            }

            if (!inEnum) continue;

            if (raw.Length > 0 && !char.IsWhiteSpace(raw[0])) break;

            var match = memberRegex.Match(raw);
            if (match.Success)
            {
                values[match.Groups[1].Value] = int.Parse(match.Groups[2].Value);
            }
        }

        Assert.NotEmpty(values);
        return values;
    }
}
