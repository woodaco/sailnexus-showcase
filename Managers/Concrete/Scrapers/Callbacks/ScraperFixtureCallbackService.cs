using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.DTOs.Semantic;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Extraction;

namespace SailNexus.Managers.Concrete.Scrapers.Callbacks;

/// <summary>
/// Stream-envelope fixture, capture, worker-failure, and classified-error
/// callback impl.
///
/// Carved out of the old <c>ScraperCallbackManager.Fixtures</c> partial
/// (T-0688 Wave E). The DOM-replay parent-resolution fallback (parses
/// CaptureId as DB id first, then GetMostRecentBySourceUrlAsync), the
/// pipeline-capture metadata extraction, the BoatSeeder fan-out on
/// fixture completion, the seed-item type-switch (listing / model / spec),
/// and the RecordError → UpdateStatus("failed") delegate path are
/// preserved byte-for-byte from the pre-split impl.
///
/// Cross-narrow dep:
///   * <see cref="IScraperStatusCallbackService.UpdateStatusAsync"/> —
///     RecordErrorAsync funnels every error envelope into the normal
///     status-update Failed code path so SignalR + run-state mutations
///     behave identically whether the failure arrived on
///     scraper:errors or scraper:status with status="failed".
/// </summary>
public sealed class ScraperFixtureCallbackService : IScraperFixtureCallbackService
{
    private readonly IExtractionPipelineCaptureService _extractionCaptureService;
    private readonly IExtractionPipelineCaptureRepository _extractionCaptureRepo;
    private readonly IDomReplayCaptureService _domReplayService;
    private readonly BoatSeeder _boatSeeder;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly IScraperStatusCallbackService _statusService;
    private readonly ILogger<ScraperFixtureCallbackService> _logger;

    public ScraperFixtureCallbackService(
        IExtractionPipelineCaptureService extractionCaptureService,
        IExtractionPipelineCaptureRepository extractionCaptureRepo,
        IDomReplayCaptureService domReplayService,
        BoatSeeder boatSeeder,
        IHubContext<ScraperHub> hubContext,
        IScraperStatusCallbackService statusService,
        ILogger<ScraperFixtureCallbackService> logger)
    {
        _extractionCaptureService = extractionCaptureService;
        _extractionCaptureRepo = extractionCaptureRepo;
        _domReplayService = domReplayService;
        _boatSeeder = boatSeeder;
        _hubContext = hubContext;
        _statusService = statusService;
        _logger = logger;
    }

