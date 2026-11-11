using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Llm;
using SailNexus.DTOs.Market;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.Listings;
using System.Text;
using System.Text.Json;

namespace SailNexus.Services.Integration;

/// <summary>
/// Implementation of <see cref="ILlmMarketAndValueClient"/>. Replaces the
/// MarketAndValue slice of the old PythonLlmClient god partial.
/// </summary>
public class LlmMarketAndValueClient : ILlmMarketAndValueClient
{
    private readonly PythonLlmClientHttp _http;
    private readonly ILogger<LlmMarketAndValueClient> _logger;

    public LlmMarketAndValueClient(
        PythonLlmClientHttp http,
        ILogger<LlmMarketAndValueClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<MarketNarrative?> GenerateMarketContextNarrativeAsync(
        MarketStatistics statistics,
        MarketQuery filters,
        IReadOnlyList<BoatListing>? recentTopListings,
        CancellationToken cancellationToken)
    {
        if (!await _http.IsLlmServiceReadyAsync())
        {
            _logger.LogDebug("LLM service not ready - market context narrative unavailable");
            return null;
        }

        var config = await _http.GetConfigAsync();
        var timeoutSeconds = config.MarketContextTimeoutSeconds;

        var body = new
        {
            statistics = SerializeStatisticsForPython(statistics),
            filters = SerializeFiltersForPython(filters),
            recent_top_listings = recentTopListings is null
                ? Array.Empty<object>()
                : recentTopListings.Take(10).Select(SerializeListingForPython).ToArray(),
        };

        var json = JsonSerializer.Serialize(body);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var request = _http.CreateRequestWithAuth(
            HttpMethod.Post,
            "/api/v1/llm/market-context-narrative",
            content,
            capability: LlmCapability.TextGeneration,
            priority: RequestPriority.Interactive,
            deadlineMs: timeoutSeconds * 1000);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

        HttpResponseMessage response;
        try
        {
            response = await _http.HttpClient.SendAsync(request, cts.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Market context narrative timed out after {Seconds}s", timeoutSeconds);
            return null;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Market context narrative request failed");
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogWarning(
                "Market context narrative returned {Status}: {Body}",
                (int)response.StatusCode, err);
            return null;
        }

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        return ParseMarketNarrative(responseBody, _logger);
    }

    private static object SerializeStatisticsForPython(MarketStatistics stats) => new
    {
        total_active_listings = stats.TotalActiveListings,
        average_price = stats.AveragePrice,
        median_price = stats.MedianPrice,
        p25_price = stats.P25Price,
        p75_price = stats.P75Price,
        min_price = stats.MinPrice,
        max_price = stats.MaxPrice,
        average_days_on_market = stats.AverageDaysOnMarket,
        median_days_on_market = stats.MedianDaysOnMarket,
        price_change_pct_30d = stats.PriceChangePct30d,
        price_change_pct_90d = stats.PriceChangePct90d,
        new_listings_last_30d = stats.NewListingsLast30d,
        new_listings_prior_period = stats.NewListingsPriorPeriod,
        inventory_change_pct_30d = stats.InventoryChangePct30d,
        price_drops_last_30d = stats.PriceDropsLast30d,
        listings_sold_last_30d = stats.ListingsSoldLast30d,
        sales_velocity_per_month = stats.SalesVelocityPerMonth,
        top_locations = stats.TopLocations.Select(l => new
        {
            location = l.Location,
            count = l.Count,
            average_price = l.AveragePrice,
            median_days_on_market = l.MedianDaysOnMarket,
        }),
        top_make_models = stats.TopMakeModels.Select(m => new
        {
            make = m.Make,
            model = m.Model,
            count = m.Count,
            median_price = m.MedianPrice,
            price_change_pct_90d = m.PriceChangePct90d,
        }),
        demand = new
        {
            score = stats.Demand.Score,
            total_views_last_30d = stats.Demand.TotalViewsLast30d,
            total_favorites_last_30d = stats.Demand.TotalFavoritesLast30d,
            broker_inquiries_last_30d = stats.Demand.BrokerInquiriesLast30d,
            showing_requests_last_30d = stats.Demand.ShowingRequestsLast30d,
            financing_inquiries_last_30d = stats.Demand.FinancingInquiriesLast30d,
        },
        segment_key = stats.SegmentKey,
        data_point_count = stats.DataPointCount,
        computed_at_utc = stats.ComputedAtUtc,
    };

    private static object SerializeFiltersForPython(MarketQuery q) => new
    {
        min_price = q.MinPrice,
        max_price = q.MaxPrice,
        min_length_ft = q.MinLengthFt,
        max_length_ft = q.MaxLengthFt,
        make = q.Make,
        model = q.Model,
        locations = q.Locations,
        top_count = q.TopCount,
    };

    private static object SerializeListingForPython(BoatListing b) => new
    {
        id = b.Id,
        make = b.Make,
        model = b.Model,
        year = b.Year,
        price = b.Price,
        length_ft = b.LengthOverall,
        location = string.Join(", ", new[] { b.City, b.State, b.Country }
            .Where(x => !string.IsNullOrWhiteSpace(x))),
        days_on_market = (int)(DateTime.UtcNow - b.FirstSeenDate).TotalDays,
    };

    private static MarketNarrative? ParseMarketNarrative(string responseBody, ILogger logger)
    {
        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            var root = doc.RootElement;

            return new MarketNarrative(
                Verdict: root.TryGetProperty("verdict", out var v) && v.ValueKind == JsonValueKind.String
                    ? v.GetString() ?? "balanced"
                    : "balanced",
                HotnessScore: PythonLlmJsonHelpers.TryGetDecimal(root, "hotness_score"),
                Headline: PythonLlmJsonHelpers.TryGetString(root, "headline"),
                Summary: PythonLlmJsonHelpers.TryGetString(root, "summary"),
                Insights: PythonLlmJsonHelpers.ReadStringArray(root, "insights"),
                BuyingTips: PythonLlmJsonHelpers.ReadStringArray(root, "buying_tips"),
                RedFlags: PythonLlmJsonHelpers.ReadStringArray(root, "red_flags"),
                BestBuyingWindow: PythonLlmJsonHelpers.TryGetString(root, "best_buying_window"),
                SeasonalFactors: PythonLlmJsonHelpers.TryGetString(root, "seasonal_factors"),
                InventoryLevelLabel: PythonLlmJsonHelpers.TryGetString(root, "inventory_level_label"),
                DemandIndicatorsLabel: PythonLlmJsonHelpers.TryGetString(root, "demand_indicators_label"),
                PriceTrendLabel: PythonLlmJsonHelpers.TryGetString(root, "price_trend_label"),
                Caveats: PythonLlmJsonHelpers.ReadStringArray(root, "caveats"),
                Confidence: PythonLlmJsonHelpers.TryGetDecimal(root, "confidence"),
                Sources: ReadSources(root));
        }
        catch (JsonException ex)
        {
            logger.LogWarning("Market context narrative response was not valid JSON: {Error}", ex.Message);
            return null;
        }
    }

    private static IReadOnlyList<NarrativeSource> ReadSources(JsonElement element)
    {
        if (!element.TryGetProperty("sources", out var prop) || prop.ValueKind != JsonValueKind.Array)
            return Array.Empty<NarrativeSource>();
        var list = new List<NarrativeSource>();
        foreach (var e in prop.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.Object) continue;
            var tool = PythonLlmJsonHelpers.TryGetString(e, "tool") ?? "";
            if (string.IsNullOrWhiteSpace(tool)) continue;
            list.Add(new NarrativeSource(tool, PythonLlmJsonHelpers.TryGetString(e, "url")));
        }
        return list;
    }

