using Hangfire;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.Engines.Abstract;
using SailNexus.Hubs;
using SailNexus.Jobs;
using SailNexus.Models.Extractions;
using SailNexus.Models.Fixtures;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Utilities;
using System.Text.Json;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Listing-building helper shared by the moderator and bulk-moderator services.
/// Extracted from the old <c>ExtractionReviewService</c> god-class so the
/// single-approve and bulk-approve flows share one implementation.
/// </summary>
public sealed class ExtractionReviewListingBuilder : IExtractionReviewListingBuilder
{
    private readonly IExtractionPipelineCaptureRepository _captureRepo;
    private readonly IListingRepository _listingRepo;
    private readonly IPromotedFixtureRepository _promotedFixtureRepo;
    private readonly IScraperDataEngine _scraperDataEngine;
    private readonly IBoatMatchingEngine _boatMatchingEngine;
    private readonly IBoatMatchingRepository _boatMatchingRepository;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IHubContext<ScraperHub> _scraperHubContext;
    private readonly ILogger<ExtractionReviewListingBuilder> _logger;

    public ExtractionReviewListingBuilder(
        IExtractionPipelineCaptureRepository captureRepo,
        IListingRepository listingRepo,
        IPromotedFixtureRepository promotedFixtureRepo,
        IScraperDataEngine scraperDataEngine,
        IBoatMatchingEngine boatMatchingEngine,
        IBoatMatchingRepository boatMatchingRepository,
        IBackgroundJobClient backgroundJobClient,
        IHubContext<ScraperHub> scraperHubContext,
        ILogger<ExtractionReviewListingBuilder> logger)
    {
        _captureRepo = captureRepo ?? throw new ArgumentNullException(nameof(captureRepo));
        _listingRepo = listingRepo ?? throw new ArgumentNullException(nameof(listingRepo));
        _promotedFixtureRepo = promotedFixtureRepo ?? throw new ArgumentNullException(nameof(promotedFixtureRepo));
        _scraperDataEngine = scraperDataEngine ?? throw new ArgumentNullException(nameof(scraperDataEngine));
        _boatMatchingEngine = boatMatchingEngine ?? throw new ArgumentNullException(nameof(boatMatchingEngine));
        _boatMatchingRepository = boatMatchingRepository ?? throw new ArgumentNullException(nameof(boatMatchingRepository));
        _backgroundJobClient = backgroundJobClient ?? throw new ArgumentNullException(nameof(backgroundJobClient));
        _scraperHubContext = scraperHubContext ?? throw new ArgumentNullException(nameof(scraperHubContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<BoatListing?> CreateListingFromExtractionAsync(ExtractionReview review)
    {
        // Ensure we have the extraction capture loaded
        if (review.ExtractionCapture == null)
        {
            review.ExtractionCapture = await _captureRepo.GetByIdAsync(review.ExtractionCaptureId);
        }

        if (review.ExtractionCapture == null)
        {
            _logger.LogError("Cannot create listing - ExtractionCapture {CaptureId} not found for review {ReviewId}",
                review.ExtractionCaptureId, review.Id);
            return null;
        }

        if (string.IsNullOrEmpty(review.ExtractionCapture.ExtractedDataJson))
        {
            _logger.LogError("Cannot create listing - ExtractionCapture {CaptureId} has no ExtractedDataJson",
                review.ExtractionCaptureId);
            return null;
        }

        try
        {
            // Parse the extracted data JSON directly to ExtractedListingData for type safety
            var extractedData = JsonSerializer.Deserialize<ExtractedListingData>(
                review.ExtractionCapture.ExtractedDataJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (extractedData == null)
            {
                _logger.LogError("Cannot create listing - ExtractedDataJson deserialized to null for capture {CaptureId}",
                    review.ExtractionCaptureId);
                return null;
            }

            _logger.LogInformation("Parsed ExtractedDataJson - Title: {Title}, Make: {Make}, Model: {Model}",
                extractedData.Title, extractedData.Make, extractedData.Model);

            // Create the BoatListing using the ScraperDataEngine (PURE conversion, no DB operations)
            var listing = _scraperDataEngine.ConvertToBoatListing(
                extractedData,
                review.ExtractionCapture.SourceUrl);

            // Set listing properties (Source is already set by ConvertToBoatListing from URL)
            listing.IsActive = true;
            listing.FirstSeenDate = review.ExtractionCapture.CapturedAt;
            listing.LastSeenDate = DateTime.UtcNow;
            listing.LastUpdatedDate = DateTime.UtcNow;

            // Perform boat matching using the BoatMatchingEngine (pure logic per IDesign)
            var matchingInput = _scraperDataEngine.BuildMatchingInputFromListing(listing);

            // Fetch candidate data from repository (I/O happens here in service layer)
            var candidateData = await FetchBoatMatchingCandidatesAsync(matchingInput);

            // Find best match (pure logic)
            var matchingResult = _boatMatchingEngine.FindBestMatch(matchingInput, candidateData);

            if (matchingResult.MatchedBoat != null)
            {
                var boatId = matchingResult.MatchedBoat.Id;
                listing.BoatId = boatId;
                _logger.LogInformation("Matched boat {BoatId} for listing {Make} {Model}",
                    listing.BoatId, listing.Make, listing.Model);
            }
            else if (!_boatMatchingEngine.IsLikelyCustomBoat(matchingInput) &&
                     !string.IsNullOrWhiteSpace(listing.Make) &&
                     !string.IsNullOrWhiteSpace(listing.Model) &&
                     listing.Make != "Unknown" &&
                     listing.Model != "Unknown")
            {
                // 1. Not a custom/one-off boat
                // 2. Has valid Make and Model (not default "Unknown" values)
                // Note: Removed LengthOverall > 15 requirement - length may not always be extracted,
                // and boats under 15ft are still valid models (dinghies, daysailers, etc.)
                var existing = await _boatMatchingRepository.GetByMakeAndModelAsync(matchingInput.Make, matchingInput.Model);
                if (existing != null)
                {
                    listing.BoatId = existing.Id;
                    _logger.LogInformation("Found existing boat {BoatId} for {Make} {Model}",
                        listing.BoatId, listing.Make, listing.Model);
                }
                else
                {
                    var newBoat = _boatMatchingEngine.BuildNewBoat(matchingInput, qualityScore: 0.5m);
                    var newBoatId = await _boatMatchingRepository.CreateBoatAsync(newBoat);
                    if (newBoatId > 0)
                    {
                        listing.BoatId = newBoatId;
                        _logger.LogInformation("Created new boat model {BoatId} for {Make} {Model} (length: {Length})",
                            listing.BoatId, listing.Make, listing.Model, listing.LengthOverall);
                    }
                    else
                    {
                        _logger.LogWarning("Failed to create boat model for {Make} {Model}", listing.Make, listing.Model);
                    }
                }
            }
            else
            {
                _logger.LogInformation("No boat match for listing {Make} {Model} (Make={HasMake}, Model={HasModel}, CustomBoat={IsCustom}) - will be unlinked",
                    listing.Make, listing.Model,
                    !string.IsNullOrWhiteSpace(listing.Make) && listing.Make != "Unknown",
                    !string.IsNullOrWhiteSpace(listing.Model) && listing.Model != "Unknown",
                    _boatMatchingEngine.IsLikelyCustomBoat(matchingInput));
            }

            // CRITICAL: Use TrackAsync instead of AddAsync to avoid premature save
            // The caller (ApproveAsync) will call SaveChangesAsync once for all changes
            await _listingRepo.TrackAsync(listing);

            _logger.LogInformation("Tracked BoatListing for extraction capture {CaptureId} (Id will be assigned on save)",
                review.ExtractionCaptureId);

            // NOTE: Background jobs and SignalR broadcasts are handled by ApproveAsync AFTER save
            // because listing.Id is not assigned until SaveChangesAsync is called

            return listing;
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Failed to deserialize ExtractedDataJson for capture {CaptureId}",
                review.ExtractionCaptureId);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create listing from extraction capture {CaptureId}",
                review.ExtractionCaptureId);
            throw;
        }
    }

    public void ApplyFieldCorrectionsToListing(BoatListing listing, List<FieldCorrectionDto> corrections)
    {
        foreach (var correction in corrections)
        {
            if (!ExtractionReviewMapping.AllowedCorrectionFields.Contains(correction.FieldName))
            {
                _logger.LogWarning("Attempted correction on disallowed field: {FieldName}", correction.FieldName);
                continue;
            }

            var property = typeof(BoatListing).GetProperty(correction.FieldName,
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase);

            if (property != null && property.CanWrite)
            {
                var value = ConvertValue(correction.NewValue, property.PropertyType);
                property.SetValue(listing, value);
            }
        }
    }

    public async Task TryEnqueueFixturePromotionAsync(ExtractionReview review, BoatListing listing, int userId)
    {
        try
        {
            // Ensure we have the ExtractionCapture loaded to inspect HasVisualCapture
            if (review.ExtractionCapture == null)
            {
                review.ExtractionCapture = await _captureRepo.GetByIdAsync(review.ExtractionCaptureId);
            }

            if (review.ExtractionCapture == null || !review.ExtractionCapture.HasVisualCapture)
            {
                _logger.LogInformation(
                    "Skip fixture promotion for review {ReviewId}: no visual capture on extraction {CaptureId}",
                    review.Id, review.ExtractionCaptureId);
                return;
            }

            if (string.IsNullOrWhiteSpace(listing.Make) || string.IsNullOrWhiteSpace(listing.Model)
                || listing.Make == "Unknown" || listing.Model == "Unknown" || listing.Year is null or <= 0)
            {
                _logger.LogInformation(
                    "Skip fixture promotion for review {ReviewId}: listing {ListingId} missing make/model/year",
                    review.Id, listing.Id);
                return;
            }

            var existing = await _promotedFixtureRepo.GetActiveByListingIdAsync(listing.Id);
            if (existing != null)
            {
                _logger.LogInformation(
                    "Skip fixture promotion for review {ReviewId}: listing {ListingId} already has active promotion {PromotedFixtureId}",
                    review.Id, listing.Id, existing.Id);
                return;
            }

            var (site, fixtureName) = FixtureNameGenerator.Build(listing);

            var promoted = await _promotedFixtureRepo.CreatePendingAsync(
                boatListingId: listing.Id,
                extractionCaptureId: review.ExtractionCaptureId,
                extractionReviewId: review.Id,
                site: site,
                fixtureName: fixtureName,
                sourceUrl: listing.SourceUrl ?? string.Empty,
                promotedByUserId: userId);

            _backgroundJobClient.Enqueue<FixturePromotionJob>(
                job => job.RunAsync(promoted.Id));

            try
            {
                await _scraperHubContext.Clients.All.SendAsync(SignalRMethods.Fixtures.FixturePromotionQueued, new
                {
                    promotedFixtureId = promoted.Id,
                    boatListingId = listing.Id,
                    site,
                    fixtureName,
                    queuedAt = DateTime.UtcNow
                });
            }
            catch (Exception hubEx)
            {
                _logger.LogWarning(hubEx, "Failed to emit FixturePromotionQueued for {Id}", promoted.Id);
            }

            _logger.LogInformation(
                "Enqueued fixture promotion {PromotedFixtureId} for listing {ListingId} ({Site}/{Name})",
                promoted.Id, listing.Id, site, fixtureName);
        }
        catch (DbUpdateException dbEx)
        {
            // Unique filtered index on BoatListingId caught a concurrent double-promote
            _logger.LogWarning(dbEx,
                "Fixture promotion for review {ReviewId} listing {ListingId} collided with an existing active row",
                review.Id, listing.Id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Fixture promotion failed for review {ReviewId} listing {ListingId} (approval not affected)",
                review.Id, listing.Id);
        }
    }

    public async Task BroadcastNewListingAsync(BoatListing listing)
    {
        try
        {
            await _scraperHubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ReceiveNewBoatListing, new
            {
                Id = listing.Id,
                Title = listing.Title,
                Make = listing.Make,
                Model = listing.Model,
                Year = listing.Year,
                Price = listing.Price,
                LengthOverall = listing.LengthOverall,
                City = listing.City,
                State = listing.State,
                Country = listing.Country,
                MainImageUrl = listing.MainImageUrl,
                Source = listing.Source,
                SourceUrl = listing.SourceUrl,
                DealScore = listing.DealScore,
                LastUpdatedDate = listing.LastUpdatedDate,
                FirstSeenDate = listing.FirstSeenDate
            });
            _logger.LogInformation("BROADCAST: New approved listing sent to all clients: {Title}", listing.Title);
        }
        catch (Exception hubEx)
        {
            _logger.LogWarning(hubEx, "Failed to broadcast new listing via SignalR, continuing anyway");
        }
    }

    private async Task<BoatMatchingCandidateData> FetchBoatMatchingCandidatesAsync(BoatMatchingInput input)
    {
        var normalized = _boatMatchingEngine.NormalizeBoatData(input);
        var candidateData = new BoatMatchingCandidateData();

        if (!string.IsNullOrWhiteSpace(normalized.Make) && !string.IsNullOrWhiteSpace(normalized.Model))
        {
            candidateData.ExactMatchBoats = await _boatMatchingRepository.FindByMakeAndModelAsync(normalized.Make, normalized.Model);
        }

        if (!string.IsNullOrWhiteSpace(normalized.Make) && !string.IsNullOrWhiteSpace(normalized.Model))
        {
            var makePrefix = normalized.Make.Length >= 3 ? normalized.Make.Substring(0, 3) : normalized.Make;
            var modelPrefix = normalized.Model.Length >= 3 ? normalized.Model.Substring(0, 3) : normalized.Model;
            candidateData.FuzzyMatchBoats = await _boatMatchingRepository.FindByMakeOrModelPrefixAsync(makePrefix, modelPrefix);
        }

        if (!string.IsNullOrWhiteSpace(normalized.Designer))
        {
            candidateData.DesignerMatchBoats = await _boatMatchingRepository.FindByDesignerAsync(normalized.Designer);
        }

        if (normalized.LengthOverall.HasValue)
        {
            var lengthTolerance = normalized.LengthOverall.Value * 0.05m;
            candidateData.SpecificationMatchBoats = await _boatMatchingRepository.FindByLengthToleranceAsync(normalized.LengthOverall.Value, lengthTolerance);
        }

        return candidateData;
    }

    private static object? ConvertValue(string? value, Type targetType)
    {
        if (string.IsNullOrEmpty(value)) return null;
        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (type == typeof(int)) return int.TryParse(value, out var i) ? i : null;
        if (type == typeof(decimal)) return decimal.TryParse(value, out var d) ? d : null;
        if (type == typeof(DateTime)) return DateTime.TryParse(value, out var dt) ? dt : null;
        return value;
    }
}