    public async Task<DomCaptureProcessingResult> ProcessDomCaptureAsync(int runId, DomCapturePayload payload)
    {
        var kind = TryGetMetadataString(payload.Metadata, "kind") ?? "dom";

        _logger.LogInformation(
            "DOM capture received. RunId={RunId}, ScraperId={ScraperId}, Url={Url}, CaptureId={CaptureId}, Kind={Kind}, HasHtml={HasHtml}, HasScreenshot={HasScreenshot}",
            runId, payload.ScraperId, payload.Url, payload.CaptureId, kind,
            !string.IsNullOrEmpty(payload.FullHtmlBase64), !string.IsNullOrEmpty(payload.ScreenshotBase64));

        // DOM-only captures (kind="dom") used to fall through to /api/extraction-captures/dom-replay
        // — but Python no longer makes that HTTP call, so they were silently dropped.
        // We now persist DOM replays directly through the same stream consumer
        // (sequencing is naturally OK: the pipeline_capture envelope is published
        // first and processed in-order, so the FK target exists by the time the
        // DOM envelope arrives).
        if (string.Equals(kind, "dom", StringComparison.OrdinalIgnoreCase))
        {
            return await ProcessDomReplayCaptureAsync(payload);
        }

        if (!string.Equals(kind, "pipeline", StringComparison.OrdinalIgnoreCase))
        {
            return new DomCaptureProcessingResult
            {
                Success = true,
                CaptureId = payload.CaptureId,
                Message = $"DOM capture logged (kind={kind}; pipeline persistence not applicable)"
            };
        }

        try
        {
            var request = new CreateExtractionPipelineCaptureRequest
            {
                ScraperRunId = runId > 0 ? runId : null,
                ScraperConfigurationId = payload.ScraperId > 0 ? payload.ScraperId : null,
                SourceUrl = payload.Url,
                ExtractionSuccess = TryGetMetadataBool(payload.Metadata, "extraction_success") ?? false,
                FinalStage = TryGetMetadataString(payload.Metadata, "final_stage") ?? "unknown",
                TotalDurationMs = TryGetMetadataDouble(payload.Metadata, "total_duration_ms") ?? 0d,
                OverallError = TryGetMetadataString(payload.Metadata, "overall_error"),
                QualityScore = TryGetMetadataDouble(payload.Metadata, "quality_score") ?? 0d,
                QualityLevel = TryGetMetadataString(payload.Metadata, "quality_level") ?? "UNKNOWN",
                ExtractedData = TryDeserializeMetadata<Dictionary<string, object>>(payload.Metadata, "extracted_data"),
                Steps = TryDeserializeMetadata<List<CreateExtractionPipelineStepRequest>>(payload.Metadata, "steps")
                        ?? new List<CreateExtractionPipelineStepRequest>(),
                AppliedLearningRules = TryDeserializeMetadata<List<AppliedLearningRuleDto>>(payload.Metadata, "applied_learning_rules"),
                FrontierScore = TryGetMetadataDouble(payload.Metadata, "frontier_score"),
                FrontierCategory = TryGetMetadataString(payload.Metadata, "frontier_category"),
                FrontierScoreTier = TryGetMetadataString(payload.Metadata, "frontier_score_tier"),
                FrontierTemplateHash = TryGetMetadataString(payload.Metadata, "frontier_template_hash"),
            };

            var capture = await _extractionCaptureService.CreateFromRequestAsync(request);
            if (capture is null)
            {
                _logger.LogWarning("Pipeline capture persistence returned null for Url={Url}", payload.Url);
                return new DomCaptureProcessingResult
                {
                    Success = false,
                    CaptureId = payload.CaptureId,
                    Message = "CreateFromRequestAsync returned null"
                };
            }

            try
            {
                await _hubContext.Clients.Group("Admins").SendAsync(
                    SignalRMethods.Scraper.ExtractionCaptureCreated,
                    new
                    {
                        captureId = capture.Id,
                        scraperRunId = capture.ScraperRunId,
                        sourceUrl = capture.SourceUrl,
                        success = capture.ExtractionSuccess,
                        qualityScore = capture.QualityScore,
                    });
            }
            catch (Exception broadcastExc)
            {
                _logger.LogWarning(broadcastExc, "Failed to broadcast ExtractionCaptureCreated for capture {CaptureId}", capture.Id);
            }

            return new DomCaptureProcessingResult
            {
                Success = true,
                CaptureId = capture.Id.ToString(),
                Message = $"Pipeline capture persisted (id={capture.Id})"
            };
        }
        catch (Exception exc)
        {
            _logger.LogError(exc, "Failed to persist pipeline capture for Url={Url}", payload.Url);
            return new DomCaptureProcessingResult
            {
                Success = false,
                CaptureId = payload.CaptureId,
                Message = $"Persistence failed: {exc.Message}"
            };
        }
    }

