// IBoatSimilarityManager implementation extracted from the old
// RecommendationManager god-class as part of T-0688. Owns boat-to-boat
// similarity (embedding-aware with local-scoring fallback) and the
// "trending boats" feed surfaced on the dashboard.

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Location;
using SailNexus.Services.Semantic;
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class BoatSimilarityManager : IBoatSimilarityManager
{
    private readonly SailboatNexusContext _context;
    private readonly IDistributedCache _cache;
    // T-0688: split ISemanticRecommendationClient — similarity uses
    // IsServiceReadyAsync (Health) + FindSimilarByBoatIdAsync (Search).
    private readonly ISemanticServiceHealthClient _semanticHealth;
    private readonly ISemanticSearchClient _semanticSearch;
    private readonly IClusterMembershipRepository _clusterMembership;
    private readonly RecommendationSeasonalHelpers _seasonal;
    private readonly ILogger<BoatSimilarityManager> _logger;

    public BoatSimilarityManager(
        SailboatNexusContext context,
        IDistributedCache cache,
        ISemanticServiceHealthClient semanticHealth,
        ISemanticSearchClient semanticSearch,
        IClusterMembershipRepository clusterMembership,
        RecommendationSeasonalHelpers seasonal,
        ILogger<BoatSimilarityManager> logger)
    {
        _context = context;
        _cache = cache;
        _semanticHealth = semanticHealth;
        _semanticSearch = semanticSearch;
        _clusterMembership = clusterMembership;
        _seasonal = seasonal;
        _logger = logger;
    }

    public async Task<List<SimilarBoat>> FindSimilarBoatsAsync(int boatId, int count = 10, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"similarBoats:{boatId}:{count}";
        var cachedResult = await _cache.GetStringAsync(cacheKey);
        if (cachedResult != null)
        {
            _logger.LogInformation("Returning cached similar boats for boat {BoatId}", boatId);
            return JsonSerializer.Deserialize<List<SimilarBoat>>(cachedResult)!;
        }

        try
        {
            var targetBoat = await _context.BoatListings.FindAsync(boatId, cancellationToken);
            if (targetBoat == null) return new List<SimilarBoat>();

            // Try embedding-based similarity first
            try
            {
                if (await _semanticHealth.IsServiceReadyAsync())
                {
                    var queryText = RecommendationSimilarityHelpers.BuildBoatEmbeddingQuery(targetBoat);
                    var result = await _semanticSearch.FindSimilarByBoatIdAsync(boatId, queryText, count);
                    if (result.Success && result.Results.Any())
                    {
                        var embeddingBoatIds = result.Results
                            .Where(r => r.BoatId > 0 && r.BoatId != boatId)
                            .Select(r => new { r.BoatId, r.SimilarityScore })
                            .Distinct()
                            .Take(count)
                            .ToList();

                        if (embeddingBoatIds.Any())
                        {
                            var ids = embeddingBoatIds.Select(e => e.BoatId).ToList();
                            var embeddingBoats = await _context.BoatListings
                                .Where(b => ids.Contains(b.Id) && b.IsActive)
                                .ToListAsync(cancellationToken);

                            if (embeddingBoats.Any())
                            {
                                var scoreMap = embeddingBoatIds.ToDictionary(e => e.BoatId, e => e.SimilarityScore);
                                var embeddingResults = embeddingBoats.Select(b => new SimilarBoat
                                {
                                    BoatId = b.Id,
                                    Title = b.Title,
                                    Price = b.Price,
                                    SimilarityScore = scoreMap.GetValueOrDefault(b.Id, 0) * 100,
                                    PriceDifference = b.Price - targetBoat.Price,
                                    SimilarityReasons = new List<string> { "Semantic embedding similarity" },
                                    Recommendation = RecommendationSimilarityHelpers.GenerateSimilarityRecommendation(b, targetBoat,
                                        RecommendationSimilarityHelpers.CalculatePriceSimilarity(b.Price, targetBoat.Price))
                                })
                                .OrderByDescending(x => x.SimilarityScore)
                                .Take(count)
                                .ToList();

                                _logger.LogDebug("Using embedding-based similar boats for {BoatId}: {Count} results", boatId, embeddingResults.Count);

                                await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(embeddingResults),
                                    new DistributedCacheEntryOptions
                                    {
                                        AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1)
                                    });

                                return embeddingResults;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug("Embedding-based similar boats unavailable, falling back: {Error}", ex.Message);
            }

            var rawData = await _context.BoatListings
                .Where(b => b.Id != boatId && b.IsActive)
                .Select(b => new
                {
                    BoatListing = b,
                    b.Price,
                    b.LengthOverall,
                    Year = b.Year ?? 0,
                    b.Make,
                    b.Model,
                    b.Country,
                    b.State,
                    b.Equipment
                })
                .ToListAsync(cancellationToken);

            // Bulk-fetch cluster memberships for the target + every candidate
            // so the similarity scorer can apply the same-cluster bonus
            // without N+1 queries (Slice 9).
            var clusterMembershipIds = new List<int>(rawData.Count + 1) { boatId };
            clusterMembershipIds.AddRange(rawData.Select(x => x.BoatListing.Id));
            var membership = await _clusterMembership.GetClusterKeysForBoatsAsync(
                clusterMembershipIds, cancellationToken);

            var similarBoats = rawData
                .Select(x => new SimilarBoat
                {
                    BoatId = x.BoatListing.Id,
                    Title = x.BoatListing.Title,
                    Price = x.BoatListing.Price,
                    SimilarityScore = RecommendationSimilarityHelpers.CalculateTotalSimilarityScore(x, targetBoat, membership),
                    PriceDifference = x.BoatListing.Price - targetBoat.Price,
                    SimilarityReasons = RecommendationSimilarityHelpers.GenerateSimilarityReasons(x, targetBoat, membership),
                    Recommendation = RecommendationSimilarityHelpers.GenerateSimilarityRecommendation(x.BoatListing, targetBoat,
                        RecommendationSimilarityHelpers.CalculatePriceSimilarity(x.Price, targetBoat.Price))
                })
                .OrderByDescending(x => x.SimilarityScore)
                .Take(count)
                .ToList();

            await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(similarBoats),
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1)
                });

            return similarBoats;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding similar boats for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<List<BoatRecommendationDto>> GetTrendingBoatsAsync(int count = 20, CancellationToken cancellationToken = default)
    {
        try
        {
            var weekAgo = DateTime.UtcNow.AddDays(-7);

            var trendingBoats = await _context.BoatListings
                .Where(b => b.IsActive)
                .Join(_context.UserInteractions.Where(ui => ui.InteractionDate > weekAgo),
                    boat => boat.Id,
                    interaction => interaction.BoatListingId,
                    (boat, interaction) => new { BoatListing = boat, Interaction = interaction })
                .GroupBy(x => x.BoatListing)
                .Select(g => new
                {
                    BoatListing = g.Key,
                    InteractionCount = g.Count(),
                    ViewCount = g.Count(x => x.Interaction.InteractionType == "view"),
                    FavoriteCount = g.Count(x => x.Interaction.InteractionType == "favorite"),
                    CompareCount = g.Count(x => x.Interaction.InteractionType == "compare")
                })
                .OrderByDescending(x => x.InteractionCount * 1.0 + x.FavoriteCount * 3.0 + x.CompareCount * 2.0)
                .Take(count)
                .ToListAsync(cancellationToken);

            return trendingBoats.Select(tb => new BoatRecommendationDto
            {
                BoatId = tb.BoatListing.Id,
                Title = tb.BoatListing.Title,
                Price = tb.BoatListing.Price,
                Location = BoatLocationFormatter.Format(tb.BoatListing) ?? string.Empty,
                ImageUrl = tb.BoatListing.MainImageUrl ?? "",
                Year = tb.BoatListing.Year ?? 0,
                LengthOverall = tb.BoatListing.LengthOverall ?? 0,
                Make = tb.BoatListing.Make ?? "",
                Model = tb.BoatListing.Model ?? "",
                RecommendationScore = _seasonal.CalculateTrendingScore(tb.InteractionCount, tb.ViewCount, tb.FavoriteCount, tb.CompareCount),
                MatchReasons = new List<string> { "High user interest", "Trending in community", "Recently popular" },
                UrgencyLevel = tb.InteractionCount > 50 ? "high" : "medium",
                TimingAdvice = "Popular boat - consider viewing soon"
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting trending boats");
            throw;
        }
    }
}
