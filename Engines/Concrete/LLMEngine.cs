using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Engines.Abstract;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Services;
using SailNexus.Services.Configuration;
using SailNexus.Services.Integration;
using System.Text.RegularExpressions;

namespace SailNexus.Engines.Concrete
{
    public class LLMEngine : ILLMEngine
    {
        private readonly ILlmGenerationClient _llmGeneration;
        private readonly ILlmMarketAndValueClient _llmMarket;
        private readonly ILogger<LLMEngine> _logger;
        private readonly IBoatMakeProvider _boatMakeProvider;

        public LLMEngine(
            ILlmGenerationClient llmGeneration,
            ILlmMarketAndValueClient llmMarket,
            ILogger<LLMEngine> logger,
            IBoatMakeProvider boatMakeProvider)
        {
            _llmGeneration = llmGeneration ?? throw new ArgumentNullException(nameof(llmGeneration));
            _llmMarket = llmMarket ?? throw new ArgumentNullException(nameof(llmMarket));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _boatMakeProvider = boatMakeProvider ?? throw new ArgumentNullException(nameof(boatMakeProvider));
        }

        public async Task<List<BoatListing>> ScoreAndRankCandidatesAsync(
            List<BoatListing> candidateBoats,
            RecommendationRequest request,
            UserPreferences preferences)
        {
            try
            {
                if (candidateBoats == null || !candidateBoats.Any())
                {
                    _logger.LogWarning("No candidate boats provided for scoring");
                    return new List<BoatListing>();
                }

                _logger.LogInformation("Scoring and ranking {Count} candidate boats using LLM-enhanced criteria",
                    candidateBoats.Count);

                // Step 1: Generate LLM-enhanced search criteria based on user preferences
                var prompt = BuildRecommendationPrompt(request, preferences);
                var llmResult = await _llmGeneration.GenerateTextAsync(prompt, maxTokens: 1500, temperature: 0.4f);

                var llmAnalysis = llmResult.Success ? llmResult.Text : string.Empty;
                if (!llmResult.Success)
                {
                    _logger.LogWarning("LLM recommendation analysis failed: {Error}. Scoring without LLM enhancement.", llmResult.Error);
                }
                else
                {
                    _logger.LogDebug("LLM recommendation analysis: {Analysis}", llmAnalysis);
                }

                // Step 2: Extract enhanced search criteria from LLM response
                var enhancedCriteria = await ExtractRecommendationCriteriaAsync(llmAnalysis, request, preferences).ConfigureAwait(false);

                // Step 3: Score and rank candidates using LLM-extracted criteria
                var scoredCandidates = ScoreCandidatesForRecommendation(candidateBoats, request, preferences, enhancedCriteria);

                // Step 4: Return top recommendations sorted by score
                var maxResults = request.MaxResults ?? request.Count;
                var recommendations = scoredCandidates
                    .OrderByDescending(x => x.Score)
                    .Take(maxResults)
                    .Select(x => x.Listing)
                    .ToList();

                _logger.LogInformation("Scored and ranked {Count} boat recommendations from {CandidateCount} candidates",
                    recommendations.Count, candidateBoats.Count);

                return recommendations;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error scoring candidates, returning unscored list");

                // Fallback: return basic list without LLM enhancement
                return candidateBoats.Take(request.MaxResults ?? 10).ToList();
            }
        }