    public async Task<MarketValueEstimateResult> EstimateMarketValueAsync(BoatListing boat, List<BoatListing> comparables, CancellationToken cancellationToken = default)
    {
        try
        {
            // Check if LLM service is ready before making the call
            if (!await _http.IsLlmServiceReadyAsync())
            {
                _logger.LogWarning("LLM service not ready, returning listing price as fallback estimate");
                return new MarketValueEstimateResult { EstimatedValue = boat.Price, IsEstimated = true };
            }

            var config = await _http.GetConfigAsync();
            var timeoutSeconds = config.TimeoutSeconds;

            var requestBody = new
            {
                boat = new
                {
                    make = boat.Make,
                    model = boat.Model,
                    year = boat.Year,
                    price = boat.Price,
                    condition = boat.Condition,
                    location = $"{boat.City}, {boat.State}, {boat.Country}".Trim(' ', ',')
                },
                comparables = comparables.Select(c => new
                {
                    make = c.Make,
                    model = c.Model,
                    year = c.Year,
                    price = c.Price,
                    condition = c.Condition,
                    location = $"{c.City}, {c.State}, {c.Country}".Trim(' ', ',')
                }).ToList()
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var request = _http.CreateRequestWithAuth(
                HttpMethod.Post,
                "/api/v1/llm/estimate-market-value",
                content,
                capability: LlmCapability.TextGeneration,
                priority: RequestPriority.Interactive,
                deadlineMs: timeoutSeconds * 1000);

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
            var response = await _http.HttpClient.SendAsync(request, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Market value estimation request failed with {StatusCode}", response.StatusCode);
                return new MarketValueEstimateResult { EstimatedValue = boat.Price, IsEstimated = true };
            }

            var responseBody = await response.Content.ReadAsStringAsync(cts.Token);
            var result = JsonSerializer.Deserialize<JsonElement>(responseBody);

            if (result.TryGetProperty("estimated_value", out var value))
            {
                return new MarketValueEstimateResult { EstimatedValue = value.GetDecimal(), IsEstimated = false };
            }

            return new MarketValueEstimateResult { EstimatedValue = boat.Price, IsEstimated = true };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to estimate market value");
            return new MarketValueEstimateResult { EstimatedValue = boat.Price, IsEstimated = true };
        }
    }

    public async Task<NegotiationStrategy> GenerateNegotiationStrategyAsync(BoatListing boat, decimal marketValue, CancellationToken cancellationToken = default)
    {
        if (!await _http.IsLlmServiceReadyAsync())
        {
            throw new InvalidOperationException("LLM service is not ready for negotiation strategy");
        }

        var config = await _http.GetConfigAsync();
        var timeoutSeconds = config.NegotiationStrategyTimeoutSeconds;

        var requestBody = new
        {
            boat = new
            {
                make = boat.Make,
                model = boat.Model,
                year = boat.Year,
                price = boat.Price,
                condition = boat.Condition,
                location = $"{boat.City}, {boat.State}, {boat.Country}".Trim(' ', ','),
                daysOnMarket = (DateTime.UtcNow - boat.FirstSeenDate).Days
            },
            market_value = marketValue
        };

        var json = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var request = _http.CreateRequestWithAuth(
            HttpMethod.Post,
            "/api/v1/llm/negotiation-strategy",
            content,
            capability: LlmCapability.TextGeneration,
            priority: RequestPriority.Interactive,
            deadlineMs: timeoutSeconds * 1000);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        var response = await _http.HttpClient.SendAsync(request, cts.Token);
        var responseBody = await response.Content.ReadAsStringAsync(cts.Token);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Negotiation strategy HTTP {(int)response.StatusCode}: {PythonLlmJsonHelpers.Truncate(responseBody, 400)}");
        }

        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var result = JsonSerializer.Deserialize<NegotiationStrategy>(responseBody, options)
            ?? throw new InvalidOperationException("Negotiation strategy response was empty");

        if (result.TargetPrice <= 0)
            throw new InvalidOperationException("Negotiation strategy returned TargetPrice <= 0");

        return result;
    }