    private async Task<DomCaptureProcessingResult> ProcessDomReplayCaptureAsync(DomCapturePayload payload)
    {
        // Resolving the parent ExtractionPipelineCapture:
        //   • Best case: payload.CaptureId parses as the .NET row id — direct FK.
        //   • Fallback: pipeline-capture publish only returns a Redis stream id
        //     (not a DB id), so Python forwards that string here. The pipeline
        //     capture envelope arrived just before us on the same stream, so
        //     a recent capture for this SourceUrl is the right target.
        var extractionCaptureId = 0;
        if (int.TryParse(payload.CaptureId, out var parsedId) && parsedId > 0)
        {
            extractionCaptureId = parsedId;
        }
        else if (!string.IsNullOrWhiteSpace(payload.Url))
        {
            var recent = await _extractionCaptureRepo.GetMostRecentBySourceUrlAsync(payload.Url);
            if (recent != null)
            {
                extractionCaptureId = recent.Id;
            }
        }

        if (extractionCaptureId <= 0)
        {
            _logger.LogWarning(
                "DOM replay capture has no resolvable pipeline-capture parent (raw='{Raw}', url='{Url}') — dropping",
                payload.CaptureId, payload.Url);
            return new DomCaptureProcessingResult
            {
                Success = false,
                CaptureId = payload.CaptureId,
                Message = "DOM replay missing parent ExtractionCaptureId"
            };
        }

        if (string.IsNullOrWhiteSpace(payload.FullHtmlBase64))
        {
            _logger.LogWarning(
                "DOM replay capture for extraction capture {CaptureId} has no FullHtmlBase64 — dropping",
                extractionCaptureId);
            return new DomCaptureProcessingResult
            {
                Success = false,
                CaptureId = payload.CaptureId,
                Message = "DOM replay missing FullHtmlBase64"
            };
        }

        var capturedAt = TryGetMetadataString(payload.Metadata, "captured_at");
        DateTime? capturedAtParsed = null;
        if (DateTime.TryParse(capturedAt, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind, out var capturedDt))
        {
            capturedAtParsed = capturedDt;
        }

        var extractedElements =
            TryDeserializeMetadata<List<CreateExtractedElementRequest>>(payload.Metadata, "extracted_elements");

        var request = new CreateDomReplayCaptureRequest
        {
            ExtractionCaptureId = extractionCaptureId,
            FullHtmlBase64 = payload.FullHtmlBase64!,
            ScreenshotBase64 = payload.ScreenshotBase64,
            ThumbnailBase64 = TryGetMetadataString(payload.Metadata, "thumbnail_base64"),
            ComputedStylesBase64 = TryGetMetadataString(payload.Metadata, "computed_styles_base64"),
            ScrollPositionJson = TryGetMetadataString(payload.Metadata, "scroll_position_json"),
            CompressionType = TryGetMetadataString(payload.Metadata, "compression_type") ?? "gzip",
            OriginalSize = (long?)TryGetMetadataDouble(payload.Metadata, "original_size") ?? 0,
            CompressedSize = (long?)TryGetMetadataDouble(payload.Metadata, "compressed_size") ?? 0,
            PageTitle = TryGetMetadataString(payload.Metadata, "page_title"),
            UserAgent = TryGetMetadataString(payload.Metadata, "user_agent"),
            CapturedAt = capturedAtParsed,
            ViewportWidth = (int?)TryGetMetadataDouble(payload.Metadata, "viewport_width") ?? 1920,
            ViewportHeight = (int?)TryGetMetadataDouble(payload.Metadata, "viewport_height") ?? 1080,
            ExtractedElements = extractedElements,
        };

        try
        {
            var dto = await _domReplayService.CreateAsync(request);
            _logger.LogInformation(
                "Persisted DOM replay (id={DomId}) for extraction capture {CaptureId} url={Url}",
                dto.Id, extractionCaptureId, payload.Url);
            return new DomCaptureProcessingResult
            {
                Success = true,
                CaptureId = dto.Id.ToString(),
                Message = $"DOM replay persisted (id={dto.Id})"
            };
        }
        catch (Exception exc)
        {
            _logger.LogError(exc,
                "Failed to persist DOM replay for extraction capture {CaptureId}", extractionCaptureId);
            return new DomCaptureProcessingResult
            {
                Success = false,
                CaptureId = payload.CaptureId,
                Message = $"DOM replay persistence failed: {exc.Message}"
            };
        }
    }