        /// <summary>
        /// Extract enhanced search criteria from LLM analysis response
        /// </summary>
        private async Task<RecommendationCriteria> ExtractRecommendationCriteriaAsync(string llmAnalysis, RecommendationRequest request, UserPreferences preferences)
        {
            var criteria = new RecommendationCriteria
            {
                RecommendedMakes = new List<string>(),
                RecommendedModels = new List<string>(),
                ImportantFeatures = new List<string>(),
                PriorityFactors = new List<string>()
            };

            try
            {
                // Load known makes from database (cached) for more accurate regex matching
                var knownMakes = await _boatMakeProvider.GetKnownMakesAsync().ConfigureAwait(false);
                var makesPattern = string.Join("|", knownMakes.Select(m => Regex.Escape(m)));

                var makePatterns = new[] {
                    @"recommend(?:ed|s)?.*?(?:makes?|brands?)[:\s]*([A-Z][a-zA-Z]+(?:[\s,]+[A-Z][a-zA-Z]+)*)",
                    $@"(?:{makesPattern})"
                };

                foreach (var pattern in makePatterns)
                {
                    var matches = Regex.Matches(llmAnalysis, pattern, RegexOptions.IgnoreCase);
                    foreach (Match match in matches)
                    {
                        var makes = match.Value.Split(new[] { ',', ' ', '/' }, StringSplitOptions.RemoveEmptyEntries)
                            .Where(m => m.Length > 2 && char.IsUpper(m[0]))
                            .ToList();
                        criteria.RecommendedMakes.AddRange(makes);
                    }
                }
                criteria.RecommendedMakes = criteria.RecommendedMakes.Distinct().Take(10).ToList();

                // Extract important features mentioned
                var featurePatterns = new[] {
                    @"(?:important|essential|key|critical|must-have)[:\s]*(?:features?)?[:\s]*([^.]+)",
                    @"(?:autopilot|radar|furling|windlass|davits|solar|watermaker|generator|air conditioning|refrigeration|inverter)"
                };

                foreach (var pattern in featurePatterns)
                {
                    var matches = Regex.Matches(llmAnalysis, pattern, RegexOptions.IgnoreCase);
                    foreach (Match match in matches)
                    {
                        criteria.ImportantFeatures.Add(match.Value.ToLowerInvariant());
                    }
                }
                criteria.ImportantFeatures = criteria.ImportantFeatures.Distinct().Take(15).ToList();

                // Extract size recommendation
                var sizeMatch = Regex.Match(llmAnalysis, @"(\d{2,3})\s*(?:to|-)\s*(\d{2,3})\s*(?:feet|ft|foot)", RegexOptions.IgnoreCase);
                if (sizeMatch.Success)
                {
                    if (int.TryParse(sizeMatch.Groups[1].Value, out var minSize))
                        criteria.RecommendedMinLength = minSize;
                    if (int.TryParse(sizeMatch.Groups[2].Value, out var maxSize))
                        criteria.RecommendedMaxLength = maxSize;
                }

                // Determine sailing style priority
                if (llmAnalysis.Contains("cruising", StringComparison.OrdinalIgnoreCase) ||
                    llmAnalysis.Contains("liveaboard", StringComparison.OrdinalIgnoreCase))
                {
                    criteria.PriorityFactors.Add("cruising_comfort");
                }
                if (llmAnalysis.Contains("performance", StringComparison.OrdinalIgnoreCase) ||
                    llmAnalysis.Contains("racing", StringComparison.OrdinalIgnoreCase))
                {
                    criteria.PriorityFactors.Add("performance");
                }
                if (llmAnalysis.Contains("bluewater", StringComparison.OrdinalIgnoreCase) ||
                    llmAnalysis.Contains("offshore", StringComparison.OrdinalIgnoreCase))
                {
                    criteria.PriorityFactors.Add("offshore_capability");
                }
                if (llmAnalysis.Contains("beginner", StringComparison.OrdinalIgnoreCase) ||
                    llmAnalysis.Contains("easy", StringComparison.OrdinalIgnoreCase))
                {
                    criteria.PriorityFactors.Add("ease_of_handling");
                }

                // Determine condition preference
                if (llmAnalysis.Contains("turn-key", StringComparison.OrdinalIgnoreCase) ||
                    llmAnalysis.Contains("turnkey", StringComparison.OrdinalIgnoreCase) ||
                    llmAnalysis.Contains("ready to sail", StringComparison.OrdinalIgnoreCase))
                {
                    criteria.PreferTurnkey = true;
                }
                if (llmAnalysis.Contains("project", StringComparison.OrdinalIgnoreCase) ||
                    llmAnalysis.Contains("fixer", StringComparison.OrdinalIgnoreCase))
                {
                    criteria.AcceptsProjectBoats = true;
                }

                _logger.LogDebug("Extracted criteria - Makes: {Makes}, Features: {Features}, Priorities: {Priorities}",
                    string.Join(",", criteria.RecommendedMakes),
                    string.Join(",", criteria.ImportantFeatures),
                    string.Join(",", criteria.PriorityFactors));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error extracting criteria from LLM response, using defaults");
            }

            return criteria;
        }

