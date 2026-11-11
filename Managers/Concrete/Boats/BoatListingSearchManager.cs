using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Listings;
using SailNexus.Services;
using SailNexus.Services.Export;
using SailNexus.Services.Location;
using SailNexus.Services.Search;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Boats;

/// <summary>
/// Search-side reads against BoatListings: paged catalog, by-boat-model,
/// suggestions, NL search, hybrid (SQL + semantic) search, similar-boats,
/// exports, filter options. Behavior-preserving lift from
/// <c>BoatListingsManager.Search.cs</c> as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatListingSearchManager : IBoatListingSearchManager
{
    private readonly IBoatRepository _boatRepository;
    private readonly IListingRepository _listingRepository;
    private readonly ISearchFilterService _searchFilterService;
    private readonly IExportService _exportService;
    private readonly IDealAnalysisEngine _dealAnalysisEngine;
    private readonly ILLMEngine _llmEngine;
    private readonly IGeoSpatialEngine _geoSpatialEngine;
    private readonly IRecommendationEngine _recommendationEngine;
    private readonly ISemanticServiceHealthClient _semanticHealth;
    private readonly ISemanticSearchClient _semanticSearch;
    private readonly IMatchReasonBuilder _matchReasonBuilder;
    private readonly ISemanticSearchMetricsService _metricsService;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<BoatListingSearchManager> _logger;

    public BoatListingSearchManager(
        IBoatRepository boatRepository,
        IListingRepository listingRepository,
        ISearchFilterService searchFilterService,
        IExportService exportService,
        IDealAnalysisEngine dealAnalysisEngine,
        ILLMEngine llmEngine,
        IGeoSpatialEngine geoSpatialEngine,
        IRecommendationEngine recommendationEngine,
        ISemanticServiceHealthClient semanticHealth,
        ISemanticSearchClient semanticSearch,
        IMatchReasonBuilder matchReasonBuilder,
        ISemanticSearchMetricsService metricsService,
        SailboatNexusContext context,
        ILogger<BoatListingSearchManager> logger)
    {
        _boatRepository = boatRepository;
        _listingRepository = listingRepository;
        _searchFilterService = searchFilterService;
        _exportService = exportService;
        _dealAnalysisEngine = dealAnalysisEngine;
        _llmEngine = llmEngine;
        _geoSpatialEngine = geoSpatialEngine;
        _recommendationEngine = recommendationEngine;
        _semanticHealth = semanticHealth;
        _semanticSearch = semanticSearch;
        _matchReasonBuilder = matchReasonBuilder;
        _metricsService = metricsService;
        _context = context;
        _logger = logger;
    }

    public async Task<PagedResult<BoatListingDto>> GetBoatsAsync(BoatListingSearchRequest searchRequest, CancellationToken ct = default)
    {
        var query = _boatRepository.GetQueryableBoatListings().PubliclyVisible(); // S22: public catalogue only

        query = _searchFilterService.ApplyAllFilters(query, searchRequest);
        query = _searchFilterService.ApplySorting(query, searchRequest.SortBy, searchRequest.SortDirection);

        var totalCount = await query.CountAsync(ct);

        var boats = await query
            .Skip((searchRequest.Page - 1) * searchRequest.PageSize)
            .Take(searchRequest.PageSize)
            .ToListAsync(ct);

        var boatDtos = new List<BoatListingDto>();
        foreach (var boat in boats)
        {
            try
            {
                boatDtos.Add(await BoatListingMappingHelpers.MapToDtoAsync(
                    boat, searchRequest, _dealAnalysisEngine, _geoSpatialEngine, _logger));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to map listing {ListingId} ({Title}) to DTO - skipping. Make={Make}, Model={Model}, Year={Year}",
                    boat.Id, boat.Title, boat.Make, boat.Model, boat.Year);
            }
        }

        return new PagedResult<BoatListingDto>
        {
            Items = boatDtos,
            TotalCount = totalCount,
            Page = searchRequest.Page,
            PageSize = searchRequest.PageSize,
            TotalPages = (int)Math.Ceiling((double)totalCount / searchRequest.PageSize)
        };
    }

    public async Task<PagedResult<BoatListingDto>> GetListingsByBoatIdAsync(int boatId, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("Getting listings for boat model {BoatId}, page {Page}, pageSize {PageSize}", boatId, page, pageSize);

            var pagedListings = await _listingRepository.GetByBoatIdAsync(boatId, page, pageSize);

            var boatDtos = new List<BoatListingDto>();
            foreach (var boat in pagedListings.Items)
            {
                try
                {
                    var searchRequest = new BoatListingSearchRequest();
                    var dto = await BoatListingMappingHelpers.MapToDtoAsync(
                        boat, searchRequest, _dealAnalysisEngine, _geoSpatialEngine, _logger);
                    boatDtos.Add(dto);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to map listing {ListingId} to DTO in GetListingsByBoatIdAsync - skipping", boat.Id);
                }
            }

            _logger.LogDebug("Returning {Count} listings for boat model {BoatId}", boatDtos.Count, boatId);

            return new PagedResult<BoatListingDto>
            {
                Items = boatDtos,
                TotalCount = pagedListings.TotalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = pagedListings.TotalPages
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting listings for boat model {BoatId}", boatId);
            throw;
        }
    }

    public async Task<List<SearchSuggestionDto>> GetSearchSuggestionsAsync(string query, CancellationToken ct = default)
    {
        var suggestions = new List<SearchSuggestionDto>();
        var queryable = _boatRepository.GetQueryableBoatListings().PubliclyVisible();

        var makes = await queryable.Where(b => b.Make.ToLower().Contains(query.ToLower()))
            .Select(b => b.Make)
            .Distinct()
            .Take(5)
            .ToListAsync(ct);
        suggestions.AddRange(makes.Select(m => new SearchSuggestionDto { Text = m, Type = "make" }));

        var models = await queryable.Where(b => b.Model.ToLower().Contains(query.ToLower()))
            .Select(b => b.Model)
            .Distinct()
            .Take(5)
            .ToListAsync(ct);
        suggestions.AddRange(models.Select(m => new SearchSuggestionDto { Text = m, Type = "model" }));

        return suggestions;
    }

    public async Task<NaturalLanguageSearchResult> ProcessNaturalLanguageSearchAsync(string query, string userId, CancellationToken ct = default)
    {
        var userIdInt = Math.Abs(userId.GetHashCode());

        var llmTask = _llmEngine.ProcessNaturalLanguageSearchAsync(query, userIdInt);

        Task<PythonSemanticSearchResponse?> semanticTask = Task.FromResult<PythonSemanticSearchResponse?>(null);
        try
        {
            if (await _semanticHealth.IsServiceReadyAsync())
            {
                semanticTask = _semanticSearch.SemanticSearchAsync(query, null, 10)!;
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Semantic search service unavailable for NL query, skipping: {Error}", ex.Message);
        }

        var result = await llmTask;

        try
        {
            var semanticResult = await semanticTask;
            if (semanticResult?.Success == true && semanticResult.Results.Any())
            {
                result.SemanticSearchUsed = true;
                result.SemanticConfidence = semanticResult.Results.Average(r => r.SimilarityScore) * 100;
                result.SemanticResults = semanticResult.Results.Select(r => new SemanticSearchResultItem
                {
                    BoatId = r.BoatId,
                    SimilarityScore = r.SimilarityScore,
                    Title = r.Title,
                    Make = r.Make,
                    Model = r.Model,
                    Year = r.Year,
                    Price = r.Price,
                    Location = r.Location,
                    ImageUrl = r.ImageUrl
                }).ToList();
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Semantic search augmentation failed for NL query: {Error}", ex.Message);
        }

        return result;
    }

    public async Task<List<BoatListingDto>> GetSimilarBoatsAsync(int boatId, CancellationToken ct = default)
    {
        try
        {
            var sourceBoat = await _listingRepository.GetByIdAsync(boatId);
            if (sourceBoat == null || !ListingVisibility.IsVisibleTo(sourceBoat, ListingViewer.Anonymous))
            {
                return new List<BoatListingDto>();
            }

            // Try embedding-based similarity first (graceful degradation)
            try
            {
                if (await _semanticHealth.IsServiceReadyAsync())
                {
                    var queryText = BoatListingMappingHelpers.BuildBoatQueryText(sourceBoat);
                    var semanticResult = await _semanticSearch.FindSimilarByBoatIdAsync(boatId, queryText, 10);
                    if (semanticResult.Success && semanticResult.Results.Any())
                    {
                        var semanticBoatIds = semanticResult.Results
                            .Where(r => r.BoatId > 0 && r.BoatId != boatId)
                            .Select(r => r.BoatId)
                            .Distinct()
                            .Take(10)
                            .ToList();

                        if (semanticBoatIds.Any())
                        {
                            var semanticBoats = await _context.BoatListings
                                .Include(b => b.Images)
                                .Where(b => semanticBoatIds.Contains(b.Id) && b.IsActive)
                                .PubliclyVisible()
                                .ToListAsync(ct);

                            if (semanticBoats.Any())
                            {
                                _logger.LogDebug("Using embedding-based similar boats for {BoatId}: {Count} results", boatId, semanticBoats.Count);
                                return semanticBoats.Select(b => new BoatListingDto
                                {
                                    Id = b.Id,
                                    Title = b.Title,
                                    Make = b.Make,
                                    Model = b.Model,
                                    Year = b.Year,
                                    Price = b.Price,
                                    LengthOverall = b.LengthOverall,
                                    Beam = b.Beam,
                                    Draft = b.Draft,
                                    HullMaterial = b.HullMaterial,
                                    RigType = b.RigType,
                                    Condition = b.Condition,
                                    City = b.City,
                                    State = b.State,
                                    Country = b.Country,
                                    MainImageUrl = b.Images?.FirstOrDefault(i => i.IsPrimary && i.IsStored)?.ContentUrl
                                        ?? b.Images?.FirstOrDefault(i => i.IsStored)?.ContentUrl
                                        ?? b.Images?.FirstOrDefault(i => i.IsPrimary && string.IsNullOrEmpty(i.StorageError))?.Url
                                        ?? b.Images?.FirstOrDefault(i => string.IsNullOrEmpty(i.StorageError))?.Url,
                                    Currency = "USD",
                                    Source = "Semantic Similar",
                                    SourceUrl = $"/boats/{b.Id}",
                                    ImageUrls = b.Images?.Select(i => i.ContentUrl ?? i.Url).ToList() ?? new List<string>(),
                                    DateAdded = b.FirstSeenDate,
                                    DateUpdated = b.LastUpdatedDate,
                                    LastUpdatedDate = b.LastUpdatedDate
                                }).ToList();
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug("Embedding-based similar boats unavailable, falling back: {Error}", ex.Message);
            }

            // Fall back to existing field-matching logic with pre-filtered candidates
            var minYear = sourceBoat.Year.HasValue ? sourceBoat.Year.Value - 10 : (int?)null;
            var maxYear = sourceBoat.Year.HasValue ? sourceBoat.Year.Value + 10 : (int?)null;
            var minPrice = sourceBoat.Price > 0 ? sourceBoat.Price * 0.5m : (decimal?)null;
            var maxPrice = sourceBoat.Price > 0 ? sourceBoat.Price * 1.5m : (decimal?)null;

            var candidateBoats = await _listingRepository.GetByCriteriaAsync(
                minPrice: minPrice,
                maxPrice: maxPrice,
                minYear: minYear,
                maxYear: maxYear,
                make: sourceBoat.Make,
                take: 200);
            var similarBoats = _recommendationEngine.FindSimilarBoats(sourceBoat, candidateBoats, 10);

            return similarBoats.Select(b => new BoatListingDto
            {
                Id = b.Id,
                Title = b.Title,
                Make = b.Make,
                Model = b.Model,
                Year = b.Year,
                Price = b.Price,
                LengthOverall = b.LengthOverall,
                Beam = b.Beam,
                Draft = b.Draft,
                HullMaterial = b.HullMaterial,
                RigType = b.RigType,
                Condition = b.Condition,
                City = b.City,
                State = b.State,
                Country = b.Country,
                MainImageUrl = b.Images?.FirstOrDefault(i => i.IsPrimary && i.IsStored)?.ContentUrl
                    ?? b.Images?.FirstOrDefault(i => i.IsStored)?.ContentUrl
                    ?? b.Images?.FirstOrDefault(i => i.IsPrimary && string.IsNullOrEmpty(i.StorageError))?.Url
                    ?? b.Images?.FirstOrDefault(i => string.IsNullOrEmpty(i.StorageError))?.Url,
                Currency = "USD",
                Source = "Similar Boats",
                SourceUrl = $"/boats/{b.Id}",
                ImageUrls = b.Images?.Select(i => i.ContentUrl ?? i.Url).ToList() ?? new List<string>(),
                DateAdded = b.FirstSeenDate,
                DateUpdated = b.LastUpdatedDate,
                LastUpdatedDate = b.LastUpdatedDate
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting similar boats for boat {BoatId}", boatId);
            throw;
        }
    }

    public async Task<HybridSearchResponse> HybridSearchAsync(HybridSearchRequest request, CancellationToken ct = default)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            // STEP 1: LLM filter extraction.
            NaturalLanguageSearchResult? nlResult = null;
            if (!string.IsNullOrWhiteSpace(request.Query))
            {
                try
                {
                    nlResult = await _llmEngine.ProcessNaturalLanguageSearchAsync(request.Query, userId: 0);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "LLM filter extraction failed for hybrid search query '{Query}'; continuing with raw query only",
                        request.Query);
                }
            }

            // STEP 2: Merge LLM-extracted filters with user-explicit filters (user always wins).
            var baseFilters = request.StructuredFilters ?? new BoatListingSearchRequest();
            var mergedFilters = FilterMerger.Merge(
                baseFilters,
                nlResult?.ExtractedFilters,
                request.ExcludedExtractedFields);

            // STEP 3: Compute dynamic semantic weight.
            var semanticWeight = ComputeDynamicWeight(request.SemanticWeight, nlResult, request.Query);

            // STEP 4: Parallel SQL + semantic search.
            var sqlTask = GetSqlSearchResultsAsync(request.Query, mergedFilters, request.MaxResults);
            var semanticFilters = BuildPythonFiltersFromMerged(mergedFilters);
            var semanticTask = GetSemanticSearchResultsAsync(request.Query, semanticFilters, request.MaxResults);

            await Task.WhenAll(sqlTask, semanticTask);

            var sqlResults = await sqlTask;
            // S22 (FIND-085): the vector index is not trusted for visibility.
            var semanticHits = await semanticTask;
            var publicIds = await _context.BoatListings.PublicIdsAmongAsync(semanticHits.Select(r => r.BoatId), ct);
            var semanticResults = semanticHits.Where(r => publicIds.Contains(r.BoatId)).ToList();

            // STEP 5: Reciprocal rank fusion.
            var mergedResults = MergeWithReciprocalRankFusion(
                sqlResults, semanticResults, semanticWeight, request.MaxResults);

            // STEP 6: Annotate with deterministic match-reason tags.
            _matchReasonBuilder.Annotate(mergedResults, mergedFilters, nlResult?.ExtractedFilters);

            // STEP 7: Health check.
            var semanticAvailable = semanticResults.Count > 0 || await _semanticHealth.IsServiceReadyAsync();

            sw.Stop();

            // STEP 8: Best-effort telemetry.
            long? searchEventId = null;
            try
            {
                var extractedJson = nlResult?.ExtractedFilters != null
                    ? System.Text.Json.JsonSerializer.Serialize(nlResult.ExtractedFilters)
                    : null;
                searchEventId = await _metricsService.RecordSearchEventAsync(new SailNexus.Models.Analytics.SemanticSearchEvent
                {
                    Query = request.Query ?? "",
                    ExtractedFiltersJson = extractedJson,
                    Confidence = nlResult?.Confidence ?? 0,
                    SqlResultCount = sqlResults.Count,
                    SemanticResultCount = semanticResults.Count,
                    TotalResultCount = mergedResults.Count,
                    SemanticWeight = semanticWeight,
                    SearchTimeMs = sw.ElapsedMilliseconds
                });
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Failed to persist SemanticSearchEvent (non-fatal)");
            }

            return new HybridSearchResponse
            {
                Results = mergedResults,
                TotalCount = mergedResults.Count,
                Page = request.Page,
                PageSize = request.PageSize,
                Query = request.Query,
                SemanticWeight = semanticWeight,
                SqlResultCount = sqlResults.Count,
                SemanticResultCount = semanticResults.Count,
                SearchTimeMs = sw.ElapsedMilliseconds,
                ExtractedFilters = nlResult?.ExtractedFilters,
                SearchIntent = nlResult?.SearchIntent,
                InterpretationConfidence = nlResult?.Confidence ?? 0,
                SemanticSearchAvailable = semanticAvailable,
                SearchEventId = searchEventId
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error performing hybrid search for query '{Query}'", request.Query);
            throw;
        }
    }

    /// <summary>
    /// Pick a semantic-vs-SQL weight based on LLM confidence and query shape.
    /// </summary>
    private static decimal ComputeDynamicWeight(
        decimal? explicitWeight,
        NaturalLanguageSearchResult? nlResult,
        string query)
    {
        if (explicitWeight.HasValue)
        {
            return Math.Clamp(explicitWeight.Value, 0.1m, 0.9m);
        }

        // Exact-model-match queries ("Catalina 34 Florida") — trust SQL more.
        if (!string.IsNullOrWhiteSpace(query)
            && System.Text.RegularExpressions.Regex.IsMatch(
                query,
                @"^[A-Z][a-zA-Z]+\s+\d{2,3}(\s|$)"))
        {
            return 0.35m;
        }

        // High-confidence, feature-heavy queries — trust semantic more.
        if (nlResult != null && nlResult.Confidence >= 80)
        {
            var featureKeywords = new[] { "liveaboard", "bluewater", "cruising", "racing", "family", "solo", "offshore", "coastal" };
            var hasFeature = featureKeywords.Any(k =>
                query.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
            if (hasFeature) return 0.65m;
        }

        return 0.5m;
    }

    /// <summary>
    /// Translate merged BoatListingSearchRequest into the Python semantic filter DTO.
    /// </summary>
    private static PythonSemanticSearchFilters? BuildPythonFiltersFromMerged(BoatListingSearchRequest merged)
    {
        var hasAny =
            merged.MinPrice.HasValue || merged.MaxPrice.HasValue
            || merged.MinYear.HasValue || merged.MaxYear.HasValue
            || merged.MinLength.HasValue || merged.MaxLength.HasValue
            || (merged.Makes != null && merged.Makes.Count > 0)
            || !string.IsNullOrEmpty(merged.State)
            || (merged.Conditions != null && merged.Conditions.Count > 0);
        if (!hasAny) return null;

        var filters = new PythonSemanticSearchFilters
        {
            MinPrice = merged.MinPrice,
            MaxPrice = merged.MaxPrice,
            MinYear = merged.MinYear,
            MaxYear = merged.MaxYear,
            MinLength = merged.MinLength,
            MaxLength = merged.MaxLength,
            Condition = merged.Conditions?.FirstOrDefault()
        };

        if (merged.Makes != null && merged.Makes.Count > 0)
        {
            filters.Makes = merged.Makes.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        if (!string.IsNullOrEmpty(merged.State))
        {
            filters.States = new List<string> { merged.State };
        }

        return filters;
    }

    private async Task<List<HybridSearchResultItem>> GetSqlSearchResultsAsync(
        string query,
        BoatListingSearchRequest mergedFilters,
        int maxResults)
    {
        var searchRequest = mergedFilters;
        if (!string.IsNullOrEmpty(query) && string.IsNullOrEmpty(searchRequest.Query))
        {
            searchRequest.Query = query;
        }
        searchRequest.Page = 1;
        searchRequest.PageSize = maxResults;

        var pagedResult = await GetBoatsAsync(searchRequest);
        return pagedResult.Items.Select((b, index) => new HybridSearchResultItem
        {
            BoatId = b.Id,
            Title = b.Title,
            Make = b.Make,
            Model = b.Model,
            Year = b.Year,
            Price = b.Price,
            LengthOverall = b.LengthOverall,
            Location = BoatLocationFormatter.Format(b.City, b.State),
            ImageUrl = b.ImageUrls?.FirstOrDefault(),
            Condition = b.Condition,
            SqlRank = index + 1,
            Source = "SQL"
        }).ToList();
    }

    private async Task<List<HybridSearchResultItem>> GetSemanticSearchResultsAsync(
        string query,
        PythonSemanticSearchFilters? filters,
        int maxResults)
    {
        try
        {
            if (!await _semanticHealth.IsServiceReadyAsync())
                return new List<HybridSearchResultItem>();

            var result = await _semanticSearch.SemanticSearchAsync(query, filters, maxResults);
            if (!result.Success)
                return new List<HybridSearchResultItem>();

            return result.Results.Select((r, index) => new HybridSearchResultItem
            {
                BoatId = r.BoatId,
                Title = r.Title,
                Make = r.Make,
                Model = r.Model,
                Year = r.Year,
                Price = r.Price,
                Location = r.Location,
                ImageUrl = r.ImageUrl,
                SemanticRank = index + 1,
                SemanticSimilarity = r.SimilarityScore,
                Source = "Semantic"
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Semantic search failed in hybrid mode: {Error}", ex.Message);
            return new List<HybridSearchResultItem>();
        }
    }

    private static List<HybridSearchResultItem> MergeWithReciprocalRankFusion(
        List<HybridSearchResultItem> sqlResults,
        List<HybridSearchResultItem> semanticResults,
        decimal semanticWeight,
        int maxResults)
    {
        const int k = 60; // RRF constant
        var sqlWeight = 1.0m - semanticWeight;
        var scores = new Dictionary<int, (HybridSearchResultItem Item, decimal Score)>();

        foreach (var item in sqlResults)
        {
            var rrfScore = sqlWeight / (k + (item.SqlRank ?? sqlResults.Count));
            scores[item.BoatId] = (item, rrfScore);
        }

        foreach (var item in semanticResults)
        {
            var rrfScore = semanticWeight / (k + (item.SemanticRank ?? semanticResults.Count));

            if (scores.TryGetValue(item.BoatId, out var existing))
            {
                existing.Item.SemanticRank = item.SemanticRank;
                existing.Item.SemanticSimilarity = item.SemanticSimilarity;
                existing.Item.Source = "Both";
                scores[item.BoatId] = (existing.Item, existing.Score + rrfScore);
            }
            else
            {
                scores[item.BoatId] = (item, rrfScore);
            }
        }

        return scores.Values
            .OrderByDescending(x => x.Score)
            .Take(maxResults)
            .Select(x =>
            {
                x.Item.HybridScore = x.Score;
                return x.Item;
            })
            .ToList();
    }

    public async Task<byte[]> ExportSearchResultsAsync(ExportRequest request, CancellationToken ct = default)
    {
        var query = _boatRepository.GetQueryableBoatListings().PubliclyVisible();
        query = _searchFilterService.ApplyAllFilters(query, request.SearchRequest);

        var boats = await query
            .Take(1000) // Limit exports to 1000 boats
            .ToListAsync(ct);

        return await _exportService.ExportBoatsAsync(boats, request.Format);
    }

    public async Task<FilterOptionsDto> GetFilterOptionsAsync(CancellationToken ct = default)
    {
        try
        {
            var query = _boatRepository.GetQueryableBoatListings()
                .PubliclyVisible()
                .Include(b => b.Boat);

            var filterOptions = new FilterOptionsDto();

            filterOptions.Makes = await query
                .Where(b => !string.IsNullOrEmpty(b.Make))
                .Select(b => b.Make!)
                .Distinct()
                .OrderBy(m => m)
                .ToListAsync(ct);

            filterOptions.Categories = await query
                .Where(b => !string.IsNullOrEmpty(b.BoatType))
                .Select(b => b.BoatType!)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync(ct);

            // Conditions normalized to canonical categories only
            var standardConditions = new[] { "New", "Excellent", "Good", "Fair", "Poor" };
            var rawConditions = await query
                .Where(b => !string.IsNullOrEmpty(b.Condition))
                .Select(b => b.Condition!)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync(ct);
            filterOptions.Conditions = rawConditions
                .Where(c => standardConditions.Any(sc => sc.Equals(c, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            if (!filterOptions.Conditions.Any())
                filterOptions.Conditions = standardConditions.ToList();

            var cities = await query
                .Where(b => !string.IsNullOrEmpty(b.City))
                .Select(b => b.City!)
                .Distinct()
                .ToListAsync(ct);
            var states = await query
                .Where(b => !string.IsNullOrEmpty(b.State))
                .Select(b => b.State!)
                .Distinct()
                .ToListAsync(ct);
            filterOptions.Locations = cities.Concat(states).Distinct().OrderBy(l => l).ToList();

            filterOptions.Designers = await query
                .Where(b => b.Boat != null && !string.IsNullOrEmpty(b.Boat.Designer))
                .Select(b => b.Boat.Designer!)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync(ct);

            filterOptions.Builders = await query
                .Where(b => b.Boat != null && !string.IsNullOrEmpty(b.Boat.Builder))
                .Select(b => b.Boat.Builder!)
                .Distinct()
                .OrderBy(b => b)
                .ToListAsync(ct);

            filterOptions.KeelTypes = await query
                .Where(b => !string.IsNullOrEmpty(b.KeelType))
                .Select(b => b.KeelType!)
                .Distinct()
                .OrderBy(k => k)
                .ToListAsync(ct);

            filterOptions.RigTypes = await query
                .Where(b => !string.IsNullOrEmpty(b.RigType))
                .Select(b => b.RigType!)
                .Distinct()
                .OrderBy(r => r)
                .ToListAsync(ct);

            var prices = await query
                .Where(b => b.Price > 0)
                .Select(b => b.Price)
                .ToListAsync(ct);

            if (prices.Any())
            {
                filterOptions.PriceRange = new PriceRangeDto
                {
                    Min = prices.Min(),
                    Max = prices.Max(),
                    Average = prices.Average(),
                    Median = BoatListingMappingHelpers.GetMedian(prices)
                };
            }

            var years = await query
                .Where(b => b.Year.HasValue)
                .Select(b => b.Year!.Value)
                .ToListAsync(ct);

            if (years.Any())
            {
                filterOptions.YearRange = new YearRangeDto
                {
                    Min = years.Min(),
                    Max = years.Max(),
                    MostCommon = years.GroupBy(y => y)
                        .OrderByDescending(g => g.Count())
                        .First().Key
                };
            }

            var lengths = await query
                .Where(b => b.LengthOverall.HasValue && b.LengthOverall > 0)
                .Select(b => b.LengthOverall!.Value)
                .ToListAsync(ct);

            if (lengths.Any())
            {
                filterOptions.LengthRange = new LengthRangeDto
                {
                    Min = lengths.Min(),
                    Max = lengths.Max(),
                    Average = lengths.Average()
                };
            }

            return filterOptions;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving filter options");
            throw;
        }
    }
}
