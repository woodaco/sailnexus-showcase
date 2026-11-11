using System.Text;
using System.Text.Json;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

public sealed class SemanticSearchClient : ISemanticSearchClient
{
    private readonly SemanticRecommendationClientHttp _http;
    private readonly ILogger<SemanticSearchClient> _logger;

    public SemanticSearchClient(
        SemanticRecommendationClientHttp http,
        ILogger<SemanticSearchClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<PythonSemanticSearchResponse> SemanticSearchAsync(
        string query,
        PythonSemanticSearchFilters? filters = null,
        int maxResults = 20,
        double minSimilarity = 0.3,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsServiceReadyAsync())
            {
                _logger.LogWarning("Semantic service not ready for search");
                return new PythonSemanticSearchResponse
                {
                    Success = false,
                    Query = query,
                    ErrorMessage = "Semantic search service is not available"
                };
            }

            var requestBody = new
            {
                query_text = query,
                search_mode = "semantic",
                context = "search",
                max_results = maxResults,
                min_similarity = minSimilarity,
                filters = filters != null ? (object)new
                {
                    min_price = filters.MinPrice,
                    max_price = filters.MaxPrice,
                    min_year = filters.MinYear,
                    max_year = filters.MaxYear,
                    min_length = filters.MinLength,
                    max_length = filters.MaxLength,
                    makes = filters.Makes,
                    boat_types = filters.BoatTypes,
                    states = filters.States,
                    condition = filters.Condition
                } : new { }
            };

            var json = JsonSerializer.Serialize(requestBody, SemanticRecommendationClientShared.JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var config = await _http.GetConfigAsync();
            var timeoutSeconds = config.SemanticSearchTimeoutSeconds;

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

            var response = await _http.HttpClient.PostAsync(
                "/api/v1/semantic/semantic-search",
                content,
                cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Semantic search failed: {StatusCode} - {Error}",
                    response.StatusCode, errorContent);

                return new PythonSemanticSearchResponse
                {
                    Success = false,
                    Query = query,
                    ErrorMessage = $"Service returned {response.StatusCode}"
                };
            }

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<PythonSemanticSearchResponse>(responseContent, SemanticRecommendationClientShared.JsonOptions);

            if (result != null)
            {
                result.Success = true;
                result.Query = query;
                _logger.LogDebug("Semantic search for '{Query}' returned {Count} results", query, result.Results.Count);
            }

            return result ?? new PythonSemanticSearchResponse { Success = false, Query = query, ErrorMessage = "Failed to parse response" };
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Semantic search timed out for query '{Query}'", query);
            return new PythonSemanticSearchResponse
            {
                Success = false,
                Query = query,
                ErrorMessage = "Request timed out"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error performing semantic search for '{Query}'", query);
            return new PythonSemanticSearchResponse
            {
                Success = false,
                Query = query,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<PythonSemanticSearchResponse> FindSimilarByBoatIdAsync(
        int boatId,
        string queryText,
        int maxResults = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsServiceReadyAsync())
            {
                return new PythonSemanticSearchResponse
                {
                    Success = false,
                    Query = queryText,
                    ErrorMessage = "Semantic service not available"
                };
            }

            return await SemanticSearchAsync(queryText, null, maxResults, cancellationToken: cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogDebug("Embedding-based similar boats HTTP failure for boat {BoatId}: {Error}", boatId, ex.Message);
            return new PythonSemanticSearchResponse
            {
                Success = false,
                Query = queryText,
                ErrorMessage = ex.Message
            };
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogDebug("Embedding-based similar boats timed out for boat {BoatId}: {Error}", boatId, ex.Message);
            return new PythonSemanticSearchResponse
            {
                Success = false,
                Query = queryText,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<List<PythonBatchSimilarResult>> BatchSimilarSearchAsync(
        List<PythonBatchSimilarQuery> queries,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsServiceReadyAsync())
            {
                return queries.Select(q => new PythonBatchSimilarResult
                {
                    QueryText = q.QueryText,
                    Success = false,
                    Error = "Semantic service not available"
                }).ToList();
            }

            var requestBody = new
            {
                queries = queries.Select(q => new
                {
                    query_text = q.QueryText,
                    filters = q.Filters ?? new Dictionary<string, object>(),
                    limit = q.Limit
                }).ToList(),
                default_limit = 5
            };

            var json = JsonSerializer.Serialize(requestBody, SemanticRecommendationClientShared.JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var config = await _http.GetConfigAsync();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(config.SemanticSearchTimeoutSeconds * 2));

            var response = await _http.HttpClient.PostAsync(
                "/api/v1/semantic/batch-similar",
                content,
                cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                return queries.Select(q => new PythonBatchSimilarResult
                {
                    QueryText = q.QueryText,
                    Success = false,
                    Error = $"Service returned {response.StatusCode}"
                }).ToList();
            }

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(responseContent);

            var results = new List<PythonBatchSimilarResult>();
            if (doc.RootElement.TryGetProperty("data", out var data) &&
                data.TryGetProperty("results", out var resultArray))
            {
                foreach (var item in resultArray.EnumerateArray())
                {
                    var batchResult = new PythonBatchSimilarResult
                    {
                        QueryText = item.TryGetProperty("query_text", out var qt) ? qt.GetString() ?? "" : "",
                        Success = item.TryGetProperty("success", out var s) && s.GetBoolean(),
                        Count = item.TryGetProperty("count", out var c) ? c.GetInt32() : 0
                    };

                    if (item.TryGetProperty("results", out var itemResults))
                    {
                        foreach (var r in itemResults.EnumerateArray())
                        {
                            var listingData = r.TryGetProperty("listing_data", out var ld) ? ld : default;
                            // The listing id identifies the embedded point. Without it BoatId stayed 0
                            // for every result, so similarity lookups (FirstOrDefault(r => r.BoatId == id))
                            // never matched and always returned a 0 score. Read it from the result or its
                            // listing_data (qdrant payload exposes listing_id / listing_data.id).
                            int listingId = 0;
                            if (r.TryGetProperty("listing_id", out var rid) && rid.TryGetInt32(out var ridv)) listingId = ridv;
                            else if (listingData.ValueKind == JsonValueKind.Object)
                            {
                                if (listingData.TryGetProperty("listing_id", out var ldid) && ldid.TryGetInt32(out var ldidv)) listingId = ldidv;
                                else if (listingData.TryGetProperty("id", out var ldid2) && ldid2.TryGetInt32(out var ldidv2)) listingId = ldidv2;
                            }
                            batchResult.Results.Add(new PythonSearchResultItem
                            {
                                BoatId = listingId,
                                SimilarityScore = r.TryGetProperty("similarity_score", out var ss) ? ss.GetDecimal() : 0,
                                Title = listingData.ValueKind != JsonValueKind.Undefined && listingData.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "",
                                Make = listingData.ValueKind != JsonValueKind.Undefined && listingData.TryGetProperty("make", out var m) ? m.GetString() ?? "" : "",
                                Model = listingData.ValueKind != JsonValueKind.Undefined && listingData.TryGetProperty("model", out var mo) ? mo.GetString() ?? "" : ""
                            });
                        }
                    }

                    results.Add(batchResult);
                }
            }

            return results;
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Batch similar search failed: {Error}", ex.Message);
            return queries.Select(q => new PythonBatchSimilarResult
            {
                QueryText = q.QueryText,
                Success = false,
                Error = ex.Message
            }).ToList();
        }
    }

    public async Task<PythonSemanticSimilarityResponse> GetSemanticSimilarityAsync(
        int boatId1,
        int boatId2,
        string queryText1,
        string queryText2,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsServiceReadyAsync())
            {
                return new PythonSemanticSimilarityResponse
                {
                    Success = false,
                    BoatId1 = boatId1,
                    BoatId2 = boatId2,
                    ErrorMessage = "Semantic service not available"
                };
            }

            // Use the batch-similar endpoint: it returns {listing_data:{id}, similarity_score} for every
            // candidate with no search cutoff. (/semantic-search returns a market-intelligence shape that
            // doesn't map to PythonSemanticSearchResponse.) BoatId is parsed from listing_data.id below.
            var batch = await BatchSimilarSearchAsync(
                new List<PythonBatchSimilarQuery> { new() { QueryText = queryText1, Filters = null, Limit = 50 } },
                cancellationToken);
            var firstQuery = batch.FirstOrDefault();
            if (firstQuery is null || !firstQuery.Success)
            {
                return new PythonSemanticSimilarityResponse
                {
                    Success = false,
                    BoatId1 = boatId1,
                    BoatId2 = boatId2,
                    ErrorMessage = firstQuery?.Error ?? "Semantic search returned no results"
                };
            }

            var boat2Result = firstQuery.Results.FirstOrDefault(r => r.BoatId == boatId2);
            var similarityScore = boat2Result?.SimilarityScore ?? 0;

            return new PythonSemanticSimilarityResponse
            {
                Success = true,
                BoatId1 = boatId1,
                BoatId2 = boatId2,
                SimilarityScore = similarityScore
            };
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Semantic similarity check failed: {Error}", ex.Message);
            return new PythonSemanticSimilarityResponse
            {
                Success = false,
                BoatId1 = boatId1,
                BoatId2 = boatId2,
                ErrorMessage = ex.Message
            };
        }
    }
}