        /// <summary>
        /// Score candidate boats based on how well they match the enhanced criteria
        /// </summary>
        private List<(BoatListing Listing, decimal Score)> ScoreCandidatesForRecommendation(
            List<BoatListing> candidates,
            RecommendationRequest request,
            UserPreferences preferences,
            RecommendationCriteria criteria)
        {
            var scored = new List<(BoatListing Listing, decimal Score)>();

            foreach (var boat in candidates)
            {
                decimal score = 50m; // Base score

                // Price fit (0-20 points)
                if (request.MinPrice.HasValue && request.MaxPrice.HasValue)
                {
                    var priceRange = request.MaxPrice.Value - request.MinPrice.Value;
                    var targetPrice = request.MinPrice.Value + (priceRange * 0.6m); // Sweet spot at 60% of budget
                    var priceDiff = Math.Abs(boat.Price - targetPrice);
                    var priceScore = Math.Max(0, 20 - (priceDiff / priceRange * 20));
                    score += priceScore;
                }
                else if (request.MaxPrice.HasValue && boat.Price <= request.MaxPrice.Value)
                {
                    score += 15; // Within budget bonus
                }

                // Make preference (0-15 points)
                if (request.PreferredMakes?.Any() == true && !string.IsNullOrWhiteSpace(boat.Make))
                {
                    if (request.PreferredMakes.Any(m => boat.Make.Contains(m, StringComparison.OrdinalIgnoreCase)))
                    {
                        score += 15;
                    }
                }
                // LLM-recommended make bonus
                if (criteria.RecommendedMakes.Any() && !string.IsNullOrWhiteSpace(boat.Make))
                {
                    if (criteria.RecommendedMakes.Any(m => boat.Make.Contains(m, StringComparison.OrdinalIgnoreCase)))
                    {
                        score += 10;
                    }
                }

                // Location preference (0-10 points)
                if (request.PreferredLocations?.Any() == true)
                {
                    var locationMatch = request.PreferredLocations.Any(loc =>
                        (boat.State?.Contains(loc, StringComparison.OrdinalIgnoreCase) == true) ||
                        (boat.City?.Contains(loc, StringComparison.OrdinalIgnoreCase) == true) ||
                        (boat.Country?.Contains(loc, StringComparison.OrdinalIgnoreCase) == true));

                    if (locationMatch)
                    {
                        score += 10;
                    }
                }

                // Size/Length preference (0-10 points)
                if (preferences.MinLength.HasValue && preferences.MaxLength.HasValue && boat.LengthOverall.HasValue)
                {
                    if (boat.LengthOverall >= preferences.MinLength.Value && boat.LengthOverall <= preferences.MaxLength.Value)
                    {
                        score += 10;
                    }
                    else if (Math.Abs(boat.LengthOverall.Value - ((preferences.MinLength.Value + preferences.MaxLength.Value) / 2m)) < 5)
                    {
                        score += 5; // Close to ideal size
                    }
                }

                // Age/Year preference (0-10 points)
                var currentYear = DateTime.UtcNow.Year;
                var boatAge = boat.Year.HasValue ? currentYear - boat.Year.Value : 0;
                if (request.MinYear.HasValue && boat.Year >= request.MinYear.Value)
                {
                    score += 5;
                }
                if (boatAge <= 15)
                {
                    score += 5; // Newer boat bonus
                }

                // Boat type preference (0-10 points)
                if (request.BoatTypes?.Any() == true && !string.IsNullOrWhiteSpace(boat.BoatType))
                {
                    if (request.BoatTypes.Any(t => boat.BoatType.Contains(t, StringComparison.OrdinalIgnoreCase)))
                    {
                        score += 10;
                    }
                }

                // Feature matching from description (0-10 points)
                if (!string.IsNullOrWhiteSpace(boat.Description))
                {
                    var descLower = boat.Description.ToLowerInvariant();
                    var featureMatches = 0;

                    // Check required features
                    if (request.RequiredFeatures?.Any() == true)
                    {
                        featureMatches += request.RequiredFeatures.Count(f => descLower.Contains(f.ToLowerInvariant()));
                    }

                    // Check LLM-recommended features
                    featureMatches += criteria.ImportantFeatures.Count(f => descLower.Contains(f));

                    score += Math.Min(10, featureMatches * 2);
                }

                // Experience level fit (0-5 points)
                if (!string.IsNullOrWhiteSpace(request.ExperienceLevel))
                {
                    var isBeginnerFriendly = boat.LengthOverall <= 35 &&
                                            (!string.IsNullOrWhiteSpace(boat.Description) &&
                                             (boat.Description.Contains("easy", StringComparison.OrdinalIgnoreCase) ||
                                              boat.Description.Contains("simple", StringComparison.OrdinalIgnoreCase)));

                    if (request.ExperienceLevel.Equals("beginner", StringComparison.OrdinalIgnoreCase) && isBeginnerFriendly)
                    {
                        score += 5;
                    }
                    else if (request.ExperienceLevel.Equals("advanced", StringComparison.OrdinalIgnoreCase) && boat.LengthOverall > 40)
                    {
                        score += 5;
                    }
                }

                // Priority factor bonuses from LLM analysis
                if (criteria.PriorityFactors.Contains("cruising_comfort") && !string.IsNullOrWhiteSpace(boat.Description))
                {
                    if (boat.Description.Contains("cruising", StringComparison.OrdinalIgnoreCase) ||
                        boat.Description.Contains("comfortable", StringComparison.OrdinalIgnoreCase) ||
                        boat.Description.Contains("spacious", StringComparison.OrdinalIgnoreCase))
                    {
                        score += 5;
                    }
                }

                if (criteria.PriorityFactors.Contains("offshore_capability") && !string.IsNullOrWhiteSpace(boat.Description))
                {
                    if (boat.Description.Contains("bluewater", StringComparison.OrdinalIgnoreCase) ||
                        boat.Description.Contains("offshore", StringComparison.OrdinalIgnoreCase) ||
                        boat.Description.Contains("ocean", StringComparison.OrdinalIgnoreCase))
                    {
                        score += 5;
                    }
                }

                // Condition/turnkey preference
                if (criteria.PreferTurnkey && !string.IsNullOrWhiteSpace(boat.Description))
                {
                    if (boat.Description.Contains("turnkey", StringComparison.OrdinalIgnoreCase) ||
                        boat.Description.Contains("ready", StringComparison.OrdinalIgnoreCase) ||
                        boat.Description.Contains("excellent condition", StringComparison.OrdinalIgnoreCase))
                    {
                        score += 5;
                    }
                }

                // Penalize potentially problematic listings
                if (!string.IsNullOrWhiteSpace(boat.Description))
                {
                    var descLower = boat.Description.ToLowerInvariant();
                    if (descLower.Contains("needs work") || descLower.Contains("project boat") ||
                        descLower.Contains("sold as-is") || descLower.Contains("salvage"))
                    {
                        if (!criteria.AcceptsProjectBoats && !preferences.PrefersProjectBoats)
                        {
                            score -= 15;
                        }
                    }
                }

                // Active listing bonus
                if (boat.IsActive)
                {
                    score += 3;
                }

                // Normalize score to 0-100 range
                score = Math.Max(0, Math.Min(100, score));

                scored.Add((boat, score));
            }

            return scored;
        }