    public async Task<ListingAuthenticityScore> VerifyListingAuthenticityAsync(BoatListing boat, CancellationToken cancellationToken = default)
    {
        if (!await _http.IsLlmServiceReadyAsync())
        {
            throw new InvalidOperationException("LLM service is not ready for authenticity verification");
        }

        var config = await _http.GetConfigAsync();
        var timeoutSeconds = config.AuthenticityCheckTimeoutSeconds;

        var requestBody = new
        {
            boat = new
            {
                title = boat.Title,
                price = boat.Price,
                description = boat.Description,
                location = $"{boat.City}, {boat.State}, {boat.Country}".Trim(' ', ','),
                seller = boat.BrokerName ?? "Unknown",
                listingDate = boat.FirstSeenDate,
                make = boat.Make,
                model = boat.Model,
                year = boat.Year
            }
        };

        var json = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var request = _http.CreateRequestWithAuth(
            HttpMethod.Post,
            "/api/v1/llm/verify-listing-authenticity",
            content,
            capability: LlmCapability.TextGeneration,
            priority: RequestPriority.Interactive,
            deadlineMs: timeoutSeconds * 1000);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        var response = await _http.HttpClient.SendAsync(request, cts.Token);
        var responseBody = await response.Content.ReadAsStringAsync(cts.Token);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Authenticity check HTTP {(int)response.StatusCode}: {PythonLlmJsonHelpers.Truncate(responseBody, 400)}");
        }

        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var result = JsonSerializer.Deserialize<ListingAuthenticityScore>(responseBody, options)
            ?? throw new InvalidOperationException("Authenticity check response was empty");

        if (result.Confidence <= 0)
            throw new InvalidOperationException("Authenticity check returned Confidence <= 0");

        return result;
    }
}
