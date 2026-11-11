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
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// Inbound HTTP callback processing from the Python worker: status updates
/// and listing data payloads. The data-callback path mirrors the moderation
/// flow on <see cref="ScraperExtractionManager"/> — new listings become
/// extraction captures + reviews; existing listings are updated in place
/// with price-history bookkeeping. Carved from
/// PythonScraperManager.Callbacks.cs (T-0688 sub-slice 3).
/// </summary>
public sealed class ScraperCallbackProcessor : IScraperCallbackProcessor
{
    private readonly IScraperConfigurationRepository _scraperRepo;
    private readonly IScraperRunRepository _runRepo;
    private readonly IListingRepository _listingRepo;
    private readonly IPriceHistoryRepository _priceHistoryRepo;
    private readonly IScraperDataEngine _scraperDataEngine;
    private readonly IExtractionPipelineCaptureService _extractionCaptureService;
    private readonly IExtractionReviewWriter _extractionReviewWriter;
    private readonly ICatalogDomainEventPublisher _domainEvents;
    private readonly IOutboxNotifier _outboxNotifier;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly DryRunPreviewStore _dryRunPreviews;
    private readonly ILogger<ScraperCallbackProcessor> _logger;

    public ScraperCallbackProcessor(
        IScraperConfigurationRepository scraperRepo,
        IScraperRunRepository runRepo,
        IListingRepository listingRepo,
        IPriceHistoryRepository priceHistoryRepo,
        IScraperDataEngine scraperDataEngine,
        IExtractionPipelineCaptureService extractionCaptureService,
        IExtractionReviewWriter extractionReviewWriter,
        ICatalogDomainEventPublisher domainEvents,
        IOutboxNotifier outboxNotifier,
        IHubContext<ScraperHub> hubContext,
        DryRunPreviewStore dryRunPreviews,
        ILogger<ScraperCallbackProcessor> logger)
    {
        _scraperRepo = scraperRepo ?? throw new ArgumentNullException(nameof(scraperRepo));
        _runRepo = runRepo ?? throw new ArgumentNullException(nameof(runRepo));
        _listingRepo = listingRepo ?? throw new ArgumentNullException(nameof(listingRepo));
        _priceHistoryRepo = priceHistoryRepo ?? throw new ArgumentNullException(nameof(priceHistoryRepo));
        _scraperDataEngine = scraperDataEngine ?? throw new ArgumentNullException(nameof(scraperDataEngine));
        _extractionCaptureService = extractionCaptureService ?? throw new ArgumentNullException(nameof(extractionCaptureService));
        _extractionReviewWriter = extractionReviewWriter ?? throw new ArgumentNullException(nameof(extractionReviewWriter));
        _domainEvents = domainEvents ?? throw new ArgumentNullException(nameof(domainEvents));
        _outboxNotifier = outboxNotifier ?? throw new ArgumentNullException(nameof(outboxNotifier));
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _dryRunPreviews = dryRunPreviews ?? throw new ArgumentNullException(nameof(dryRunPreviews));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<CallbackProcessingResult> ProcessStatusCallbackAsync(int runId, Dictionary<string, object> statusUpdate, CancellationToken cancellationToken = default)
    {
        try
        {
            var run = await _runRepo.GetByIdAsync(runId);
            if (run == null)
            {
                return new CallbackProcessingResult
                {
                    Success = false,
                    Error = $"Scraper run {runId} not found"
                };
            }

            if (statusUpdate.TryGetValue("status", out var statusObj))
            {
                if (Enum.TryParse<ScraperRunStatus>(statusObj.ToString(), true, out var parsedStatus))
                {
                    switch (parsedStatus)
                    {
                        case ScraperRunStatus.Completed:
                            run.Status = ScraperRunStatus.Completed;
                            run.EndTime = DateTime.UtcNow;
                            break;
                        case ScraperRunStatus.Failed:
                            run.Status = ScraperRunStatus.Failed;
                            run.EndTime = DateTime.UtcNow;
                            if (statusUpdate.TryGetValue("error", out var errorObj))
                            {
                                run.ErrorMessage = errorObj.ToString();
                            }
                            break;
                        case ScraperRunStatus.Running:
                            run.Status = ScraperRunStatus.Running;
                            break;
                    }
                }
            }

            if (statusUpdate.TryGetValue("items_found", out var itemsFoundObj))
            {
                run.ItemsFound = Convert.ToInt32(itemsFoundObj);
            }

            if (statusUpdate.TryGetValue("new_items", out var newItemsObj))
            {
                run.ItemsAdded = Convert.ToInt32(newItemsObj);
            }

            if (statusUpdate.TryGetValue("updated_items", out var updatedItemsObj))
            {
                run.ItemsUpdated = Convert.ToInt32(updatedItemsObj);
            }

            await _runRepo.UpdateAsync(run);

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScraperStatusUpdate, new
            {
                runId = run.Id,
                scraperId = run.ScraperConfigurationId,
                status = run.Status.ToString().ToLower(),
                newListings = run.ItemsAdded,
                updatedListings = run.ItemsUpdated,
                totalListings = run.ItemsFound,
                pythonService = true
            });

            return new CallbackProcessingResult
            {
                Success = true,
                Message = "Status update processed"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing Python scraper callback for run {RunId}", runId);
            return new CallbackProcessingResult
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    public async Task<DataCallbackResult> ProcessDataCallbackAsync(int runId, Dictionary<string, object> dataUpdate, CancellationToken cancellationToken = default)
    {
        try
        {
            var run = await _runRepo.GetByIdAsync(runId);
            if (run == null)
            {
                return new DataCallbackResult
                {
                    Success = false,
                    Error = $"Scraper run {runId} not found"
                };
            }

            var scraper = await _scraperRepo.GetByIdAsync(run.ScraperConfigurationId);
            if (scraper == null)
            {
                return new DataCallbackResult
                {
                    Success = false,
                    Error = $"Scraper {run.ScraperConfigurationId} not found"
                };
            }

            int pendingReviewCount = 0;
            int updatedCount = 0;
            int erroredCount = 0;
            var isDryRun = run.WasDryRun;

            if (dataUpdate.TryGetValue("listings", out var listingsObj) && listingsObj is JsonElement listingsElement)
            {
                var listings = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(listingsElement.GetRawText()) ?? new List<Dictionary<string, object>>();

                foreach (var listingData in listings)
                {
                    try
                    {
                        var title = listingData.GetValueOrDefault("title")?.ToString() ?? "";
                        var priceStr = listingData.GetValueOrDefault("price")?.ToString();
                        var location = listingData.GetValueOrDefault("location")?.ToString();
                        var yearStr = listingData.GetValueOrDefault("year")?.ToString();
                        var make = listingData.GetValueOrDefault("make")?.ToString() ?? "";
                        var model = listingData.GetValueOrDefault("model")?.ToString() ?? "";
                        var lengthStr = listingData.GetValueOrDefault("length")?.ToString();
                        var description = listingData.GetValueOrDefault("description")?.ToString() ?? "";
                        var sourceUrl = listingData.GetValueOrDefault("url")?.ToString() ?? "";

                        var normalizedUrl = _scraperDataEngine.NormalizeListingUrl(sourceUrl);

                        // T-0324: dry-run short-circuit before any DB read/write.
                        if (isDryRun)
                        {
                            var preview = new ExtractedListingData
                            {
                                Title = title,
                                Make = make,
                                Model = model,
                                Year = int.TryParse(yearStr, out var yearVal) ? yearVal : null,
                                Price = decimal.TryParse(priceStr, out var priceVal0) ? priceVal0 : null,
                                LengthOverall = decimal.TryParse(lengthStr, out var lenVal) ? lenVal : null,
                                City = location,
                                Description = description,
                                SourceUrl = normalizedUrl
                            };
                            _dryRunPreviews.BufferIfApplicable(runId, preview);
                            continue;
                        }

                        var existingListing = await _listingRepo.GetByUrlAsync(normalizedUrl);

                        if (existingListing != null)
                        {
                            var oldPrice = existingListing.Price;

                            existingListing.Title = !string.IsNullOrEmpty(title) ? title : existingListing.Title;
                            existingListing.Price = decimal.TryParse(priceStr, out var price) ? price : existingListing.Price;
                            existingListing.City = !string.IsNullOrEmpty(location) ? location : existingListing.City;
                            existingListing.Description = !string.IsNullOrEmpty(description) ? description : existingListing.Description;
                            existingListing.LastSeenDate = DateTime.UtcNow;
                            existingListing.LastUpdatedDate = DateTime.UtcNow;

                            _domainEvents.Stage(
                                CatalogEventType.ListingUpdated,
                                boatListingId: existingListing.Id,
                                payloadJson: JsonSerializer.Serialize(new
                                {
                                    source = existingListing.Source,
                                    oldPrice,
                                    newPrice = existingListing.Price,
                                    scraperUpdate = true,
                                    legacyCallbackPath = true
                                }));

                            if (oldPrice != existingListing.Price && existingListing.Price > 0)
                            {
                                await _priceHistoryRepo.AddAsync(new PriceHistory
                                {
                                    BoatListingId = existingListing.Id,
                                    Price = existingListing.Price,
                                    OldPrice = oldPrice,
                                    RecordedDate = DateTime.UtcNow,
                                    Notes = $"Price changed: {oldPrice:C0} → {existingListing.Price:C0} (scraper: {scraper.Name ?? "Unknown"})"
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
                                        source = existingListing.Source,
                                        scraperName = scraper.Name
                                    }));
                            }

                            await _listingRepo.UpdateAsync(existingListing);
                            _outboxNotifier.KickDrain();
                            updatedCount++;
                            _logger.LogDebug("Updated existing listing {ListingId} - {Title}", existingListing.Id, existingListing.Title);
                        }
                        else
                        {
                            var extractedData = new ExtractedListingData
                            {
                                Title = title,
                                Make = make,
                                Model = model,
                                Year = int.TryParse(yearStr, out var year) ? year : null,
                                Price = decimal.TryParse(priceStr, out var priceVal) ? priceVal : null,
                                LengthOverall = decimal.TryParse(lengthStr, out var length) ? length : null,
                                City = location,
                                Description = description,
                                SourceUrl = normalizedUrl
                            };

                            var qualityScore = _scraperDataEngine.CalculateExtractionQuality(extractedData);
                            var qualityLevel = ExtractedListingDataHelpers.GetQualityLevel(qualityScore);

                            var captureRequest = new CreateExtractionPipelineCaptureRequest
                            {
                                ScraperRunId = runId,
                                ScraperConfigurationId = run.ScraperConfigurationId,
                                SourceUrl = normalizedUrl,
                                ExtractionSuccess = true,
                                FinalStage = "data_callback",
                                TotalDurationMs = 0,
                                QualityScore = qualityScore,
                                QualityLevel = qualityLevel,
                                ExtractedData = ExtractedListingDataHelpers.ConvertToDictionary(extractedData),
                                Steps = new List<CreateExtractionPipelineStepRequest>
                                {
                                    new CreateExtractionPipelineStepRequest
                                    {
                                        StepNumber = 1,
                                        StageName = "data_callback",
                                        Timestamp = DateTime.UtcNow,
                                        DurationMs = 0,
                                        Success = true,
                                        OutputData = ExtractedListingDataHelpers.ConvertToDictionary(extractedData),
                                        FieldCount = ExtractedListingDataHelpers.CountNonNullFields(extractedData),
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

                                pendingReviewCount++;
                                _logger.LogInformation("Created extraction capture {CaptureId} and review for moderation - {Title} (quality: {Quality})",
                                    capture.Id, title, qualityLevel);
                            }
                            else
                            {
                                _logger.LogWarning("Failed to create extraction capture for {Url}", normalizedUrl);
                                erroredCount++;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error processing listing data for run {RunId}", runId);
                        erroredCount++;
                    }
                }

                run.ItemsAdded = 0;
                run.ItemsUpdated += updatedCount;
                run.ItemsErrored += erroredCount;
                run.ItemsFound = pendingReviewCount + updatedCount;
                run.ItemsProcessed = pendingReviewCount + updatedCount;

                await _runRepo.UpdateAsync(run);

                await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScraperDataUpdate, new
                {
                    runId = run.Id,
                    scraperId = run.ScraperConfigurationId,
                    newListings = 0,
                    pendingReviews = pendingReviewCount,
                    updatedListings = updatedCount,
                    totalProcessed = pendingReviewCount + updatedCount,
                    pythonService = true
                });
            }

            return new DataCallbackResult
            {
                Success = true,
                Message = "Data update processed (moderation flow)",
                NewCount = 0,
                PendingReviewCount = pendingReviewCount,
                UpdatedCount = updatedCount,
                ErroredCount = erroredCount
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing Python scraper data callback for run {RunId}", runId);
            return new DataCallbackResult
            {
                Success = false,
                Error = ex.Message
            };
        }
    }
}