        /// <summary>
        /// Internal class to hold extracted recommendation criteria from LLM analysis
        /// </summary>
        private class RecommendationCriteria
        {
            public List<string> RecommendedMakes { get; set; } = new();
            public List<string> RecommendedModels { get; set; } = new();
            public List<string> ImportantFeatures { get; set; } = new();
            public List<string> PriorityFactors { get; set; } = new();
            public int? RecommendedMinLength { get; set; }
            public int? RecommendedMaxLength { get; set; }
            public bool PreferTurnkey { get; set; }
            public bool AcceptsProjectBoats { get; set; }
        }

        public async Task<BoatConditionAnalysis> AnalyzeBoatConditionFromImagesAsync(List<string> imageUrls, string description, CancellationToken cancellationToken = default)
        {
            if ((imageUrls == null || !imageUrls.Any()) && string.IsNullOrWhiteSpace(description))
            {
                throw new InvalidOperationException("Cannot analyze condition with no images and no description");
            }

            _logger.LogInformation(
                "Delegating boat condition analysis to Python LLM service ({ImageCount} images)",
                imageUrls?.Count ?? 0);

            var analysis = await _llmGeneration.AnalyzeBoatConditionFromImagesAsync(
                imageUrls ?? new List<string>(),
                description ?? string.Empty,
                cancellationToken);

            _logger.LogInformation("Boat condition analysis returned score {Score}", analysis.ConditionScore);
            return analysis;
        }

