using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.Engines.Abstract;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Catalog;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.DomainEvents;
using SailNexus.Services.Extraction;
using System.Diagnostics;
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// Extraction pipeline orchestration: Crawl4AI result + raw LLM + DOM-capture
/// processing paths. All paths converge on the same moderation flow (capture →
/// review). Carved from PythonScraperManager.Extraction.cs (T-0688 sub-slice 3).
/// </summary>
public sealed class ScraperExtractionManager : IScraperExtractionManager
{
    private readonly IScraperConfigurationRepository _scraperRepo;
    private readonly IScraperRunRepository _runRepo;
    private readonly IListingRepository _listingRepo;
    private readonly IPriceHistoryRepository _priceHistoryRepo;
    private readonly IScraperDataEngine _scraperDataEngine;
    private readonly IExtractionPipelineCaptureService _extractionCaptureService;
    private readonly IExtractionReviewWriter _extractionReviewWriter;
    private readonly IDomReplayCaptureService _domReplayCaptureService;
    private readonly ICatalogDomainEventPublisher _domainEvents;
    private readonly IOutboxNotifier _outboxNotifier;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly DryRunPreviewStore _dryRunPreviews;
    private readonly ILogger<ScraperExtractionManager> _logger;

    public ScraperExtractionManager(
        IScraperConfigurationRepository scraperRepo,
        IScraperRunRepository runRepo,
        IListingRepository listingRepo,
        IPriceHistoryRepository priceHistoryRepo,
        IScraperDataEngine scraperDataEngine,
        IExtractionPipelineCaptureService extractionCaptureService,
        IExtractionReviewWriter extractionReviewWriter,
        IDomReplayCaptureService domReplayCaptureService,
        ICatalogDomainEventPublisher domainEvents,
        IOutboxNotifier outboxNotifier,
        IHubContext<ScraperHub> hubContext,
        DryRunPreviewStore dryRunPreviews,
        ILogger<ScraperExtractionManager> logger)
    {
        _scraperRepo = scraperRepo ?? throw new ArgumentNullException(nameof(scraperRepo));
        _runRepo = runRepo ?? throw new ArgumentNullException(nameof(runRepo));
        _listingRepo = listingRepo ?? throw new ArgumentNullException(nameof(listingRepo));
        _priceHistoryRepo = priceHistoryRepo ?? throw new ArgumentNullException(nameof(priceHistoryRepo));
        _scraperDataEngine = scraperDataEngine ?? throw new ArgumentNullException(nameof(scraperDataEngine));
        _extractionCaptureService = extractionCaptureService ?? throw new ArgumentNullException(nameof(extractionCaptureService));
        _extractionReviewWriter = extractionReviewWriter ?? throw new ArgumentNullException(nameof(extractionReviewWriter));
        _domReplayCaptureService = domReplayCaptureService ?? throw new ArgumentNullException(nameof(domReplayCaptureService));
        _domainEvents = domainEvents ?? throw new ArgumentNullException(nameof(domainEvents));
        _outboxNotifier = outboxNotifier ?? throw new ArgumentNullException(nameof(outboxNotifier));
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _dryRunPreviews = dryRunPreviews ?? throw new ArgumentNullException(nameof(dryRunPreviews));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ScraperDataProcessingResult> ProcessCrawlResultAsync(CrawlResultDto crawlResult, int runId, CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var result = new ScraperDataProcessingResult();

        try
        {
            _logger.LogInformation("Processing comprehensive Crawl4AI result for run {RunId} from {Url}", runId, crawlResult.Url);
            _logger.LogInformation("  Success: {Success}", crawlResult.Success);
            _logger.LogInformation("  Media Images: {Images}", crawlResult.Media?.TryGetValue("images", out var images) == true ? images.Count : 0);
            var totalLinks = 0;
            if (crawlResult.Links != null)
            {
                totalLinks = crawlResult.Links.Values.Sum(linkList => linkList.Count);
            }
            _logger.LogInformation("  Links Total: {Links}", totalLinks);

            // STEP 1: Use PURE engine to extract data (no I/O)
            var extractionResult = _scraperDataEngine.ExtractListingsFromCrawlResult(crawlResult);

            if (!extractionResult.Success || !extractionResult.ListingsData.Any())
            {
                result.Success = false;
                result.Errors = extractionResult.Errors;
                result.Warnings = extractionResult.Warnings;
                result.RawDataSample = extractionResult.RawDataSample;
                return result;
            }

            // STEP 2: Process listings with I/O (handled here in manager)
            var stats = await ProcessAndSaveListingsAsync(
                extractionResult.ListingsData,
                crawlResult.Url,
                extractionResult.MediaData,
                extractionResult.LinksData,
                runId);

            result.Success = true;
            result.ProcessedCount = stats.TotalProcessed;
            result.NewListings = stats.NewListings;
            result.UpdatedListings = stats.UpdatedListings;
            result.PendingReviews = stats.PendingReviews;
            result.ErroredListings = stats.Errors;
            result.Errors = stats.ErrorMessages;
            result.Warnings = extractionResult.Warnings;
            result.RawDataSample = extractionResult.RawDataSample;

            // STEP 3: Update the run status
            var run = await _runRepo.GetByIdAsync(runId);
            if (run != null)
            {
                run.Status = result.Success ? ScraperRunStatus.Completed : ScraperRunStatus.Failed;
                run.ItemsAdded = result.NewListings;
                run.ItemsUpdated = result.UpdatedListings;
                run.ItemsErrored = result.ErroredListings;
                run.ItemsProcessed = result.ProcessedCount;

                if (result.Success)
                {
                    run.EndTime = DateTime.UtcNow;
                }

                await _runRepo.UpdateAsync(run);
                _logger.LogInformation("Updated run {RunId} with comprehensive processing results: {NewListings} new, {UpdatedListings} updated, {ErroredListings} errors",
                    runId, result.NewListings, result.UpdatedListings, result.ErroredListings);
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in ProcessCrawlResultAsync for run {RunId}", runId);
            return new ScraperDataProcessingResult
            {
                Success = false,
                ProcessedCount = 0,
                Errors = new List<string> { ex.Message }
            };
        }
    }

    public async Task<ScraperDataProcessingResult> ProcessScrapedContentAsync(string rawLlmOutput, string sourceUrl, int runId, CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var result = new ScraperDataProcessingResult();

        try
        {
            _logger.LogInformation("Processing raw LLM content (fallback mode) for run {RunId}, content length: {Length}", runId, rawLlmOutput?.Length ?? 0);

            var listingsData = _scraperDataEngine.ExtractListingsFromRawLlmOutput(rawLlmOutput ?? "");

            if (!listingsData.Any())
            {
                result.Success = false;
                result.Errors = new List<string> { "No valid listings found in raw LLM output" };
                return result;
            }

            var stats = await ProcessAndSaveListingsAsync(listingsData, sourceUrl, null, null, runId);

            result.Success = true;
            result.ProcessedCount = stats.TotalProcessed;
            result.NewListings = stats.NewListings;
            result.UpdatedListings = stats.UpdatedListings;
            result.PendingReviews = stats.PendingReviews;
            result.ErroredListings = stats.Errors;
            result.Errors = stats.ErrorMessages;

            var run = await _runRepo.GetByIdAsync(runId);
            if (run != null)
            {
                run.ItemsAdded = result.NewListings;
                run.ItemsUpdated = result.UpdatedListings;
                run.ItemsErrored = result.ErroredListings;
                run.ItemsProcessed = result.ProcessedCount;

                if (result.Errors.Any())
                {
                    run.Errors = (run.Errors ?? new List<string>()).Concat(result.Errors).ToList();
                }

                await _runRepo.UpdateAsync(run);

                _logger.LogInformation("Updated run {RunId} with processing results: {NewListings} new, {UpdatedListings} updated, {ErroredListings} errors",
                    runId, result.NewListings, result.UpdatedListings, result.ErroredListings);
            }

            stopwatch.Stop();
            result.ProcessingTime = stopwatch.Elapsed;
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in ProcessScrapedContentAsync for run {RunId}", runId);
            return new ScraperDataProcessingResult
            {
                Success = false,
                ProcessedCount = 0,
                Errors = new List<string> { ex.Message }
            };
        }
    }

    /// <summary>
    /// Process and save listings — I/O operations handled here (IDesign compliance).
    ///
    /// CRITICAL MODERATION FIX: For NEW listings, we create ExtractionPipelineCapture
    /// and ExtractionReview records instead of creating listings directly. Listings
    /// are only created when a moderator approves the review. This prevents duplicate
    /// listings.
    ///
    /// For EXISTING listings (matched by URL), we still update them directly for
    /// price history tracking — these don't need moderation since they're already
    /// approved.
    /// </summary>
    private async Task<ListingProcessingStats> ProcessAndSaveListingsAsync(
        List<ExtractedListingData> listingsData,
        string sourceUrl,
        CrawlMediaCollection? mediaData,
        CrawlLinksCollection? linksData,
        int runId)
    {
        var stats = new ListingProcessingStats();
        var stopwatch = Stopwatch.StartNew();

        _logger.LogInformation("Processing {Count} listings for run {RunId} (moderation-aware flow)", listingsData.Count, runId);

        var run = await _runRepo.GetByIdAsync(runId);
        var scraperConfigurationId = run?.ScraperConfigurationId ?? 0;
        var isDryRun = run?.WasDryRun == true;

        var uniqueListings = _scraperDataEngine.DeduplicateListingsByUrl(listingsData, sourceUrl);

        foreach (var data in uniqueListings)
        {
            try
            {
                var cleanedData = _scraperDataEngine.ValidateAndCleanListingData(data);
                if (cleanedData == null)
                {
                    stats.Errors++;
                    continue;
                }

                // T-0324: dry-run short-circuit
                if (isDryRun && _dryRunPreviews.BufferIfApplicable(runId, cleanedData))
                {
                    stats.TotalProcessed++;
                    continue;
                }

                var listing = _scraperDataEngine.ConvertToBoatListing(cleanedData, sourceUrl, mediaData, linksData);

                var qualityScore = _scraperDataEngine.CalculateExtractionQuality(cleanedData);
                listing.ConfidenceScore = (decimal)qualityScore;

                var qualityLevel = ExtractedListingDataHelpers.GetQualityLevel(qualityScore);

                var normalizedUrl = _scraperDataEngine.NormalizeListingUrl(listing.SourceUrl);
                var existingListing = await _listingRepo.GetByUrlAsync(normalizedUrl);

                if (existingListing != null)
                {
                    var oldPrice = existingListing.Price;
                    _scraperDataEngine.UpdateExistingListing(existingListing, listing);

                    _domainEvents.Stage(
                        CatalogEventType.ListingUpdated,
                        boatListingId: existingListing.Id,
                        payloadJson: JsonSerializer.Serialize(new
                        {
                            source = existingListing.Source,
                            oldPrice,
                            newPrice = existingListing.Price,
                            scraperUpdate = true
                        }));

                    if (oldPrice != existingListing.Price && existingListing.Price > 0)
                    {
                        await _priceHistoryRepo.AddAsync(new PriceHistory
                        {
                            BoatListingId = existingListing.Id,
                            Price = existingListing.Price,
                            OldPrice = oldPrice,
                            RecordedDate = DateTime.UtcNow,
                            Notes = $"Price changed: {oldPrice:C0} → {existingListing.Price:C0} (source: {existingListing.Source ?? "Unknown"})"
                        });

                        var deltaAbs = existingListing.Price - oldPrice;
                        var deltaPct = oldPrice > 0
                            ? (deltaAbs / oldPrice) * 100m
                            : 0m;
                        _domainEvents.Stage(
                            CatalogEventType.PriceChanged,
                            boatListingId: existingListing.Id,
                            payloadJson: JsonSerializer.Serialize(new
                            {
                                from = oldPrice,
                                to = existingListing.Price,
                                deltaAbs,
                                deltaPct,
                                source = existingListing.Source
                            }));
                    }

                    await _listingRepo.UpdateAsync(existingListing);
                    _outboxNotifier.KickDrain();

                    stats.UpdatedListings++;
                    _logger.LogDebug("Updated existing listing {ListingId} - {Title}", existingListing.Id, existingListing.Title);
                }
                else
                {
                    var captureRequest = new CreateExtractionPipelineCaptureRequest
                    {
                        ScraperRunId = runId,
                        ScraperConfigurationId = scraperConfigurationId,
                        SourceUrl = normalizedUrl,
                        ExtractionSuccess = true,
                        FinalStage = "listing_extraction",
                        TotalDurationMs = 0,
                        QualityScore = qualityScore,
                        QualityLevel = qualityLevel,
                        ExtractedData = ExtractedListingDataHelpers.ConvertToDictionary(cleanedData),
                        Steps = new List<CreateExtractionPipelineStepRequest>
                        {
                            new CreateExtractionPipelineStepRequest
                            {
                                StepNumber = 1,
                                StageName = "listing_extraction",
                                Timestamp = DateTime.UtcNow,
                                DurationMs = 0,
                                Success = true,
                                OutputData = ExtractedListingDataHelpers.ConvertToDictionary(cleanedData),
                                FieldCount = ExtractedListingDataHelpers.CountNonNullFields(cleanedData),
                                CompletenessScore = qualityScore,
                                ExtractionConfidenceScore = qualityScore
                            }
                        }
                    };

                    var capture = await _extractionCaptureService.CreateFromRequestAsync(captureRequest);

                    if (capture != null)
                    {
                        await _extractionReviewWriter.CreateReviewAsync(
                            capture.Id,
                            qualityScore,
                            qualityLevel);

                        stats.PendingReviews++;
                        stats.NewListings++;
                        _logger.LogInformation("Created extraction capture {CaptureId} and review for moderation - {Title} (quality: {Quality})",
                            capture.Id, cleanedData.Title, qualityLevel);
                    }
                    else
                    {
                        _logger.LogWarning("Failed to create extraction capture for {Url}", normalizedUrl);
                        stats.Errors++;
                    }
                }

                stats.TotalProcessed++;
            }
            catch (Exception ex)
            {
                stats.Errors++;
                stats.ErrorMessages.Add($"Error processing listing: {ex.Message}");
                _logger.LogError(ex, "Error processing listing from run {RunId}", runId);
            }
        }

        stopwatch.Stop();
        stats.ProcessingDuration = stopwatch.Elapsed;

        _logger.LogInformation("Completed processing: {Total} processed, {Pending} pending review, {Updated} updated, {Errors} errors in {Duration}ms",
            stats.TotalProcessed, stats.PendingReviews, stats.UpdatedListings, stats.Errors, stopwatch.ElapsedMilliseconds);

        await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ListingsProcessed, new
        {
            RunId = runId,
            NewListings = 0,
            PendingReviews = stats.PendingReviews,
            UpdatedListings = stats.UpdatedListings,
            Errors = stats.Errors,
            ProcessingTimeMs = stopwatch.ElapsedMilliseconds
        });

        return stats;
    }

    public async Task<ScraperDataProcessingResult> ProcessListingsWithDomCaptureAsync(
        List<ExtractedListingDto> listingDtos,
        int runId,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var result = new ScraperDataProcessingResult();

        try
        {
            _logger.LogInformation("Processing {Count} listings with DOM captures for run {RunId}", listingDtos.Count, runId);

            var run = await _runRepo.GetByIdAsync(runId);
            var scraperConfigurationId = run?.ScraperConfigurationId ?? 0;
            var isDryRun = run?.WasDryRun == true;
            var isWatchRescrapeRun = false;
            if (scraperConfigurationId > 0)
            {
                var scraperConfigForRun = await _scraperRepo.GetByIdAsync(scraperConfigurationId);
                isWatchRescrapeRun = scraperConfigForRun?.Name == "WatchedBoatRescrape";
            }

            var stats = new ListingProcessingStats();
            var processedUrls = new HashSet<string>();

            foreach (var dto in listingDtos)
            {
                try
                {
                    var normalizedUrl = _scraperDataEngine.NormalizeListingUrl(dto.Url);
                    if (processedUrls.Contains(normalizedUrl))
                    {
                        _logger.LogDebug("Skipping duplicate URL in batch: {Url}", normalizedUrl);
                        continue;
                    }
                    processedUrls.Add(normalizedUrl);

                    var listingData = _scraperDataEngine.ParseExtractedContent(dto.ExtractedContent);
                    if (listingData == null)
                    {
                        _logger.LogWarning("Failed to parse extracted content for {Url}", dto.Url);
                        stats.Errors++;
                        continue;
                    }

                    if (string.IsNullOrEmpty(listingData.SourceUrl))
                    {
                        listingData.SourceUrl = dto.Url;
                    }

                    var cleanedData = _scraperDataEngine.ValidateAndCleanListingData(listingData);
                    if (cleanedData == null)
                    {
                        stats.Errors++;
                        continue;
                    }

                    // T-0324: dry-run short-circuit
                    if (isDryRun && _dryRunPreviews.BufferIfApplicable(runId, cleanedData))
                    {
                        stats.TotalProcessed++;
                        continue;
                    }

                    var qualityScore = _scraperDataEngine.CalculateExtractionQuality(cleanedData);
                    var qualityLevel = ExtractedListingDataHelpers.GetQualityLevel(qualityScore);

                    var existingListing = await _listingRepo.GetByUrlAsync(normalizedUrl);
                    if (existingListing != null)
                    {
                        var listing = _scraperDataEngine.ConvertToBoatListing(cleanedData, dto.Url, null, null);
                        var oldPrice = existingListing.Price;
                        _scraperDataEngine.UpdateExistingListing(existingListing, listing);

                        if (oldPrice != existingListing.Price && existingListing.Price > 0)
                        {
                            await _priceHistoryRepo.AddAsync(new PriceHistory
                            {
                                BoatListingId = existingListing.Id,
                                Price = existingListing.Price,
                                OldPrice = oldPrice,
                                RecordedDate = DateTime.UtcNow,
                                Notes = $"Price changed: {oldPrice:C0} → {existingListing.Price:C0} (source: {existingListing.Source ?? "Unknown"})"
                            });
                        }

                        if (isWatchRescrapeRun)
                        {
                            existingListing.LastWatchScrapedAt = DateTime.UtcNow;
                        }

                        await _listingRepo.UpdateAsync(existingListing);
                        stats.UpdatedListings++;
                        _logger.LogDebug("Updated existing listing {ListingId} - {Title}", existingListing.Id, existingListing.Title);
                    }
                    else
                    {
                        var captureRequest = new CreateExtractionPipelineCaptureRequest
                        {
                            ScraperRunId = runId,
                            ScraperConfigurationId = scraperConfigurationId,
                            SourceUrl = normalizedUrl,
                            ExtractionSuccess = true,
                            FinalStage = "listing_extraction",
                            TotalDurationMs = 0,
                            QualityScore = qualityScore,
                            QualityLevel = qualityLevel,
                            ExtractedData = ExtractedListingDataHelpers.ConvertToDictionary(cleanedData),
                            Steps = new List<CreateExtractionPipelineStepRequest>
                            {
                                new CreateExtractionPipelineStepRequest
                                {
                                    StepNumber = 1,
                                    StageName = "listing_extraction",
                                    Timestamp = DateTime.UtcNow,
                                    DurationMs = 0,
                                    Success = true,
                                    OutputData = ExtractedListingDataHelpers.ConvertToDictionary(cleanedData),
                                    FieldCount = ExtractedListingDataHelpers.CountNonNullFields(cleanedData),
                                    CompletenessScore = qualityScore,
                                    ExtractionConfidenceScore = qualityScore
                                }
                            }
                        };

                        var capture = await _extractionCaptureService.CreateFromRequestAsync(captureRequest);
                        if (capture == null)
                        {
                            _logger.LogWarning("Failed to create extraction capture for {Url}", normalizedUrl);
                            stats.Errors++;
                            continue;
                        }

                        if (dto.DomCapture != null && !string.IsNullOrEmpty(dto.DomCapture.FullHtmlBase64))
                        {
                            try
                            {
                                var domCaptureRequest = new CreateDomReplayCaptureRequest
                                {
                                    ExtractionCaptureId = capture.Id,
                                    FullHtmlBase64 = dto.DomCapture.FullHtmlBase64,
                                    ComputedStylesBase64 = dto.DomCapture.ComputedStylesBase64,
                                    ViewportWidth = dto.DomCapture.ViewportWidth,
                                    ViewportHeight = dto.DomCapture.ViewportHeight,
                                    ScrollPositionJson = dto.DomCapture.ScrollPositionJson,
                                    ScreenshotBase64 = dto.DomCapture.ScreenshotBase64,
                                    ThumbnailBase64 = dto.DomCapture.ThumbnailBase64,
                                    CompressionType = dto.DomCapture.CompressionType,
                                    OriginalSize = dto.DomCapture.OriginalSize,
                                    CompressedSize = dto.DomCapture.CompressedSize,
                                    PageTitle = dto.DomCapture.PageTitle,
                                    UserAgent = dto.DomCapture.UserAgent,
                                    CapturedAt = DateTime.TryParse(dto.DomCapture.CapturedAt, out var capturedAt) ? capturedAt : DateTime.UtcNow,
                                    ExtractedElements = dto.DomCapture.ExtractedElements?.Select(e => new CreateExtractedElementRequest
                                    {
                                        XPath = e.XPath ?? "",
                                        CssSelector = e.CssSelector,
                                        ElementId = e.ElementId,
                                        BoundingBoxJson = e.BoundingBoxJson,
                                        FieldName = e.FieldName ?? "",
                                        ExtractedValue = e.ExtractedValue,
                                        Confidence = e.Confidence,
                                        InnerHtml = e.InnerHtml,
                                        OuterHtml = e.OuterHtml,
                                        TextContent = e.TextContent,
                                        ExtractedAtStage = e.ExtractedAtStage ?? "",
                                        StepNumber = e.StepNumber,
                                        IsFlagged = e.IsFlagged,
                                        FlagReason = e.FlagReason
                                    }).ToList()
                                };

                                await _domReplayCaptureService.CreateAsync(domCaptureRequest);
                                _logger.LogDebug("Created DOM capture for extraction {CaptureId}", capture.Id);
                            }
                            catch (Exception domEx)
                            {
                                _logger.LogWarning(domEx, "Failed to create DOM capture for {Url}, continuing without it", normalizedUrl);
                            }
                        }

                        await _extractionReviewWriter.CreateReviewAsync(capture.Id, qualityScore, qualityLevel);
                        stats.PendingReviews++;
                        stats.NewListings++;

                        _logger.LogInformation("Created extraction capture {CaptureId} with DOM replay for moderation - {Title}",
                            capture.Id, cleanedData.Title);
                    }

                    stats.TotalProcessed++;
                }
                catch (Exception ex)
                {
                    stats.Errors++;
                    stats.ErrorMessages.Add($"Error processing listing: {ex.Message}");
                    _logger.LogError(ex, "Error processing listing from run {RunId}", runId);
                }
            }

            stopwatch.Stop();
            stats.ProcessingDuration = stopwatch.Elapsed;

            result.Success = stats.Errors == 0 || stats.TotalProcessed > 0;
            result.ProcessedCount = stats.TotalProcessed;
            result.NewListings = stats.PendingReviews;
            result.UpdatedListings = stats.UpdatedListings;
            result.PendingReviews = stats.PendingReviews;
            result.ErroredListings = stats.Errors;
            result.Errors = stats.ErrorMessages;

            _logger.LogInformation("Processed {Total} listings with DOM: {Pending} pending review, {Updated} updated, {Errors} errors in {Duration}ms",
                stats.TotalProcessed, stats.PendingReviews, stats.UpdatedListings, stats.Errors, stopwatch.ElapsedMilliseconds);

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ListingsProcessed, new
            {
                RunId = runId,
                NewListings = 0,
                PendingReviews = stats.PendingReviews,
                UpdatedListings = stats.UpdatedListings,
                Errors = stats.Errors,
                ProcessingTimeMs = stopwatch.ElapsedMilliseconds
            });

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in ProcessListingsWithDomCaptureAsync for run {RunId}", runId);
            return new ScraperDataProcessingResult
            {
                Success = false,
                ProcessedCount = 0,
                Errors = new List<string> { ex.Message }
            };
        }
    }
}