    public async Task<FixturePipelineProcessingResult> ProcessFixturePipelineAsync(FixturePipelinePayload payload)
    {
        _logger.LogInformation(
            "Fixture pipeline completed. PipelineId={PipelineId}, ScraperId={ScraperId}, Status={Status}",
            payload.PipelineId, payload.ScraperId, payload.Status);

        try
        {
            await _hubContext.Clients.All.SendAsync(
                SignalRMethods.Scraper.FixturePipelineCompleted,
                new
                {
                    pipelineId = payload.PipelineId,
                    scraperId = payload.ScraperId,
                    status = payload.Status,
                    results = payload.Results,
                    metadata = payload.Metadata
                });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to broadcast FixturePipelineCompleted for pipeline {PipelineId}", payload.PipelineId);
        }

        // When the Python pipeline finishes a successful run it has written
        // extracted_listings.json into its own container volume. Without this
        // step that file just sits there until the next backend restart —
        // BoatListings never picks up the new data. Fan out to BoatSeeder so
        // the listings flow into the DB and downstream subsystems (Market Map,
        // semantic indexing) see them immediately.
        if (string.Equals(payload.Status, "completed", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                _logger.LogInformation(
                    "Fixture pipeline {PipelineId} completed — running BoatSeeder to import extracted listings",
                    payload.PipelineId);
                await _boatSeeder.SeedBoatsAsync();
            }
            catch (Exception seedEx)
            {
                _logger.LogError(seedEx,
                    "BoatSeeder failed after fixture pipeline completion (pipeline={PipelineId})",
                    payload.PipelineId);
            }
        }

        return new FixturePipelineProcessingResult
        {
            Success = true,
            PipelineId = payload.PipelineId,
            Message = "Fixture pipeline processed"
        };
    }

    public async Task<FixtureSeedItemProcessingResult> ProcessFixtureSeedItemAsync(FixtureSeedItemPayload payload)
    {
        // Python wraps the seed body as { "item_type": "listing"|"model", "data": {...} }
        // (see scraper_service/integrations/callback_publisher.py::report_fixture_seed_item).
        var itemType = TryGetMetadataString(payload.ItemData, "item_type")?.ToLowerInvariant() ?? "";
        if (!payload.ItemData.TryGetValue("data", out var dataElement)
            || dataElement.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            _logger.LogWarning("Fixture seed item {SeedId} missing 'data' field — dropping", payload.SeedId);
            return new FixtureSeedItemProcessingResult
            {
                Success = false,
                SeedId = payload.SeedId,
                Message = "Missing 'data' field in seed payload"
            };
        }

        _logger.LogInformation(
            "Fixture seed item received. SeedId={SeedId}, ItemType={ItemType}",
            payload.SeedId, itemType);

        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
        };