        public async Task<MarketPredictionAnalysis> GenerateMarketPredictionAsync(string make, string model, int year, decimal price, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation(
                "Delegating market prediction to Python LLM service for {Make} {Model} {Year} at ${Price}",
                make, model, year, price);

            var prediction = await _llmGeneration.GenerateMarketPredictionAsync(make, model, year, price, cancellationToken);

            _logger.LogInformation("Market prediction returned trend {Trend}", prediction.MarketTrend);
            return prediction;
        }

        public async Task<NegotiationStrategy> GenerateNegotiationStrategyAsync(BoatListing boat, decimal marketValue, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation(
                "Delegating negotiation strategy to Python LLM service for boat {BoatId} with market value ${MarketValue}",
                boat.Id, marketValue);

            var strategy = await _llmMarket.GenerateNegotiationStrategyAsync(boat, marketValue, cancellationToken);

            _logger.LogInformation("Negotiation strategy returned target price ${TargetPrice}", strategy.TargetPrice);
            return strategy;
        }

        public async Task<ListingAuthenticityScore> VerifyListingAuthenticityAsync(BoatListing boat, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation(
                "Delegating authenticity verification to Python LLM service for boat {BoatId}",
                boat.Id);

            var authenticity = await _llmMarket.VerifyListingAuthenticityAsync(boat, cancellationToken);

            _logger.LogInformation("Authenticity verification returned score {Score}", authenticity.AuthenticityScore);
            return authenticity;
        }

        public async Task<NaturalLanguageSearchResult> ProcessNaturalLanguageSearchAsync(string query, int userId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(query))
                {
                    return new NaturalLanguageSearchResult
                    {
                        OriginalQuery = "",
                        Confidence = 0,
                        ExtractedFilters = new ExtractedSearchFilters()
                    };
                }

                _logger.LogInformation("Processing natural language search query for user {UserId}: {Query}", userId, query);

                var prompt = BuildSearchProcessingPrompt(query);
                var llmResult = await _llmGeneration.GenerateTextAsync(prompt, maxTokens: 500, temperature: 0.2f);

                if (!llmResult.Success)
                {
                    _logger.LogWarning("LLM natural language search failed: {Error}", llmResult.Error);
                    return new NaturalLanguageSearchResult
                    {
                        OriginalQuery = query,
                        Confidence = 0,
                        ExtractedFilters = new ExtractedSearchFilters(),
                        SearchIntent = new SearchIntent { PrimaryGoal = "LLM unavailable" },
                        IsEstimated = true
                    };
                }

                var result = ParseSearchResult(llmResult.Text, query);

