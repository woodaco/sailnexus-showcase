using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Market;
using SailNexus.Services.Users;
using System.Text.Json;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Narrow impl of <see cref="IRecommendationResultService"/>. T-0688
/// carve-out from the legacy partial <c>SemanticIntelligenceService.Recommendations.cs</c>
/// + the hydrating mapper that previously lived on
/// <c>SemanticIntelligenceService.Mappers.cs</c>. Cross-deps on
/// IUserPreferenceAggregationService + IMarketContextService preserve
/// byte-for-byte behavior (snapshot wins, live compute fallback).
/// </summary>
public sealed class RecommendationResultService : IRecommendationResultService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<RecommendationResultService> _logger;
    private readonly IUserPreferenceAggregationService _userPreferences;
    private readonly IMarketContextService _marketContextService;

    public RecommendationResultService(
        SailboatNexusContext context,
        ILogger<RecommendationResultService> logger,
        IUserPreferenceAggregationService userPreferences,
        IMarketContextService marketContextService)
    {
        _context = context;
        _logger = logger;
        _userPreferences = userPreferences;
        _marketContextService = marketContextService;
    }

    public async Task<SemanticRecommendationResultDto?> GetRecommendationResultAsync(int id)
    {
        var result = await _context.SemanticRecommendationResults
            .Include(r => r.RecommendationItems)
                .ThenInclude(i => i.BoatListing)
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .FirstOrDefaultAsync(r => r.Id == id);

        return result == null ? null : await MapToRecommendationResultDtoAsync(result);
    }

    public async Task<List<SemanticRecommendationResultDto>> GetRecommendationsByRunAsync(int scraperRunId)
    {
        var results = await _context.SemanticRecommendationResults
            .Include(r => r.RecommendationItems.OrderBy(i => i.RankingPosition).Take(10))
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperRunId == scraperRunId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        var mapped = new List<SemanticRecommendationResultDto>(results.Count);
        foreach (var r in results)
        {
            mapped.Add(await MapToRecommendationResultDtoAsync(r));
        }
        return mapped;
    }

    public async Task<List<SemanticRecommendationResultDto>> GetRecommendationsByScraperAsync(int scraperId, int limit = 50)
    {
        var results = await _context.SemanticRecommendationResults
            .Include(r => r.RecommendationItems.OrderBy(i => i.RankingPosition).Take(5))
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .Where(r => r.ScraperId == scraperId)
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync();

        var mapped = new List<SemanticRecommendationResultDto>(results.Count);
        foreach (var r in results)
        {
            mapped.Add(await MapToRecommendationResultDtoAsync(r));
        }
        return mapped;
    }

    public async Task<List<SemanticRecommendationResultDto>> GetAllSemanticRecommendationResultsAsync()
    {
        var results = await _context.SemanticRecommendationResults
            .Include(r => r.RecommendationItems)
            .Include(r => r.ScraperRun)
            .Include(r => r.ScraperConfiguration)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        _logger.LogInformation("Retrieved {Count} semantic recommendation results from database", results.Count);
        return results.Select(r => new SemanticRecommendationResultDto
        {
            Id = r.Id,
            ScraperRunId = r.ScraperRunId,
            ScraperId = r.ScraperId,
            AnalysisId = r.AnalysisId,
            RecommendationType = r.RecommendationType.ToString(),
            RecommendationContext = r.RecommendationContext,
            ConfidenceScore = r.ConfidenceScore,
            TotalRecommendations = r.TotalRecommendations,
            Explanation = r.Explanation,
            ProcessingTimeMs = r.ProcessingTimeMs,
            Success = r.Success,
            ErrorMessage = r.ErrorMessage,
            CreatedAt = r.CreatedAt
        }).ToList();
    }

    public async Task<SemanticRecommendationResultDto> CreateRecommendationResultAsync(SemanticRecommendationResult result)
    {
        _context.SemanticRecommendationResults.Add(result);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Created recommendation result {AnalysisId} with {Count} recommendations for scraper run {RunId}",
            result.AnalysisId, result.TotalRecommendations, result.ScraperRunId);

        return await MapToRecommendationResultDtoAsync(result);
    }

    public async Task<bool> UpdateRecommendationResultAsync(int id, SemanticRecommendationResult result)
    {
        var existing = await _context.SemanticRecommendationResults.FindAsync(id);
        if (existing == null) return false;

        existing.ConfidenceScore = result.ConfidenceScore;
        existing.Success = result.Success;
        existing.ErrorMessage = result.ErrorMessage;

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteRecommendationResultAsync(int id)
    {
        var result = await _context.SemanticRecommendationResults.FindAsync(id);
        if (result == null) return false;

        _context.SemanticRecommendationResults.Remove(result);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Deleted recommendation result {Id}", id);
        return true;
    }

    private async Task<SemanticRecommendationResultDto> MapToRecommendationResultDtoAsync(SemanticRecommendationResult result, CancellationToken ct = default)
    {
        RecommendationPreferencesDto userPreferences = new();
        PersonalizationFactorsDto personalization = new();
        SailNexus.DTOs.Market.MarketContext marketContext = new();
        List<string> relatedSearches = new();

        if (result.UserId.HasValue)
        {
            var userId = result.UserId.Value;

            try
            {
                userPreferences = await _userPreferences.GetUserPreferencesAsync(userId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load user preferences for user {UserId}", userId);
            }

            if (!string.IsNullOrWhiteSpace(result.PersonalizationFactorsSnapshot))
            {
                try
                {
                    personalization = JsonSerializer.Deserialize<PersonalizationFactorsDto>(result.PersonalizationFactorsSnapshot, SemanticDtoMappers.JsonOptions)
                        ?? await _userPreferences.CalculatePersonalizationFactorsAsync(userId, ct);
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Malformed PersonalizationFactorsSnapshot on result {ResultId}; recomputing live", result.Id);
                    personalization = await _userPreferences.CalculatePersonalizationFactorsAsync(userId, ct);
                }
            }
            else
            {
                try
                {
                    personalization = await _userPreferences.CalculatePersonalizationFactorsAsync(userId, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to calculate personalization factors for user {UserId}", userId);
                }
            }

            if (!string.IsNullOrWhiteSpace(result.MarketContextSnapshot))
            {
                try
                {
                    marketContext = JsonSerializer.Deserialize<SailNexus.DTOs.Market.MarketContext>(result.MarketContextSnapshot, SemanticDtoMappers.JsonOptions)
                        ?? await ComputeLiveMarketContextAsync(result, ct);
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Malformed MarketContextSnapshot on result {ResultId}; computing live", result.Id);
                    marketContext = await ComputeLiveMarketContextAsync(result, ct);
                }
            }
            else
            {
                marketContext = await ComputeLiveMarketContextAsync(result, ct);
            }

            try
            {
                relatedSearches = await GetRelatedSearchesAsync(userId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load related searches for user {UserId}", userId);
            }
        }

        return new SemanticRecommendationResultDto
        {
            Id = result.Id,
            UserId = result.UserId,
            ScraperRunId = result.ScraperRunId ?? 0,
            ScraperId = result.ScraperId,
            AnalysisId = result.AnalysisId,
            RecommendationType = result.RecommendationType.ToString(),
            RecommendationContext = result.RecommendationContext,
            ConfidenceScore = result.ConfidenceScore,
            TotalRecommendations = result.TotalRecommendations,
            Explanation = result.Explanation,
            ProcessingTimeMs = result.ProcessingTimeMs,
            Success = result.Success,
            ErrorMessage = result.ErrorMessage,
            CreatedAt = result.CreatedAt,
            UserPreferences = userPreferences,
            MarketContext = marketContext,
            PersonalizationFactors = personalization,
            RelatedSearches = relatedSearches,
            RecommendationItems = result.RecommendationItems?.Select(MapToRecommendationItemDto).ToList() ?? new()
        };
    }

    private async Task<SailNexus.DTOs.Market.MarketContext> ComputeLiveMarketContextAsync(SemanticRecommendationResult result, CancellationToken ct)
    {
        var items = result.RecommendationItems ?? new List<SemanticRecommendationItem>();
        var withListings = items.Where(i => i.BoatListing != null).Select(i => i.BoatListing!).Take(10).ToList();
        decimal? avgPrice = withListings.Count > 0 ? withListings.Average(b => b.Price) : null;
        var query = new SailNexus.DTOs.Market.MarketQuery(
            MinPrice: avgPrice.HasValue ? avgPrice * 0.6m : null,
            MaxPrice: avgPrice.HasValue ? avgPrice * 1.4m : null,
            MinLengthFt: null,
            MaxLengthFt: null,
            Make: null,
            Model: null,
            Locations: Array.Empty<string>(),
            TopCount: 5);
        try
        {
            return await _marketContextService.GetAsync(query, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Live market context failed for recommendation {ResultId}", result.Id);
            return new SailNexus.DTOs.Market.MarketContext();
        }
    }

    private async Task<List<string>> GetRelatedSearchesAsync(int userId, CancellationToken ct)
    {
        return await _context.SavedSearches
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.IsActive)
            .OrderByDescending(s => s.LastRunDate ?? s.CreatedDate)
            .Take(5)
            .Select(s => s.Name)
            .ToListAsync(ct);
    }

    private SemanticRecommendationItemDto MapToRecommendationItemDto(SemanticRecommendationItem item)
    {
        RecommendationBoatDataDto boatData = new();
        if (!string.IsNullOrWhiteSpace(item.BoatDataJson))
        {
            try
            {
                boatData = JsonSerializer.Deserialize<RecommendationBoatDataDto>(item.BoatDataJson, SemanticDtoMappers.JsonOptions) ?? new();
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Malformed BoatDataJson on item {ItemId}", item.Id);
                boatData = MapBoatListingToBoatData(item);
            }
        }
        else
        {
            boatData = MapBoatListingToBoatData(item);
        }

        RecommendationMarketAnalysisDto? marketAnalysis = null;
        if (!string.IsNullOrWhiteSpace(item.MarketAnalysisJson))
        {
            try
            {
                marketAnalysis = JsonSerializer.Deserialize<RecommendationMarketAnalysisDto>(item.MarketAnalysisJson, SemanticDtoMappers.JsonOptions);
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Malformed MarketAnalysisJson on item {ItemId}", item.Id);
            }
        }

        var reasons = new List<RecommendationReasonDto>();
        if (!string.IsNullOrWhiteSpace(item.RecommendationReasonsJson))
        {
            try
            {
                var typed = JsonSerializer.Deserialize<List<RecommendationReasonDto>>(item.RecommendationReasonsJson, SemanticDtoMappers.JsonOptions);
                if (typed != null && typed.Count > 0 && typed.Any(r => !string.IsNullOrWhiteSpace(r.Reason) || !string.IsNullOrWhiteSpace(r.ReasonType)))
                {
                    reasons = typed;
                }
                else
                {
                    reasons = DeserializeReasonsLegacy(item.RecommendationReasonsJson);
                }
            }
            catch (JsonException)
            {
                reasons = DeserializeReasonsLegacy(item.RecommendationReasonsJson);
            }
        }

        return new SemanticRecommendationItemDto
        {
            Id = item.Id,
            BoatListingId = item.BoatListingId,
            ItemId = item.ItemId,
            SimilarityScore = item.SimilarityScore,
            RelevanceScore = item.RelevanceScore,
            InvestmentScore = item.InvestmentScore,
            RankingPosition = item.RankingPosition,
            IsViewed = item.IsViewed,
            IsClicked = item.IsClicked,
            IsLiked = item.IsLiked,
            UserFeedbackScore = item.UserFeedbackScore,
            CreatedAt = item.CreatedAt,
            LastInteractionAt = item.LastInteractionAt,
            BoatData = boatData,
            MarketAnalysis = marketAnalysis,
            RecommendationReasons = reasons,
            BoatListing = item.BoatListing != null ? new BoatListingSummaryDto
            {
                Id = item.BoatListing.Id,
                Title = item.BoatListing.Title,
                Make = item.BoatListing.Make ?? string.Empty,
                Model = item.BoatListing.Model ?? string.Empty,
                Year = item.BoatListing.Year ?? 0,
                Price = item.BoatListing.Price,
                LengthOverall = item.BoatListing.LengthOverall ?? 0m,
                MainImageUrl = item.BoatListing.MainImageUrl,
                City = item.BoatListing.City,
                State = item.BoatListing.State,
                SourceUrl = item.BoatListing.SourceUrl
            } : null
        };
    }

    private static RecommendationBoatDataDto MapBoatListingToBoatData(SemanticRecommendationItem item)
    {
        var boatData = new RecommendationBoatDataDto();
        if (item.BoatListing == null)
        {
            return boatData;
        }
        boatData.ExternalId = item.ItemId;
        boatData.Title = item.BoatListing.Title;
        boatData.Make = item.BoatListing.Make ?? string.Empty;
        boatData.Model = item.BoatListing.Model ?? string.Empty;
        boatData.Year = item.BoatListing.Year;
        boatData.Price = item.BoatListing.Price;
        boatData.Length = item.BoatListing.LengthOverall;
        boatData.Beam = item.BoatListing.Beam;
        boatData.Draft = item.BoatListing.Draft;
        boatData.BoatType = item.BoatListing.BoatType;
        boatData.HullMaterial = item.BoatListing.HullMaterial;
        boatData.EngineDetails = item.BoatListing.EngineMake;
        boatData.EngineHours = item.BoatListing.EngineHours;
        boatData.FuelType = item.BoatListing.EngineType;
        boatData.City = item.BoatListing.City;
        boatData.State = item.BoatListing.State;
        boatData.Country = item.BoatListing.Country;
        boatData.Condition = item.BoatListing.Condition;
        boatData.Description = item.BoatListing.Description;
        boatData.MainImageUrl = item.BoatListing.MainImageUrl;
        boatData.SourceUrl = item.BoatListing.SourceUrl;
        boatData.ListingDate = item.BoatListing.FirstSeenDate;
        return boatData;
    }

    private List<RecommendationReasonDto> DeserializeReasonsLegacy(string json)
    {
        try
        {
            var data = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(json) ?? new();
            return data.Select(r => new RecommendationReasonDto
            {
                ReasonType = r.GetValueOrDefault("reason_type", "")?.ToString() ?? string.Empty,
                Reason = r.GetValueOrDefault("reason", "")?.ToString() ?? string.Empty,
                Weight = Convert.ToDecimal(r.GetValueOrDefault("weight", 0)),
                Explanation = r.GetValueOrDefault("explanation", "")?.ToString()
            }).ToList();
        }
        catch (JsonException ex)
        {
            _logger.LogDebug(ex, "Failed to deserialize recommendation reasons JSON, returning empty list");
            return new List<RecommendationReasonDto>();
        }
    }
}