        try
        {
            int? insertedId = null;
            string entityKind;

            switch (itemType)
            {
                case "listing":
                {
                    var extracted = dataElement.Deserialize<BoatSeeder.ExtractedListing>(jsonOptions);
                    if (extracted is null)
                    {
                        return new FixtureSeedItemProcessingResult
                        {
                            Success = false,
                            SeedId = payload.SeedId,
                            Message = "Listing payload deserialized to null"
                        };
                    }
                    insertedId = await _boatSeeder.SeedSingleListingAsync(extracted);
                    entityKind = "listing";
                    break;
                }
                case "model":
                case "spec":
                {
                    var extracted = dataElement.Deserialize<BoatSeeder.ExtractedBoatModel>(jsonOptions);
                    if (extracted is null)
                    {
                        return new FixtureSeedItemProcessingResult
                        {
                            Success = false,
                            SeedId = payload.SeedId,
                            Message = "Model payload deserialized to null"
                        };
                    }
                    insertedId = await _boatSeeder.SeedSingleBoatModelAsync(extracted);
                    entityKind = "model";
                    break;
                }
                default:
                    _logger.LogWarning("Unknown fixture seed item_type='{Type}' — dropping {SeedId}",
                        itemType, payload.SeedId);
                    return new FixtureSeedItemProcessingResult
                    {
                        Success = false,
                        SeedId = payload.SeedId,
                        Message = $"Unknown item_type '{itemType}'"
                    };
            }

            try
            {
                await _hubContext.Clients.All.SendAsync(
                    SignalRMethods.Scraper.FixturePipelineCompleted,
                    new
                    {
                        seedId = payload.SeedId,
                        itemType = entityKind,
                        entityId = insertedId,
                        seeded = insertedId.HasValue,
                    });
            }
            catch (Exception broadcastExc)
            {
                _logger.LogWarning(broadcastExc, "Failed to broadcast seed item {SeedId}", payload.SeedId);
            }

            return new FixtureSeedItemProcessingResult
            {
                Success = true,
                SeedId = payload.SeedId,
                Message = insertedId.HasValue
                    ? $"Seeded {entityKind} (id={insertedId.Value})"
                    : $"Seed {entityKind} skipped (duplicate or invalid)"
            };
        }
        catch (Exception exc)
        {
            _logger.LogError(exc, "Failed to seed fixture item {SeedId} (type={Type})",
                payload.SeedId, itemType);
            return new FixtureSeedItemProcessingResult
            {
                Success = false,
                SeedId = payload.SeedId,
                Message = $"Seed failed: {exc.Message}"
            };
        }
    }

    public async Task<WorkerFailedProcessingResult> ProcessWorkerFailedAsync(WorkerFailedPayload payload)
    {
        _logger.LogWarning(
            "Worker failed. WorkerId={WorkerId}, ScraperId={ScraperId}, ErrorCode={ErrorCode}, Message={Message}",
            payload.WorkerId, payload.ScraperId, payload.ErrorCode, payload.ErrorMessage);

        try
        {
            await _hubContext.Clients.All.SendAsync(
                SignalRMethods.Scraper.ScraperStuckAlert,
                new
                {
                    workerId = payload.WorkerId,
                    scraperId = payload.ScraperId,
                    errorCode = payload.ErrorCode,
                    errorMessage = payload.ErrorMessage,
                    stackTrace = payload.StackTrace
                });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to broadcast worker failure for {WorkerId}", payload.WorkerId);
        }

        return new WorkerFailedProcessingResult
        {
            Success = true,
            WorkerId = payload.WorkerId,
            Message = "Worker failure recorded"
        };
    }

    public async Task<ErrorProcessingResult> RecordErrorAsync(int runId, int? scraperId, ErrorPayload payload)
    {
        ScraperErrorCode errorCode = ScraperErrorCode.Unknown;
        if (Enum.IsDefined(typeof(ScraperErrorCode), payload.ErrorCode))
        {
            errorCode = (ScraperErrorCode)payload.ErrorCode;
        }

        _logger.LogError(
            "Scraper error stream payload. RunId={RunId}, ScraperId={ScraperId}, ErrorCode={ErrorCode}, Message={Message}, StackTrace={StackTrace}",
            runId, scraperId, errorCode, payload.Message, payload.StackTrace);

        var statusRequest = new PythonScraperStatusUpdate
        {
            RunId = runId,
            ScraperConfigurationId = scraperId ?? 0,
            Status = "failed",
            ErrorMessage = $"[{errorCode}] {payload.Message}",
            StackTrace = payload.StackTrace
        };

        var result = await _statusService.UpdateStatusAsync(statusRequest);

        return new ErrorProcessingResult
        {
            Success = result.Success || result.Duplicate,
            RunId = runId,
            ScraperId = scraperId,
            Message = result.Message
        };
    }

    // ------------------------------------------------------------------
    // Metadata helpers (moved verbatim from old Fixtures partial — local
    // to this impl since no other narrow service consumes them).
    // ------------------------------------------------------------------

    private static string? TryGetMetadataString(IReadOnlyDictionary<string, JsonElement> metadata, string key)
    {
        if (!metadata.TryGetValue(key, out var el)) return null;
        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => el.ToString(),
        };
    }

    private static double? TryGetMetadataDouble(IReadOnlyDictionary<string, JsonElement> metadata, string key)
    {
        if (!metadata.TryGetValue(key, out var el)) return null;
        return el.ValueKind switch
        {
            JsonValueKind.Number => el.TryGetDouble(out var d) ? d : null,
            JsonValueKind.String when double.TryParse(el.GetString(), System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var d) => d,
            _ => null,
        };
    }

    private static bool? TryGetMetadataBool(IReadOnlyDictionary<string, JsonElement> metadata, string key)
    {
        if (!metadata.TryGetValue(key, out var el)) return null;
        return el.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        };
    }

    private static T? TryDeserializeMetadata<T>(IReadOnlyDictionary<string, JsonElement> metadata, string key) where T : class
    {
        if (!metadata.TryGetValue(key, out var el)) return null;
        if (el.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        try
        {
            return el.Deserialize<T>(new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
            });
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
