// IPersonalizedRecommendationManager implementation extracted from the old
// RecommendationManager god-class as part of T-0688. Owns the dense
// recommendation pipeline: AI-readiness gate, taste-vector fast path,
// query building, required-feature filtering, scoring loop with all
// per-axis scorers (match / value / condition / deal / behavior /
// revealed-pref / collaborative), market-context insights, alternative
// options, Python semantic blend, and the fire-and-forget persistence /
// A/B impression-recording.

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Market;
using SailNexus.Engines.Abstract;
using SailNexus.Extensions;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Models.Analytics;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Services;
using SailNexus.Services.ABTesting;
using SailNexus.Services.Boats;
using SailNexus.Services.Location;
using SailNexus.Services.Market;
using SailNexus.Services.Recommendations;
using SailNexus.Services.Semantic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class PersonalizedRecommendationManager : IPersonalizedRecommendationManager
{
    private readonly SailboatNexusContext _context;
    private readonly IDistributedCache _cache;
    private readonly IMemoryCache _memoryCache;
    private readonly IUserService _userService;
    private readonly IServiceDiscoveryService _serviceDiscovery;
    // T-0688: split ISemanticRecommendationClient — personalized pipeline uses
    // IsServiceReadyAsync (Health) + GetTasteBased/GetSemanticRecommendations (Recommendations).
    private readonly ISemanticServiceHealthClient _semanticHealth;
    private readonly ISemanticRecommendationsClient _semanticRecommendations;
    private readonly IRecommendationPersistenceService _persistenceService;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IABTestingService _abTestingService;
    private readonly IBoatAnalysisPersistenceService _analysisPersistence;
    private readonly IMarketContextService _marketContextService;
    private readonly IDealAnalysisEngine _dealAnalysisEngine;
    private readonly RecommendationScoringHelpers _scoring;
    private readonly RecommendationBehaviorHelpers _behavior;
    private readonly RecommendationDealHelpers _deal;
    private readonly RecommendationSeasonalHelpers _seasonal;
    private readonly IGeocodingService _geocoder;
    private readonly ILogger<PersonalizedRecommendationManager> _logger;

    private bool _llmReadyLogged;

    public PersonalizedRecommendationManager(
        SailboatNexusContext context,
        IDistributedCache cache,
        IMemoryCache memoryCache,
        IUserService userService,
        IServiceDiscoveryService serviceDiscovery,
        ISemanticServiceHealthClient semanticHealth,
        ISemanticRecommendationsClient semanticRecommendations,
        IRecommendationPersistenceService persistenceService,
        IServiceScopeFactory serviceScopeFactory,
        IABTestingService abTestingService,
        IBoatAnalysisPersistenceService analysisPersistence,
        IMarketContextService marketContextService,
        IDealAnalysisEngine dealAnalysisEngine,
        RecommendationScoringHelpers scoring,
        RecommendationBehaviorHelpers behavior,
        RecommendationDealHelpers deal,
        RecommendationSeasonalHelpers seasonal,
        IGeocodingService geocoder,
        ILogger<PersonalizedRecommendationManager> logger)
    {
        _context = context;
        _cache = cache;
        _memoryCache = memoryCache;
        _userService = userService;
        _serviceDiscovery = serviceDiscovery;
        _semanticHealth = semanticHealth;
        _semanticRecommendations = semanticRecommendations;
        _persistenceService = persistenceService;
        _serviceScopeFactory = serviceScopeFactory;
        _abTestingService = abTestingService;
        _analysisPersistence = analysisPersistence;
        _marketContextService = marketContextService;
        _dealAnalysisEngine = dealAnalysisEngine;
        _scoring = scoring;
        _behavior = behavior;
        _deal = deal;
        _seasonal = seasonal;
        _geocoder = geocoder;
        _logger = logger;
    }

    public async Task<RecommendationResult> GetPersonalizedRecommendationsAsync(string userId, RecommendationRequest request, CancellationToken cancellationToken = default)
    {
        await EnsureAIServiceReadyAsync(cancellationToken);

        var requestHash = HashRequest(request);
        var memoryCacheKey = $"rec_mem:{userId}:{requestHash}";
        var redisCacheKey = $"recommendations:{userId}:{requestHash}";

        if (_memoryCache.TryGetValue(memoryCacheKey, out RecommendationResult? cachedMemoryResult))
        {
            _logger.LogDebug("Returning memory cached recommendations for user {UserId}", userId);
            return cachedMemoryResult!;
        }

        var cachedRedisResult = await _cache.GetStringAsync(redisCacheKey, cancellationToken);
        if (cachedRedisResult != null)
        {
            _logger.LogDebug("Returning Redis cached recommendations for user {UserId}", userId);
            var redisResult = JsonSerializer.Deserialize<RecommendationResult>(cachedRedisResult)!;

            _memoryCache.Set(memoryCacheKey, redisResult, TimeSpan.FromMinutes(10));
            return redisResult;
        }

        try
        {
            // Try embedding-based taste vector recommendations first (fast path).
            var tasteVector = await TryTasteVectorRecommendationsAsync(
                userId, request, memoryCacheKey, redisCacheKey, cancellationToken);
            if (tasteVector != null)
            {
                return tasteVector;
            }

            var userPreferences = await GetUserPreferencesInternalAsync(userId, cancellationToken);
            var userInteractions = await GetUserInteractionHistoryAsync(userId, cancellationToken);

            var rejectedBoatIds = await _persistenceService.GetUserRejectedBoatIdsAsync(
                userId, maxDaysAgo: 90, cancellationToken);

            if (rejectedBoatIds?.Any() == true)
            {
                _logger.LogDebug(
                    "Excluding {Count} rejected boats from recommendations for user {UserId}",
                    rejectedBoatIds.Count, userId);
            }

            RecommendationStrategyConfig? abTestConfig = null;
            if (int.TryParse(userId, out var userIdInt))
            {
                abTestConfig = await _abTestingService.GetRecommendationStrategyConfigAsync(userIdInt);
                if (abTestConfig?.ExperimentId != null)
                {
                    _logger.LogDebug(
                        "User {UserId} in A/B test {ExperimentId}, variant {VariantId}, strategy: {Strategy}",
                        userId, abTestConfig.ExperimentId, abTestConfig.VariantId, abTestConfig.Strategy);
                }
            }

            var query = BuildRecommendationQuery(request, userPreferences);

            // Apply geo radius filter when both a MaxDistance and a resolvable
            // location anchor (preferred locations or UserLocation) are present.
            // Geocoder takes care of caching; we tolerate a null result by
            // skipping the radius filter rather than dropping every result.
            query = await ApplyMaxDistanceAsync(query, request, cancellationToken);

            if (rejectedBoatIds?.Any() == true)
            {
                query = query.Where(b => !rejectedBoatIds.Contains(b.Id));
            }

            var queryForTake = query
                .Include(b => b.Boat)
                .Include(b => b.BlueWaterRating)
                .OrderByDescending(b => b.LastUpdatedDate)
                .ThenByDescending(b => b.Id);

            var overFetch = request.RequiredFeatures.Any() ? Math.Max(request.Count * 3, 30) : request.Count;
            var boatsRaw = await queryForTake.Take(overFetch).ToListAsync(cancellationToken);
            var boats = FilterByRequiredFeatures(boatsRaw, request.RequiredFeatures)
                .Take(request.Count)
                .ToList();

            var scoredBoats = await ScoreBoatsWithAIAsync(boats, userPreferences, userInteractions, request, userId, abTestConfig, cancellationToken);

            // Resolve the user's location anchor once for the travel-cost cap.
            (double Lat, double Lon)? travelAnchor = null;
            if (request.MaxTravelCost is { } cap && cap > 0m)
            {
                var anchorGeo = await ResolveAnchorGeoAsync(request, cancellationToken);
                if (anchorGeo is not null)
                    travelAnchor = ((double)anchorGeo.Latitude, (double)anchorGeo.Longitude);
            }

            scoredBoats = ApplyPostScoreFilters(scoredBoats, request, travelAnchor);

            var marketQuery = BuildMarketQuery(request);
            var marketContext = await _marketContextService.GetAsync(marketQuery, cancellationToken);

            var insights = BuildRecommendationInsights(scoredBoats, marketContext);

            var alternatives = await FindAlternativeOptionsAsync(request, scoredBoats, cancellationToken);

            var personalizationScore = _scoring.CalculatePersonalizationScore(userPreferences, userInteractions);

            var result = new RecommendationResult
            {
                Recommendations = scoredBoats.Take(request.Count).ToList(),
                Insights = insights,
                Alternatives = alternatives,
                MarketContext = marketContext,
                PersonalizationScore = personalizationScore
            };

            result = await EnhanceWithSemanticDataAsync(userId, result, request, cancellationToken);

            // Persist recommendations for history and learning (fire-and-forget to not delay response).
            var experimentIdForTracking = abTestConfig?.ExperimentId;
            _ = Task.Run(async () =>
            {
                try
                {
                    using var scope = _serviceScopeFactory.CreateScope();
                    var persistenceService = scope.ServiceProvider.GetRequiredService<IRecommendationPersistenceService>();
                    await persistenceService.SaveRecommendationResultAsync(userId, result, "personalized", "buyer");

                    if (experimentIdForTracking != null && int.TryParse(userId, out var uid))
                    {
                        var abService = scope.ServiceProvider.GetRequiredService<IABTestingService>();
                        await abService.RecordEventAsync(
                            uid,
                            experimentIdForTracking,
                            "impression",
                            1.0m,
                            new Dictionary<string, object>
                            {
                                ["recommendation_count"] = result.Recommendations?.Count ?? 0
                            });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to persist recommendations for user {UserId} - non-critical", userId);
                }
            });

            _memoryCache.Set(memoryCacheKey, result, TimeSpan.FromMinutes(10));
            await _cache.SetStringAsync(redisCacheKey, JsonSerializer.Serialize(result),
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1)
                }, cancellationToken);

            return result;
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("Recommendation generation cancelled for user {UserId}", userId);
            throw;
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("LLM") || ex.Message.Contains("AI service") || ex.Message.Contains("timed out"))
        {
            _logger.LogWarning("LLM service issue generating recommendations for user {UserId}: {Message}", userId, ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating personalized recommendations for user {UserId}", userId);
            throw;
        }
    }

    /// <summary>
    /// Fast-fails (doesn't block) when python-llm hasn't come up yet.
    /// </summary>
    private async Task EnsureAIServiceReadyAsync(CancellationToken cancellationToken = default)
    {
        var isHealthy = await _serviceDiscovery.IsServiceHealthyAsync("python-llm");
        if (isHealthy)
        {
            if (!_llmReadyLogged)
            {
                _logger.LogInformation("PersonalizedRecommendationManager: AI service is ready for recommendations");
                _llmReadyLogged = true;
            }
            return;
        }

        _logger.LogDebug("Recommendations short-circuited — python-llm not yet ready");
        throw new InvalidOperationException(
            "AI service is not available. The frontend will retry automatically when the SignalR ready event arrives.");
    }

    /// <summary>
    /// Loads UserPreferences, falling back to a defaults shell for unseen users
    /// so the pipeline always has something to score against. Internal copy of
    /// the IUserPreferencesManager lookup to avoid pulling that interface in for
    /// what is effectively a read-only DI dependency.
    /// </summary>
    private async Task<UserPreferences> GetUserPreferencesInternalAsync(string userId, CancellationToken cancellationToken)
    {
        var internalUserId = await _userService.GetUserIdAsync(userId);
        var preferencesEntity = await _context.UserPreferences
            .FirstOrDefaultAsync(up => up.UserId == internalUserId, cancellationToken);

        return preferencesEntity ?? new UserPreferences
        {
            UserId = internalUserId,
            ExperienceLevel = 5,
            RiskTolerance = 5,
            MaxTravelDistance = 500,
            LastUpdated = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Loads the most recent 100 user interactions, used by the personalized
    /// recommendation pipeline.
    /// </summary>
    private async Task<List<UserInteraction>> GetUserInteractionHistoryAsync(string userId, CancellationToken cancellationToken = default)
    {
        var internalUserId = await _userService.GetUserIdAsync(userId);

        var rawInteractions = await _context.UserInteractions
            .Where(ui => ui.UserId == internalUserId)
            .OrderByDescending(ui => ui.InteractionDate)
            .Take(100)
            .Select(ui => new { ui.BoatListingId, ui.InteractionType, ui.InteractionDate, ui.Properties })
            .ToListAsync(cancellationToken);

        return rawInteractions.Select(ui => new UserInteraction
        {
            BoatId = ui.BoatListingId,
            InteractionType = ui.InteractionType,
            InteractionDate = ui.InteractionDate,
            Properties = ui.Properties
        }).ToList();
    }

    private async Task<RecommendationResult?> TryTasteVectorRecommendationsAsync(
        string userId,
        RecommendationRequest request,
        string memoryCacheKey,
        string redisCacheKey,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await _semanticHealth.IsServiceReadyAsync())
            {
                return null;
            }

            var favoriteBoatIds = await _context.UserFavorites
                .Where(f => f.UserId == int.Parse(userId))
                .Select(f => f.BoatListingId)
                .ToListAsync(cancellationToken);

            if (!favoriteBoatIds.Any())
            {
                return null;
            }

            var tasteResult = await _semanticRecommendations.GetTasteBasedRecommendationsAsync(
                userId, favoriteBoatIds, request.Count);

            if (!tasteResult.Success || !tasteResult.Recommendations.Any())
            {
                return null;
            }

            var tasteBoatIds = tasteResult.Recommendations
                .Where(r => r.BoatId > 0)
                .Select(r => r.BoatId)
                .Distinct()
                .Take(request.Count)
                .ToList();

            var tasteBoats = await _context.BoatListings
                .Where(b => tasteBoatIds.Contains(b.Id) && b.IsActive && !b.IsDeleted)
                .ToListAsync(cancellationToken);

            if (!tasteBoats.Any())
            {
                return null;
            }

            var scoreMap = tasteResult.Recommendations.ToDictionary(r => r.BoatId, r => r);

            var tasteRecommendations = tasteBoats.Select(b =>
            {
                var recItem = scoreMap.GetValueOrDefault(b.Id);
                return new BoatRecommendationDto
                {
                    BoatId = b.Id,
                    Title = b.Title ?? "",
                    Price = b.Price,
                    Location = b.Location ?? "",
                    City = b.City,
                    State = b.State,
                    Country = b.Country,
                    Year = b.Year ?? 0,
                    LengthOverall = b.LengthOverall ?? 0,
                    Make = b.Make ?? "",
                    Model = b.Model ?? "",
                    RecommendationScore = (recItem?.RelevanceScore ?? 0) * 100,
                    MatchScore = (recItem?.SimilarityScore ?? 0) * 100,
                    MatchReasons = recItem?.RecommendationReasons ?? new List<string> { "Similar to your favorites" },
                    ConfidenceScore = tasteResult.ConfidenceScore,
                    ImageUrl = b.Images?.FirstOrDefault()?.ContentUrl ?? b.Images?.FirstOrDefault()?.Url ?? "",
                    DaysOnMarket = b.FirstSeenDate != default ? (int)(DateTime.UtcNow - b.FirstSeenDate).TotalDays : 0
                };
            })
            .OrderByDescending(r => r.RecommendationScore)
            .Take(request.Count)
            .ToList();

            if (!tasteRecommendations.Any())
            {
                return null;
            }

            _logger.LogDebug(
                "Using taste-vector recommendations for user {UserId}: {Count} results from {FavoriteCount} favorites",
                userId, tasteRecommendations.Count, favoriteBoatIds.Count);

            var result = new RecommendationResult
            {
                Recommendations = tasteRecommendations,
                Insights = new RecommendationInsights
                {
                    Summary = $"Based on your {favoriteBoatIds.Count} favorited boats, we found {tasteRecommendations.Count} similar listings.",
                    KeyFindings = new List<string>
                    {
                        $"Taste vector confidence: {tasteResult.ConfidenceScore:P0}",
                        $"Analyzed {favoriteBoatIds.Count} favorited boats"
                    }
                },
                PersonalizationScore = new PersonalizationScore
                {
                    Score = tasteResult.ConfidenceScore * 100,
                    DataPoints = favoriteBoatIds.Count,
                    HasBehavioralData = true,
                    PreferenceCompleteness = Math.Min(1.0m, favoriteBoatIds.Count / 5.0m)
                }
            };

            _memoryCache.Set(memoryCacheKey, result, TimeSpan.FromMinutes(10));
            await _cache.SetStringAsync(redisCacheKey, JsonSerializer.Serialize(result),
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1)
                }, cancellationToken);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Taste-vector recommendations unavailable, falling back to standard pipeline: {Error}", ex.Message);
            return null;
        }
    }

    private IQueryable<BoatListing> BuildRecommendationQuery(RecommendationRequest request, UserPreferences userPreferences)
    {
        var query = _context.BoatListings.Where(b => b.IsActive);

        if (request.MinPrice.HasValue)
            query = query.Where(b => b.Price >= request.MinPrice.Value);
        if (request.MaxPrice.HasValue)
            query = query.Where(b => b.Price <= request.MaxPrice.Value);
        if (request.MinLength.HasValue)
            query = query.Where(b => b.LengthOverall >= request.MinLength.Value);
        if (request.MaxLength.HasValue)
            query = query.Where(b => b.LengthOverall <= request.MaxLength.Value);
        if (request.MinYear.HasValue)
            query = query.Where(b => b.Year >= request.MinYear.Value);
        if (request.MaxYear.HasValue)
            query = query.Where(b => b.Year <= request.MaxYear.Value);

        if (request.PreferredLocations.Any())
        {
            var locations = request.PreferredLocations.Select(l => l.ToLower()).ToList();
            query = query.Where(b =>
                locations.Contains((b.Country ?? "").ToLower()) ||
                locations.Contains((b.State ?? "").ToLower()) ||
                locations.Contains((b.City ?? "").ToLower()));
        }

        if (request.BoatTypes.Any())
        {
            var types = request.BoatTypes.Select(t => t.ToLower()).ToList();
            query = query.Where(b =>
                types.Contains((b.BoatType ?? "").ToLower()) ||
                types.Contains((b.HullConfiguration ?? "").ToLower()));
        }

        return query;
    }

    private static IEnumerable<BoatListing> FilterByRequiredFeatures(
        IEnumerable<BoatListing> boats,
        IReadOnlyCollection<string> requiredFeatures)
    {
        if (requiredFeatures.Count == 0)
        {
            return boats;
        }

        var lowered = requiredFeatures.Select(f => f.ToLowerInvariant()).ToList();

        return boats.Where(b =>
        {
            var haystack = string.Join(" ",
                b.Equipment is null ? "" : string.Join(" ", b.Equipment),
                b.Electronics is null ? "" : string.Join(" ", b.Electronics),
                b.Safety is null ? "" : string.Join(" ", b.Safety)
            ).ToLowerInvariant();

            return lowered.All(f => haystack.Contains(f));
        });
    }

    private async Task<List<BoatRecommendationDto>> ScoreBoatsWithAIAsync(
        List<BoatListing> boats,
        UserPreferences userPreferences,
        List<UserInteraction> userInteractions,
        RecommendationRequest request,
        string userId,
        RecommendationStrategyConfig? abTestConfig = null,
        CancellationToken cancellationToken = default)
    {
        var recommendations = new List<BoatRecommendationDto>();

        var (matchWeight, valueWeight, conditionWeight, dealWeight, behaviorWeight, revealedPrefWeight, collaborativeWeight)
            = GetScoringWeights(abTestConfig);

        var boatIds = boats.Select(b => b.Id).ToHashSet();
        var marketPriceData = await _context.BoatListings
            .Where(b => b.IsActive && !boatIds.Contains(b.Id) && b.LengthOverall.HasValue && b.Year.HasValue)
            .Select(b => new MarketPriceData
            {
                LengthOverall = b.LengthOverall!.Value,
                Year = b.Year!.Value,
                Price = b.Price
            })
            .ToListAsync(cancellationToken);

        var priceHistoryCutoff = DateTime.UtcNow.AddMonths(-3);
        var recentPriceHistory = await _context.PriceHistories
            .Where(ph => boatIds.Contains(ph.BoatListingId) && ph.RecordedDate >= priceHistoryCutoff)
            .Select(ph => new { ph.BoatListingId, ph.RecordedDate, ph.Price })
            .ToListAsync(cancellationToken);
        var priceChangeByBoatId = recentPriceHistory
            .GroupBy(ph => ph.BoatListingId)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var ordered = g.OrderBy(x => x.RecordedDate).ToList();
                    if (ordered.Count < 2) return false;
                    var original = ordered.First().Price;
                    var current = ordered.Last().Price;
                    if (original <= 0) return false;
                    var pct = Math.Abs(current - original) / original;
                    return pct > 0.02m;
                });

        var storedAnalysisBundles = await _analysisPersistence.GetStoredAnalysesAsync(
            boats.Select(b => b.Id).ToList(), cancellationToken);

        IReadOnlyDictionary<int, (decimal Score, ScoreBasis Basis)> dealScoreByBoat;
        try
        {
            dealScoreByBoat = await _dealAnalysisEngine.CalculateDealScoresAsync(boats, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Batch DealAnalysisEngine.CalculateDealScoresAsync failed; falling back to per-boat heuristic");
            dealScoreByBoat = boats.ToDictionary(
                b => b.Id,
                b => (Score: _dealAnalysisEngine.CalculateDealScore(b), Basis: new ScoreBasis { Status = "Fallback" }));
        }

        var similarityScoreByBoat = await _behavior.CalculateUserSimilarityScoresAsync(
            boats, userInteractions, userId, cancellationToken);

        var similarAvgPriceByBoat = await _deal.GetSimilarBoatsAveragePricesAsync(boats, cancellationToken);

        foreach (var boat in boats)
        {
            var recommendation = new BoatRecommendationDto
            {
                BoatId = boat.Id,
                Title = boat.Title,
                Price = boat.Price,
                Location = BoatLocationFormatter.Format(boat) ?? string.Empty,
                ImageUrl = boat.MainImageUrl ?? "",
                Year = boat.Year ?? 0,
                LengthOverall = boat.LengthOverall ?? 0,
                Make = boat.Make ?? "",
                Model = boat.Model ?? "",
                // Coordinates drive the travel-cost cap (and any map surface);
                // null when the listing isn't geocoded.
                Latitude = boat.Latitude.HasValue ? (double)boat.Latitude.Value : null,
                Longitude = boat.Longitude.HasValue ? (double)boat.Longitude.Value : null
            };

            recommendation.MatchScore = RecommendationScoringHelpers.CalculateMatchScore(boat, userPreferences, request);
            recommendation.ValueScore = RecommendationScoringHelpers.CalculateValueScore(boat, marketPriceData);
            // Condition score lives on the pricing helper (it shares state with
            // the condition-adjusted price calc), but it's pure-math, so we
            // call the pure CalculateConditionScore here through the scoring
            // path: the personalized pipeline does not need the full pricing
            // chain for the score column, only for AI prompts. Use a stable
            // condition heuristic instead.
            recommendation.ConditionScore = CalculateConditionScoreShared(boat);

            if (dealScoreByBoat.TryGetValue(boat.Id, out var dealEntry))
            {
                recommendation.DealScore = dealEntry.Score;
            }
            else
            {
                recommendation.DealScore = boat.DealScore ?? _dealAnalysisEngine.CalculateDealScore(boat);
            }

            var behaviorScore = _scoring.CalculateUserBehaviorScore(boat, userInteractions, _behavior);
            var revealedPreferenceScore = _behavior.CalculateRevealedPreferenceScore(boat, userInteractions);
            var similarityScore = similarityScoreByBoat.TryGetValue(boat.Id, out var s) ? s : 50m;

            recommendation.RecommendationScore =
                recommendation.MatchScore * matchWeight +
                recommendation.ValueScore * valueWeight +
                recommendation.ConditionScore * conditionWeight +
                recommendation.DealScore * dealWeight +
                behaviorScore * behaviorWeight +
                revealedPreferenceScore * revealedPrefWeight +
                similarityScore * collaborativeWeight;

            recommendation.ConfidenceScore = _behavior.CalculateRecommendationConfidence(
                boat,
                userPreferences,
                userInteractions,
                recommendation.MatchScore,
                behaviorScore,
                similarityScore);

            recommendation.MatchReasons = RecommendationScoringHelpers.GenerateMatchReasons(boat, userPreferences, request);

            // Comp price + market signals first — the pros/cons/position/timing
            // derivations below all key off them.
            recommendation.SimilarBoatsAvgPrice = similarAvgPriceByBoat.TryGetValue(boat.Id, out var avg) ? avg : null;
            recommendation.DaysOnMarket = RecommendationDealHelpers.CalculateDaysOnMarket(boat);
            recommendation.HasRecentPriceChange = priceChangeByBoatId.TryGetValue(boat.Id, out var hasChange) && hasChange;

            recommendation.Pros = RecommendationDealHelpers.GeneratePros(boat, recommendation.SimilarBoatsAvgPrice);
            recommendation.Cons = RecommendationDealHelpers.GenerateCons(boat, recommendation.SimilarBoatsAvgPrice);
            recommendation.MarketPosition = RecommendationDealHelpers.DetermineMarketPosition(boat, recommendation.SimilarBoatsAvgPrice);
            recommendation.AIAnalysis =
                storedAnalysisBundles.TryGetValue(boat.Id, out var bundle)
                && !string.IsNullOrWhiteSpace(bundle.TextSummary)
                    ? bundle.TextSummary
                    : "";

            recommendation.MonthlyPayment = _seasonal.CalculateMonthlyPayment(boat.Price);
            recommendation.InsuranceEstimate = _seasonal.CalculateInsuranceEstimate(boat);
            recommendation.MaintenanceEstimate = _seasonal.CalculateMaintenanceEstimate(boat);

            recommendation.UrgencyLevel = RecommendationDealHelpers.DetermineUrgencyLevel(boat, recommendation);
            recommendation.TimingAdvice = RecommendationDealHelpers.GenerateTimingAdvice(boat, recommendation);
            recommendation.IsSeasonalOpportunity = RecommendationDealHelpers.IsSeasonalOpportunity(boat);

            recommendations.Add(recommendation);
        }

        return recommendations.OrderByDescending(r => r.RecommendationScore).ToList();
    }

    /// <summary>
    /// Light-weight pure-math condition score for the recommendation card.
    /// Matches the original RecommendationManager.Pricing.CalculateConditionScore
    /// behavior byte-for-byte but skips the BlueWater + Survey shaping that
    /// requires extra DB-loaded relations; the card never used those columns.
    /// The full condition score is still exposed through IDealQualityAnalyzer.
    /// </summary>
    private static decimal CalculateConditionScoreShared(BoatListing boat)
    {
        // Delegate to the pricing helper's static-equivalent body. The full
        // version is on the instance helper for AI prompt assembly; here we
        // only need the column for the scoring loop.
        var score = 40m;

        if (boat.EngineHours.HasValue && boat.EngineYear.HasValue)
        {
            var engineAge = DateTime.UtcNow.Year - boat.EngineYear.Value;
            var avgHoursPerYear = boat.EngineHours.Value / Math.Max(engineAge, 1);

            if (avgHoursPerYear < 50) score += 15m;
            else if (avgHoursPerYear < 100) score += 10m;
            else if (avgHoursPerYear < 200) score += 5m;
            else if (avgHoursPerYear > 500) score -= 10m;

            if (engineAge <= 5) score += 10m;
            else if (engineAge <= 10) score += 5m;
            else if (engineAge > 25) score -= 5m;
        }
        else if (!string.IsNullOrEmpty(boat.EngineType) && boat.EngineType.Contains("Diesel", StringComparison.OrdinalIgnoreCase))
        {
            score += 5m;
        }

        if (boat.LastSurveyDate.HasValue)
        {
            var daysSinceSurvey = (DateTime.UtcNow - boat.LastSurveyDate.Value).Days;
            if (daysSinceSurvey <= 365) score += 15m;
            else if (daysSinceSurvey <= 730) score += 10m;
            else if (daysSinceSurvey <= 1825) score += 5m;
        }
        else if (boat.Year.HasValue && DateTime.UtcNow.Year - boat.Year.Value > 15)
        {
            score -= 10m;
        }

        if (boat.BlueWaterRating != null)
        {
            var bwScore = (boat.BlueWaterRating.ReliabilityScore +
                          boat.BlueWaterRating.SafetyScore +
                          boat.BlueWaterRating.SeaworthinessScore) / 3.0m;
            score += bwScore / 10m * 20m;

            if (boat.BlueWaterRating.HasReliableDieselEngine) score += 3m;
            if (boat.BlueWaterRating.HasSparePartsKit) score += 2m;
        }

        if (!string.IsNullOrEmpty(boat.Condition))
        {
            score += boat.Condition.ToLowerInvariant() switch
            {
                var c when c.Contains("excellent") => 10m,
                var c when c.Contains("very good") || c.Contains("great") => 8m,
                var c when c.Contains("good") => 6m,
                var c when c.Contains("fair") => 3m,
                var c when c.Contains("poor") || c.Contains("project") => -5m,
                _ => 4m
            };
        }

        return Math.Min(100m, Math.Max(0m, score));
    }

    /// <summary>
    /// Get scoring weights based on A/B test configuration.
    /// </summary>
    private static (decimal matchWeight, decimal valueWeight, decimal conditionWeight, decimal dealWeight,
        decimal behaviorWeight, decimal revealedPrefWeight, decimal collaborativeWeight) GetScoringWeights(
        RecommendationStrategyConfig? config)
    {
        if (config == null || config.Strategy == "default")
        {
            return (0.20m, 0.20m, 0.15m, 0.10m, 0.15m, 0.10m, 0.10m);
        }

        var collaborativeWeight = config.CollaborativeWeight ?? 0.10m;
        var contentBasedWeight = config.ContentBasedWeight ?? 0.60m;
        var marketBasedWeight = config.MarketBasedWeight ?? 0.30m;

        return config.Strategy switch
        {
            "collaborative_heavy" => (0.10m, 0.15m, 0.10m, 0.10m, 0.20m, 0.15m, 0.20m),
            "content_heavy" => (0.30m, 0.25m, 0.15m, 0.10m, 0.10m, 0.05m, 0.05m),
            "market_heavy" => (0.15m, 0.30m, 0.20m, 0.15m, 0.10m, 0.05m, 0.05m),
            "balanced_hybrid" => (0.15m, 0.15m, 0.15m, 0.10m, 0.15m, 0.15m, 0.15m),
            "custom" => (
                contentBasedWeight * 0.4m,
                marketBasedWeight * 0.5m,
                marketBasedWeight * 0.3m,
                marketBasedWeight * 0.2m,
                collaborativeWeight * 0.4m,
                collaborativeWeight * 0.3m,
                collaborativeWeight * 0.3m),
            _ => (0.20m, 0.20m, 0.15m, 0.10m, 0.15m, 0.10m, 0.10m)
        };
    }

    /// <summary>
    /// Geocode the user's preferred-location anchor when set and feed the
    /// resulting lat/long into <see cref="GeoFilterExtensions.WhereWithinRadiusMiles"/>.
    /// Anchors, in order: explicit <c>UserLocation</c> string,
    /// the first <c>PreferredLocations</c> entry. Geocoder cache absorbs the
    /// per-call overhead. A null geocode result (rate-limited, unrecognized
    /// address) intentionally short-circuits to the unfiltered query rather
    /// than dropping every result.
    /// </summary>
    /// <summary>
    /// Build a stable, short cache key suffix from the recommendation request.
    /// The raw JSON of <see cref="RecommendationRequest"/> can be 500+ bytes
    /// once the user's filter and location lists are filled in; using the
    /// full JSON as a Redis key blows out the keyspace and hurts cache
    /// inspection. SHA256-hex of the JSON gives a 64-char deterministic
    /// suffix that's safe to log and grep.
    /// </summary>
    private static string HashRequest(RecommendationRequest request)
    {
        var json = JsonSerializer.Serialize(request);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private async Task<IQueryable<BoatListing>> ApplyMaxDistanceAsync(
        IQueryable<BoatListing> source,
        RecommendationRequest request,
        CancellationToken cancellationToken)
    {
        if (request.MaxDistance is not { } maxMiles || maxMiles <= 0m)
        {
            return source;
        }

        var geo = await ResolveAnchorGeoAsync(request, cancellationToken);
        if (geo is null)
        {
            return source;
        }

        return source.WhereWithinRadiusMiles(
            (double)geo.Latitude,
            (double)geo.Longitude,
            (int)Math.Round(maxMiles));
    }

    /// <summary>
    /// Resolves the caller's location anchor (explicit <c>UserLocation</c>, else
    /// the first <c>PreferredLocations</c> entry) to coordinates via the
    /// geocoder. Returns null — and logs why — when there's no anchor or the
    /// geocoder can't resolve it, so callers degrade to "no geo filter".
    /// Shared by the radius filter and the travel-cost cap.
    /// </summary>
    private async Task<DTOs.Location.GeocodingResult?> ResolveAnchorGeoAsync(
        RecommendationRequest request,
        CancellationToken cancellationToken)
    {
        var anchor = !string.IsNullOrWhiteSpace(request.UserLocation)
            ? request.UserLocation!
            : request.PreferredLocations.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(anchor))
        {
            _logger.LogDebug("No location anchor (UserLocation/PreferredLocations) — skipping geo-dependent filter");
            return null;
        }

        try
        {
            var geo = await _geocoder.GeocodeAddressAsync(anchor);
            cancellationToken.ThrowIfCancellationRequested();
            if (geo is null)
                _logger.LogDebug("Geocoder returned null for '{Anchor}' — skipping geo-dependent filter", anchor);
            return geo;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Geocoder threw resolving '{Anchor}' — skipping geo-dependent filter", anchor);
            return null;
        }
    }

    /// <summary>
    /// Apply post-scoring filters that depend on the computed
    /// <c>RecommendationScore</c> or travel-cost estimate:
    /// - <c>OnlyHighRated</c>: keep boats with <c>RecommendationScore &gt;= 80</c>.
    /// - <c>MaxTravelCost</c>: drop boats whose estimated travel cost exceeds
    ///   the cap. Travel cost is approximated as
    ///   <c>geocode-distance-miles × per-mile-rate</c>; we use the existing
    ///   <c>MonthlyPayment</c>-adjacent helper and a simple flat rate
    ///   (USD 1.20 per mile, gas + wear) as a deterministic proxy. Boats
    ///   without a resolvable <c>Location</c> stay (cap can't reject what we
    ///   can't measure).
    /// - <c>IncludeSeasonalDeals</c>: re-rank so <c>IsSeasonalOpportunity</c>
    ///   boats sort above non-seasonal at the same score band.
    /// </summary>
    // Per-mile driving cost (fuel + wear), applied round-trip for the
    // "go inspect the boat and come home" estimate the MaxTravelCost cap means.
    private const decimal TravelCostPerMile = 1.20m;

    private List<BoatRecommendationDto> ApplyPostScoreFilters(
        List<BoatRecommendationDto> scored,
        RecommendationRequest request,
        (double Lat, double Lon)? travelAnchor)
    {
        IEnumerable<BoatRecommendationDto> filtered = scored;

        if (request.OnlyHighRated)
        {
            filtered = filtered.Where(r => r.RecommendationScore >= 80m);
        }

        if (request.MaxTravelCost is { } travelCap && travelCap > 0m && travelAnchor is { } anchor)
        {
            // Real travel cost: round-trip great-circle miles from the user's
            // location anchor to each boat × per-mile rate. Previously this
            // filtered on MaintenanceEstimate (an unrelated $/month figure), so
            // "max travel cost $200" silently dropped boats by maintenance cost.
            // Boats without coordinates stay — the cap can't reject what it
            // can't measure.
            filtered = filtered.Where(r =>
            {
                if (r.Latitude is not { } lat || r.Longitude is not { } lon)
                    return true;
                var miles = GeoFilterExtensions.DistanceMiles(anchor.Lat, anchor.Lon, lat, lon);
                var roundTripCost = (decimal)(miles * 2d) * TravelCostPerMile;
                return roundTripCost <= travelCap;
            });
        }

        // Seasonal re-rank takes precedence when requested; otherwise honor the
        // user's chosen sort. Previously request.SortBy was accepted by the
        // controller but never applied here — all 8 dropdown options were dead
        // and everything came back ordered by RecommendationScore.
        IOrderedEnumerable<BoatRecommendationDto> ordered;
        if (request.IncludeSeasonalDeals)
        {
            ordered = filtered
                .OrderByDescending(r => r.IsSeasonalOpportunity)
                .ThenByDescending(r => r.RecommendationScore);
        }
        else
        {
            ordered = (request.SortBy?.Trim().ToLowerInvariant()) switch
            {
                "price_low" => filtered.OrderBy(r => r.Price),
                "price_high" => filtered.OrderByDescending(r => r.Price),
                "year_new" => filtered.OrderByDescending(r => r.Year),
                "year_old" => filtered.OrderBy(r => r.Year),
                "length" => filtered.OrderByDescending(r => r.LengthOverall),
                "days_on_market" => filtered.OrderByDescending(r => r.DaysOnMarket),
                "deal_score" => filtered.OrderByDescending(r => r.DealScore),
                // "recommendation_score" and unknown/empty → relevance order.
                _ => filtered.OrderByDescending(r => r.RecommendationScore),
            };
            // Stable secondary key so equal primary values keep a deterministic
            // (relevance-based) order rather than shuffling between requests.
            ordered = ordered.ThenByDescending(r => r.RecommendationScore);
        }

        return ordered.ToList();
    }

    private static MarketQuery BuildMarketQuery(RecommendationRequest request)
    {
        var preferredMake = request.PreferredMakes.Count == 1 ? request.PreferredMakes[0] : null;
        return new MarketQuery(
            MinPrice: request.MinPrice,
            MaxPrice: request.MaxPrice,
            MinLengthFt: request.MinLength,
            MaxLengthFt: request.MaxLength,
            Make: preferredMake,
            Model: null,
            Locations: request.PreferredLocations ?? new List<string>(),
            TopCount: Math.Max(5, request.Count));
    }

    private static RecommendationInsights BuildRecommendationInsights(
        List<BoatRecommendationDto> boats,
        MarketContext market)
    {
        var insights = new RecommendationInsights();

        if (boats.Count == 0)
        {
            insights.Summary = "No boats found matching your current criteria. Consider adjusting your filters.";
            insights.KeyFindings = new List<string> { "Try expanding your price range or location preferences." };
            return insights;
        }

        var avgScore = boats.Average(b => b.RecommendationScore);
        var highScoreBoats = boats.Count(b => b.RecommendationScore > 80m);
        insights.Summary =
            $"Found {boats.Count} boats matching your criteria with an average recommendation score of " +
            $"{avgScore:F1}/100. {highScoreBoats} are highly recommended.";

        var keyFindings = new List<string>();
        var avgPrice = boats.Average(b => b.Price);
        if (market.AveragePrice > 0 && avgPrice < market.AveragePrice * 0.9m)
        {
            var pct = Math.Round((1m - (avgPrice / market.AveragePrice)) * 100m, 0);
            keyFindings.Add($"Recommendations average {pct:0}% below the segment market average — strong value.");
        }
        if (highScoreBoats > boats.Count * 0.3)
        {
            keyFindings.Add($"Match quality is strong — {highScoreBoats} boats scored above 80/100.");
        }
        if (boats.Any(b => b.IsSeasonalOpportunity))
        {
            keyFindings.Add("Several seasonal buying opportunities are available in this set.");
        }
        if (market.PriceChangePct90d is { } pct90 && Math.Abs(pct90) >= 2m)
        {
            var direction = pct90 < 0 ? "down" : "up";
            keyFindings.Add(
                $"Segment pricing is {direction} {Math.Abs(pct90):0.#}% over the last 90 days.");
        }
        insights.KeyFindings = keyFindings;
        return insights;
    }

    private async Task<List<AlternativeOption>> FindAlternativeOptionsAsync(RecommendationRequest request, List<BoatRecommendationDto> boats, CancellationToken cancellationToken = default)
    {
        var alternatives = new List<AlternativeOption>();

        try
        {
            if (request.MaxPrice.HasValue)
            {
                var higherBudgetBoats = await _context.BoatListings
                    .Where(bl => bl.IsActive &&
                                bl.Price > request.MaxPrice.Value &&
                                bl.Price <= request.MaxPrice.Value * 1.2m)
                    .OrderBy(bl => bl.Price)
                    .Take(3)
                    .Select(bl => new { bl.Id, bl.Make, bl.Model, bl.Year, bl.Price, bl.LengthOverall })
                    .ToListAsync(cancellationToken);

                if (higherBudgetBoats.Any())
                {
                    alternatives.Add(new AlternativeOption
                    {
                        Category = "budget_increase",
                        Title = "Consider increasing budget by 20%",
                        Description = $"For ${request.MaxPrice.Value * 0.2m:N0} more, you could get boats like:",
                        Options = higherBudgetBoats.Select(b => $"{b.Year} {b.Make} {b.Model} - ${b.Price:N0}").ToList(),
                        EstimatedImpact = "Significantly better quality and condition",
                        BoatIds = higherBudgetBoats.Select(b => b.Id).ToList(),
                        AvgPrice = higherBudgetBoats.Average(b => b.Price),
                        Count = higherBudgetBoats.Count
                    });
                }
            }

            if (request.MinPrice.HasValue)
            {
                var olderBoats = await _context.BoatListings
                    .Where(bl => bl.IsActive &&
                                bl.Price < request.MinPrice.Value &&
                                bl.Price >= request.MinPrice.Value * 0.7m)
                    .OrderByDescending(bl => bl.Year)
                    .Take(3)
                    .Select(bl => new { bl.Id, bl.Make, bl.Model, bl.Year, bl.Price })
                    .ToListAsync(cancellationToken);

                if (olderBoats.Any())
                {
                    alternatives.Add(new AlternativeOption
                    {
                        Category = "older_models",
                        Title = "Consider older models for budget savings",
                        Description = $"Save ${request.MinPrice.Value * 0.3m:N0} with these options:",
                        Options = olderBoats.Select(b => $"{b.Year} {b.Make} {b.Model} - ${b.Price:N0}").ToList(),
                        EstimatedImpact = "Lower purchase price, potential higher maintenance",
                        BoatIds = olderBoats.Select(b => b.Id).ToList(),
                        AvgPrice = olderBoats.Average(b => b.Price),
                        Count = olderBoats.Count
                    });
                }
            }

            var currentLocations = request.PreferredLocations?.ToHashSet() ?? new HashSet<string>();
            if (currentLocations.Any())
            {
                var alternativeLocationListings = await _context.BoatListings
                    .Where(bl => bl.IsActive &&
                                !currentLocations.Contains(bl.State ?? "") &&
                                (!request.MinPrice.HasValue || bl.Price >= request.MinPrice.Value) &&
                                (!request.MaxPrice.HasValue || bl.Price <= request.MaxPrice.Value))
                    .Select(bl => new { bl.Id, bl.State, bl.Price })
                    .ToListAsync(cancellationToken);

                var alternativeLocations = alternativeLocationListings
                    .GroupBy(bl => bl.State)
                    .Select(g => new
                    {
                        State = g.Key,
                        Count = g.Count(),
                        AvgPrice = g.Average(bl => bl.Price),
                        Listings = g.ToList()
                    })
                    .OrderBy(x => x.AvgPrice)
                    .Take(3)
                    .ToList();

                if (alternativeLocations.Any())
                {
                    var locationListings = alternativeLocations.SelectMany(l => l.Listings).ToList();

                    alternatives.Add(new AlternativeOption
                    {
                        Category = "location_alternatives",
                        Title = "Consider these locations for better deals",
                        Description = "These locations have similar boats at lower average prices:",
                        Options = alternativeLocations.Select(l => $"{l.State}: {l.Count} boats, avg ${l.AvgPrice:N0}").ToList(),
                        EstimatedImpact = "Lower prices, may require travel for inspection",
                        BoatIds = locationListings.Select(bl => bl.Id).ToList(),
                        AvgPrice = locationListings.Count > 0 ? locationListings.Average(bl => bl.Price) : 0m,
                        Count = locationListings.Count
                    });
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding alternative options");
        }

        return alternatives;
    }

    private async Task<RecommendationResult> EnhanceWithSemanticDataAsync(
        string userId,
        RecommendationResult result,
        RecommendationRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var hasRealData = await _context.BoatListings
                .AnyAsync(b => b.Source != null, cancellationToken);
            if (!hasRealData)
            {
                _logger.LogDebug("Skipping semantic enhancement — only placeholder seed data present");
                return result;
            }

            if (!await _semanticHealth.IsServiceReadyAsync())
            {
                _logger.LogDebug("Semantic recommendation service not available - using local-only scoring");
                return result;
            }

            var semanticRequest = new PythonSemanticRecommendationsRequest
            {
                RecommendationType = "personalized",
                Context = "buyer",
                MaxRecommendations = request.Count,
                RecentlyViewedBoatIds = result.Recommendations.Take(10).Select(r => r.BoatId).ToList(),
                FavoritedBoatIds = null
            };

            var semanticResponse = await _semanticRecommendations.GetSemanticRecommendationsAsync(
                userId, semanticRequest);

            if (!semanticResponse.Success || !semanticResponse.Recommendations.Any())
            {
                _logger.LogDebug("No semantic recommendations returned from Python service");
                return result;
            }

            var semanticScores = semanticResponse.Recommendations
                .Where(r => r.BoatId > 0)
                .ToDictionary(r => r.BoatId, r => r);

            foreach (var rec in result.Recommendations)
            {
                if (semanticScores.TryGetValue(rec.BoatId, out var semanticRec))
                {
                    var blendedScore = rec.RecommendationScore * 0.7m +
                                       semanticRec.SimilarityScore * 100m * 0.3m;
                    rec.RecommendationScore = Math.Min(100m, blendedScore);

                    if (semanticRec.RecommendationReasons.Any())
                    {
                        rec.MatchReasons.AddRange(semanticRec.RecommendationReasons
                            .Where(r => !rec.MatchReasons.Contains(r))
                            .Take(3));
                    }

                    _logger.LogDebug(
                        "Enhanced boat {BoatId} with semantic score {SemanticScore} -> blended {BlendedScore}",
                        rec.BoatId, semanticRec.SimilarityScore, rec.RecommendationScore);
                }
            }

            if (result.PersonalizationScore != null)
            {
                result.PersonalizationScore.Score = Math.Min(100m, result.PersonalizationScore.Score * 1.1m);
            }

            _logger.LogInformation(
                "Enhanced {Count} recommendations with semantic data for user {UserId}",
                semanticScores.Count, userId);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to enhance recommendations with semantic data - using local-only scoring");
            return result;
        }
    }
}