                _logger.LogInformation("Processed search query with confidence {Confidence}", result.Confidence);
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing natural language search for user {UserId}", userId);
                return new NaturalLanguageSearchResult
                {
                    OriginalQuery = query,
                    Confidence = 0,
                    ExtractedFilters = new ExtractedSearchFilters(),
                    SearchIntent = new SearchIntent { PrimaryGoal = "Error processing query" },
                    IsEstimated = true
                };
            }
        }

        public async Task<MarketValueEstimateResult> EstimateMarketValueAsync(BoatListing boat, List<BoatListing> comparableBoats, CancellationToken cancellationToken = default)
        {
            try
            {
                if (comparableBoats == null || !comparableBoats.Any())
                {
                    _logger.LogWarning(
                        "No comparable boats provided for market value estimation of boat {BoatId}",
                        boat.Id);
                    return new MarketValueEstimateResult { EstimatedValue = boat.Price * 0.95m, IsEstimated = true };
                }

                _logger.LogInformation(
                    "Delegating market value estimation to Python LLM service for boat {BoatId} ({CompCount} comparables)",
                    boat.Id, comparableBoats.Count);

                // Delegate to the tool-enabled Python endpoint. The Python side
                // runs search_market_data for additional real comparables beyond
                // what the caller supplied, then weighs all the evidence.
                var result = await _llmMarket.EstimateMarketValueAsync(boat, comparableBoats, cancellationToken);

                _logger.LogInformation(
                    "Estimated market value ${Value} for boat {BoatId}",
                    result.EstimatedValue, boat.Id);
                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error estimating market value for boat {BoatId}", boat.Id);
                // Fallback to average of comparables or 95% of asking price
                var fallback = comparableBoats?.Any() == true
                    ? comparableBoats.Average(b => b.Price)
                    : boat.Price * 0.95m;
                return new MarketValueEstimateResult { EstimatedValue = fallback, IsEstimated = true };
            }
        }

        public async Task<string> GenerateTextAsync(string prompt, int maxTokens = 300, float temperature = 0.3f, CancellationToken cancellationToken = default)
        {
            // Returns empty string on any failure so callers' null/empty
            // checks treat the response as "no text" rather than rendering
            // a fake status string as real LLM output.
            if (string.IsNullOrWhiteSpace(prompt))
            {
                return string.Empty;
            }

            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                _logger.LogDebug("Generating text with {MaxTokens} max tokens and temperature {Temperature}", maxTokens, temperature);
                var result = await _llmGeneration.GenerateTextAsync(prompt, maxTokens, temperature);

                if (!result.Success)
                {
                    _logger.LogWarning("Text generation failed: {Error}", result.Error);
                    return string.Empty;
                }

                _logger.LogDebug("Successfully generated text of length {Length}", result.Text.Length);
                return result.Text;
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Text generation cancelled for prompt (length: {Length})", prompt?.Length ?? 0);
                throw;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "LLM service unreachable during text generation");
                return string.Empty;
            }
        }

        #region Private Helper Methods

        private string BuildRecommendationPrompt(RecommendationRequest request, UserPreferences preferences)
        {
            var budget = request.MinPrice.HasValue && request.MaxPrice.HasValue
                ? $"${request.MinPrice:N0} - ${request.MaxPrice:N0}"
                : request.MaxPrice.HasValue ? $"Up to ${request.MaxPrice:N0}"
                : "Not specified";
            var length = preferences.MinLength.HasValue || preferences.MaxLength.HasValue
                ? $"{preferences.MinLength ?? 0} - {preferences.MaxLength ?? 999} feet"
                : "Any length";

            return $@"Generate sailboat recommendations for a buyer with these criteria:

Budget: {budget}
Length Preference: {length}
Preferred Locations: {string.Join(", ", request.PreferredLocations)}
Boat Types: {string.Join(", ", request.BoatTypes)}
Required Features: {string.Join(", ", request.RequiredFeatures)}
Preferred Makes: {string.Join(", ", request.PreferredMakes)}

Provide recommendations focusing on:
1. Suitable boat types and models for their needs
2. Key features to prioritize based on requirements
3. Makes/models known for reliability in their budget range
4. Size recommendations based on preferences
5. Important considerations for their specific requirements

Format as practical, actionable advice for boat selection.";
        }

        private string BuildSearchProcessingPrompt(string query)
        {
            return $@"Parse this natural language boat search query:
""{query}""

Extract and identify:
1. Boat Type: Sailboat, catamaran, motorsailer, etc.
2. Size Requirements: Length preferences or ranges
3. Price Range: Budget or price indicators
4. Location: Geographic preferences
5. Features: Specific equipment or characteristics mentioned
6. Experience Level: Beginner, intermediate, advanced indicators
7. Use Case: Cruising, racing, daysailing, liveaboard

Format response as structured data with confidence levels.
Include search intent classification and filter recommendations.";
        }

        private NaturalLanguageSearchResult ParseSearchResult(string analysisText, string originalQuery)
        {
            var filters = new ExtractedSearchFilters();

            // Extract price range from LLM response
            var priceMatches = Regex.Matches(analysisText, @"\$[\d,]+\.?\d*", RegexOptions.IgnoreCase);
            if (priceMatches.Count >= 2)
            {
                var prices = priceMatches.Select(m =>
                {
                    var priceText = m.Value.Replace("$", "").Replace(",", "");
                    return decimal.TryParse(priceText, out var p) ? p : 0m;
                }).Where(p => p > 0).OrderBy(p => p).ToList();

                if (prices.Count >= 2)
                {
                    filters.MinPrice = prices.First();
                    filters.MaxPrice = prices.Last();
                }
                else if (prices.Count == 1)
                {
                    filters.MaxPrice = prices.First();
                }
            }
            else if (priceMatches.Count == 1)
            {
                var priceText = priceMatches[0].Value.Replace("$", "").Replace(",", "");
                if (decimal.TryParse(priceText, out var singlePrice) && singlePrice > 0)
                {
                    filters.MaxPrice = singlePrice;
                }
            }

            // Extract boat types from response
            var boatTypes = new[] { "sailboat", "catamaran", "motorsailer", "ketch", "sloop", "yawl", "schooner", "cutter", "trimaran" };
            filters.BoatTypes = boatTypes
                .Where(bt => analysisText.Contains(bt, StringComparison.OrdinalIgnoreCase))
                .Select(bt => char.ToUpper(bt[0]) + bt.Substring(1))
                .ToList();

            // Extract use case / intent
            var primaryGoal = "boat_search";
            var useCase = "";
            var useCases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "cruising", "cruising" }, { "racing", "racing" }, { "daysailing", "daysailing" },
                { "liveaboard", "liveaboard" }, { "charter", "charter" }, { "fishing", "fishing" },
                { "bluewater", "bluewater_cruising" }, { "coastal", "coastal_cruising" }
            };
            foreach (var kv in useCases)
            {
                if (analysisText.Contains(kv.Key, StringComparison.OrdinalIgnoreCase))
                {
                    useCase = kv.Value;
                    primaryGoal = kv.Value;
                    break;
                }
            }
            filters.IntendedUse = useCase;

            // Extract experience level
            var experienceLevels = new[] { "beginner", "intermediate", "advanced", "experienced", "novice" };
            foreach (var level in experienceLevels)
            {
                if (analysisText.Contains(level, StringComparison.OrdinalIgnoreCase))
                {
                    filters.ExperienceLevel = level.ToLowerInvariant() switch
                    {
                        "novice" => "beginner",
                        "experienced" => "advanced",
                        _ => level.ToLowerInvariant()
                    };
                    break;
                }
            }

            // Extract confidence from response
            var confidence = ExtractConfidenceFromResponse(analysisText);

            return new NaturalLanguageSearchResult
            {
                OriginalQuery = originalQuery,
                Confidence = confidence,
                ExtractedFilters = filters,
                SearchIntent = new SearchIntent
                {
                    PrimaryGoal = primaryGoal
                }
            };
        }

        // Utility methods for parsing LLM responses (used by ParseSearchResult)
        private int ExtractConfidenceFromResponse(string text)
        {
            // Try patterns like "confidence: 85", "confidence: 0.85", "85% confident", "confidence level: high"
            var percentPattern = Regex.Match(text, @"(\d{1,3})\s*%\s*confiden", RegexOptions.IgnoreCase);
            if (percentPattern.Success && int.TryParse(percentPattern.Groups[1].Value, out var pctVal))
            {
                return Math.Max(0, Math.Min(100, pctVal));
            }

            var colonPattern = Regex.Match(text, @"confidence[:\s]+(\d+\.?\d*)", RegexOptions.IgnoreCase);
            if (colonPattern.Success && float.TryParse(colonPattern.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var colonVal))
            {
                // If value is between 0 and 1, treat as a fraction
                if (colonVal > 0 && colonVal <= 1.0f)
                    return (int)(colonVal * 100);
                if (colonVal > 1 && colonVal <= 100)
                    return (int)colonVal;
            }

            // Try word-based confidence levels
            var levelPattern = Regex.Match(text, @"confidence[:\s]*(very\s+high|high|medium|moderate|low|very\s+low)", RegexOptions.IgnoreCase);
            if (levelPattern.Success)
            {
                return levelPattern.Groups[1].Value.ToLowerInvariant().Trim() switch
                {
                    "very high" => 90,
                    "high" => 75,
                    "medium" or "moderate" => 60,
                    "low" => 35,
                    "very low" => 15,
                    _ => 50
                };
            }

            // Default: 50 (uncertain) rather than 70 (falsely confident)
            return 50;
        }

        #endregion
    }

}
