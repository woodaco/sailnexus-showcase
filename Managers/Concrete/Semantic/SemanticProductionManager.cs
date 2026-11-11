using System.Text;
using System.Text.Json;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Managers.Concrete.Semantic.Internal;
using SailNexus.Services.Integration;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class SemanticProductionManager : ISemanticProductionManager
{
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ILogger<SemanticProductionManager> _logger;

    public SemanticProductionManager(
        IPythonScraperHttpClient pythonClient,
        ILogger<SemanticProductionManager> logger)
    {
        _pythonClient = pythonClient;
        _logger = logger;
    }

    public async Task<SemanticOptimizationStatusDto?> GetProductionOptimizationStatusAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var response = await httpClient.GetAsync(_pythonClient.BuildUrl($"/api/v1/optimization/status"), cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var pythonResponse = JsonSerializer.Deserialize<JsonElement>(content);

                if (pythonResponse.TryGetProperty("success", out var successProp) && successProp.GetBoolean()
                    && pythonResponse.TryGetProperty("data", out var dataProp))
                {
                    var result = new SemanticOptimizationStatusDto
                    {
                        IsOptimized = true,
                        IsOptimizing = dataProp.TryGetProperty("is_optimizing", out var isOpt) && isOpt.ValueKind == JsonValueKind.True,
                        OptimizationScore = 0.0m,
                        LastOptimization = DateTime.UtcNow,
                        Timestamp = DateTime.UtcNow,
                        OptimizationAreas = new List<string>(),
                        RecentActions = new List<string>()
                    };

                    if (dataProp.TryGetProperty("optimization_metrics", out var metricsProp))
                    {
                        result.OptimizationMetrics = new OptimizationMetricsDto
                        {
                            TotalOptimizations = metricsProp.TryGetProperty("total_optimizations", out var to) ? to.GetInt32() : 0,
                            SuccessfulOptimizations = metricsProp.TryGetProperty("successful_optimizations", out var so) ? so.GetInt32() : 0,
                            PerformanceImprovements = metricsProp.TryGetProperty("performance_improvements", out var pi) ? pi.GetInt32() : 0,
                            ResourceSavings = metricsProp.TryGetProperty("resource_savings", out var rs) ? rs.GetDouble() : 0.0,
                            AverageImprovement = metricsProp.TryGetProperty("average_improvement", out var ai) ? ai.GetDouble() : 0.0,
                            OptimizationEffectiveness = metricsProp.TryGetProperty("optimization_effectiveness", out var oe) ? oe.GetDouble() : 0.0
                        };
                    }

                    if (dataProp.TryGetProperty("performance_baselines", out var baselinesProp)
                        && baselinesProp.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var prop in baselinesProp.EnumerateObject())
                        {
                            if (prop.Value.TryGetDouble(out var val))
                                result.PerformanceBaselines[prop.Name] = val;
                        }
                    }

                    if (dataProp.TryGetProperty("current_config", out var configProp))
                    {
                        result.CurrentConfig = new OptimizationConfigDto
                        {
                            Strategy = configProp.TryGetProperty("strategy", out var st) ? st.GetString() ?? "" : "",
                            PerformanceMode = configProp.TryGetProperty("performance_mode", out var pm) ? pm.GetString() ?? "" : "",
                            MaxCpuPercent = configProp.TryGetProperty("max_cpu_percent", out var mcp) ? mcp.GetDouble() : 0.0,
                            MaxMemoryPercent = configProp.TryGetProperty("max_memory_percent", out var mmp) ? mmp.GetDouble() : 0.0,
                            TargetResponseTime = configProp.TryGetProperty("target_response_time", out var trt) ? trt.GetDouble() : 0.0,
                            TargetThroughput = configProp.TryGetProperty("target_throughput", out var tt) ? tt.GetDouble() : 0.0
                        };
                    }

                    return result;
                }
            }

            _logger.LogWarning("Failed to get optimization status from Python service: {StatusCode}", response.StatusCode);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting production optimization status");
            return null;
        }
    }

    public async Task<SemanticQualityPredictionResponseDto?> PredictContentQualityAsync(QualityPredictionRequestDto request, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                url = request.Url,
                content = request.Content,
                metadata = request.Metadata
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/optimization/predict-quality"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var pythonResponse = JsonSerializer.Deserialize<JsonElement>(content);

                if (pythonResponse.TryGetProperty("success", out var successProp) && successProp.GetBoolean()
                    && pythonResponse.TryGetProperty("data", out var dataProp))
                {
                    var qualityScore = dataProp.TryGetProperty("predicted_quality", out var pq) ? (decimal)pq.GetDouble() : 0.5m;
                    var confidenceLevel = dataProp.TryGetProperty("confidence_score", out var cs) ? (decimal)cs.GetDouble() : 0.3m;

                    var qualityFactors = new Dictionary<string, double>();
                    if (dataProp.TryGetProperty("quality_breakdown", out var qbProp)
                        && qbProp.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var prop in qbProp.EnumerateObject())
                        {
                            if (prop.Value.TryGetDouble(out var val))
                                qualityFactors[prop.Name] = val;
                        }
                    }

                    var recommendations = new List<string>();
                    if (dataProp.TryGetProperty("recommended_strategy", out var rsProp))
                        recommendations.Add($"Recommended strategy: {rsProp.GetString()}");
                    if (dataProp.TryGetProperty("fallback_strategies", out var fsProp)
                        && fsProp.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var fb in fsProp.EnumerateArray())
                        {
                            var fbStr = fb.GetString();
                            if (!string.IsNullOrEmpty(fbStr))
                                recommendations.Add(fbStr);
                        }
                    }

                    var predictionData = new QualityPredictionDataDto
                    {
                        PredictedQuality = dataProp.TryGetProperty("predicted_quality", out var pq2) ? pq2.GetDouble() : 0.5,
                        ConfidenceScore = dataProp.TryGetProperty("confidence_score", out var cs2) ? cs2.GetDouble() : 0.3,
                        RecommendedThreshold = dataProp.TryGetProperty("recommended_threshold", out var rt) ? rt.GetDouble() : 0.7,
                        ProcessingPriority = dataProp.TryGetProperty("processing_priority", out var pp) ? pp.GetInt32() : 5,
                        ShouldProcess = !dataProp.TryGetProperty("should_process", out var sp) || sp.ValueKind != JsonValueKind.False,
                        RecommendedStrategy = dataProp.TryGetProperty("recommended_strategy", out var rs2) ? rs2.GetString() ?? "standard" : "standard",
                        ModelUsed = dataProp.TryGetProperty("model_used", out var mu) ? mu.GetString() ?? "ensemble" : "ensemble",
                        PredictionTime = DateTime.UtcNow
                    };

                    if (dataProp.TryGetProperty("quality_breakdown", out var qb2)
                        && qb2.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var prop in qb2.EnumerateObject())
                        {
                            if (prop.Value.TryGetDouble(out var val))
                                predictionData.QualityBreakdown[prop.Name] = val;
                        }
                    }

                    if (dataProp.TryGetProperty("fallback_strategies", out var fs2)
                        && fs2.ValueKind == JsonValueKind.Array)
                    {
                        predictionData.FallbackStrategies = fs2.EnumerateArray()
                            .Select(e => e.GetString() ?? "")
                            .Where(s => !string.IsNullOrEmpty(s))
                            .ToList();
                    }

                    if (dataProp.TryGetProperty("features_used", out var fuProp)
                        && fuProp.ValueKind == JsonValueKind.Array)
                    {
                        predictionData.FeaturesUsed = fuProp.EnumerateArray()
                            .Select(e => e.GetString() ?? "")
                            .Where(s => !string.IsNullOrEmpty(s))
                            .ToList();
                    }

                    return new SemanticQualityPredictionResponseDto
                    {
                        Success = true,
                        QualityScore = qualityScore,
                        ConfidenceLevel = confidenceLevel,
                        QualityFactors = qualityFactors,
                        Recommendations = recommendations,
                        Data = predictionData,
                        Timestamp = DateTime.UtcNow
                    };
                }
            }

            _logger.LogWarning("Failed to predict content quality from Python service: {StatusCode}", response.StatusCode);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error predicting content quality");
            return null;
        }
    }

    public async Task<SemanticDuplicateDetectionResponseDto?> DetectAdvancedDuplicatesAsync(DuplicateDetectionRequestDto request, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                records = request.Records,
                confidenceThreshold = request.ConfidenceThreshold,
                comparisonFields = request.ComparisonFields,
                prioritizeCrossSource = request.PrioritizeCrossSource,
                detectionOptions = request.DetectionOptions
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/optimization/quality/detect-duplicates"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var pythonResponse = JsonSerializer.Deserialize<JsonElement>(content);

                if (pythonResponse.TryGetProperty("success", out var successProp) && successProp.GetBoolean()
                    && pythonResponse.TryGetProperty("data", out var dataProp))
                {
                    var duplicatesFound = dataProp.TryGetProperty("duplicatesFound", out var df) ? df.GetInt32() : 0;

                    var duplicateGroups = new List<DuplicateGroupDto>();
                    if (dataProp.TryGetProperty("duplicateGroups", out var dgProp)
                        && dgProp.ValueKind == JsonValueKind.Array)
                    {
                        int groupIdx = 0;
                        foreach (var groupElement in dgProp.EnumerateArray())
                        {
                            var itemIds = new List<string>();
                            if (groupElement.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var id in groupElement.EnumerateArray())
                                    itemIds.Add(id.GetString() ?? "");
                            }

                            duplicateGroups.Add(new DuplicateGroupDto
                            {
                                GroupId = $"group_{groupIdx++}",
                                ItemIds = itemIds,
                                SimilarityScore = (decimal)request.ConfidenceThreshold,
                                RecommendedAction = "review"
                            });
                        }
                    }

                    var detectionMetrics = new DuplicateDetectionMetricsDto
                    {
                        TotalCompared = dataProp.TryGetProperty("totalRecords", out var tr) ? tr.GetInt32() : 0,
                        DuplicatesFound = duplicatesFound,
                        AverageSimilarity = request.ConfidenceThreshold,
                        ProcessingTimeMs = dataProp.TryGetProperty("processingTimeMs", out var ptm) ? ptm.GetDouble() : 0.0
                    };

                    var detectionData = new DuplicateDetectionDataDto
                    {
                        TotalRecords = dataProp.TryGetProperty("totalRecords", out var totalRec) ? totalRec.GetInt32() : 0,
                        UniqueRecords = dataProp.TryGetProperty("uniqueRecords", out var uniqRec) ? uniqRec.GetInt32() : 0,
                        DuplicatesFound = duplicatesFound,
                        CrossSourceDuplicates = dataProp.TryGetProperty("crossSourceDuplicates", out var csd) ? csd.GetInt32() : 0,
                        SameSourceDuplicates = dataProp.TryGetProperty("sameSourceDuplicates", out var ssd) ? ssd.GetInt32() : 0,
                        ProcessingTimeMs = dataProp.TryGetProperty("processingTimeMs", out var ptm2) ? ptm2.GetDouble() : 0.0
                    };

                    if (dataProp.TryGetProperty("duplicateGroups", out var dg2)
                        && dg2.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var groupElement in dg2.EnumerateArray())
                        {
                            if (groupElement.ValueKind == JsonValueKind.Array)
                            {
                                var ids = groupElement.EnumerateArray()
                                    .Select(e => e.GetString() ?? "")
                                    .Where(s => !string.IsNullOrEmpty(s))
                                    .ToList();
                                detectionData.DuplicateGroups.Add(ids);
                            }
                        }
                    }

                    if (dataProp.TryGetProperty("detectionSummary", out var ds2))
                    {
                        detectionData.DetectionSummary = new DuplicateDetectionSummaryDto
                        {
                            PhoneticMatches = ds2.TryGetProperty("phoneticMatches", out var pm) ? pm.GetInt32() : 0,
                            SemanticMatches = ds2.TryGetProperty("semanticMatches", out var sm) ? sm.GetInt32() : 0,
                            ExactMatches = ds2.TryGetProperty("exactMatches", out var em) ? em.GetInt32() : 0,
                            HighConfidenceMatches = ds2.TryGetProperty("highConfidenceMatches", out var hcm) ? hcm.GetInt32() : 0,
                            MediumConfidenceMatches = ds2.TryGetProperty("mediumConfidenceMatches", out var mcm) ? mcm.GetInt32() : 0,
                            LowConfidenceMatches = ds2.TryGetProperty("lowConfidenceMatches", out var lcm) ? lcm.GetInt32() : 0
                        };
                    }

                    if (dataProp.TryGetProperty("detailedMatches", out var dmProp)
                        && dmProp.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var matchElement in dmProp.EnumerateArray())
                        {
                            var match = new DuplicateMatchDto
                            {
                                MatchType = matchElement.TryGetProperty("matchType", out var mt) ? mt.GetString() ?? "" : "",
                                ConfidenceScore = matchElement.TryGetProperty("confidenceScore", out var mcs) ? mcs.GetDouble() : 0.0,
                                DetectionMethod = matchElement.TryGetProperty("detectionMethod", out var dm2) ? dm2.GetString() ?? "" : ""
                            };

                            if (matchElement.TryGetProperty("recordIds", out var ridsProp)
                                && ridsProp.ValueKind == JsonValueKind.Array)
                            {
                                match.RecordIds = ridsProp.EnumerateArray()
                                    .Select(e => e.GetString() ?? "")
                                    .Where(s => !string.IsNullOrEmpty(s))
                                    .ToList();
                            }

                            if (matchElement.TryGetProperty("sources", out var srcsProp)
                                && srcsProp.ValueKind == JsonValueKind.Array)
                            {
                                match.Sources = srcsProp.EnumerateArray()
                                    .Select(e => e.GetString() ?? "")
                                    .Where(s => !string.IsNullOrEmpty(s))
                                    .ToList();
                            }

                            detectionData.DetailedMatches.Add(match);
                        }
                    }

                    return new SemanticDuplicateDetectionResponseDto
                    {
                        Success = true,
                        DuplicatesFound = duplicatesFound,
                        DuplicateGroups = duplicateGroups,
                        ConfidenceScore = (decimal)request.ConfidenceThreshold,
                        DetectionMetrics = detectionMetrics,
                        Data = detectionData,
                        Timestamp = DateTime.UtcNow
                    };
                }
            }

            _logger.LogWarning("Failed to detect duplicates from Python service: {StatusCode}", response.StatusCode);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error detecting advanced duplicates");
            return null;
        }
    }

    public async Task<SemanticTestingResultsResponseDto?> GetComprehensiveTestingResultsAsync(string? testType = null, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var queryString = !string.IsNullOrEmpty(testType) ? $"?test_type={testType}" : "";
            var response = await httpClient.GetAsync(_pythonClient.BuildUrl($"/api/v1/optimization/testing/results{queryString}"), cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var pythonResponse = JsonSerializer.Deserialize<JsonElement>(content);

                if (pythonResponse.TryGetProperty("success", out var successProp) && successProp.GetBoolean()
                    && pythonResponse.TryGetProperty("data", out var dataProp))
                {
                    var passedCount = 0;
                    var failedCount = 0;
                    var skippedCount = 0;
                    var totalTests = 0;
                    double successRate = 0.0;

                    if (dataProp.TryGetProperty("summary", out var summaryProp))
                    {
                        totalTests = summaryProp.TryGetProperty("total_tests", out var tt) ? tt.GetInt32() : 0;
                        passedCount = summaryProp.TryGetProperty("passed", out var pc) ? pc.GetInt32() : 0;
                        failedCount = summaryProp.TryGetProperty("failed", out var fc) ? fc.GetInt32() : 0;
                        skippedCount = summaryProp.TryGetProperty("skipped", out var sc) ? sc.GetInt32() : 0;
                        successRate = summaryProp.TryGetProperty("success_rate", out var sr) ? sr.GetDouble() : 0.0;
                    }

                    var passedTests = new List<string>();
                    var failedTests = new List<string>();

                    if (dataProp.TryGetProperty("test_results", out var resultsProp)
                        && resultsProp.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var testResult in resultsProp.EnumerateArray())
                        {
                            var testName = testResult.TryGetProperty("test_name", out var tn) ? tn.GetString() ?? "" : "";
                            var success = testResult.TryGetProperty("success", out var ts) && ts.ValueKind == JsonValueKind.True;

                            if (success)
                                passedTests.Add(testName);
                            else
                                failedTests.Add(testName);
                        }
                    }

                    var testResultsDto = new TestResultsDto
                    {
                        TotalTests = totalTests,
                        Passed = passedCount,
                        Failed = failedCount,
                        SuccessRate = successRate
                    };

                    var testingData = new TestingResultsDataDto
                    {
                        TestSuiteStatus = failedCount == 0 ? "passing" : "failing",
                        TotalTests = totalTests,
                        Passed = passedCount,
                        Failed = failedCount,
                        Skipped = skippedCount,
                        SuccessRate = successRate,
                        LastRun = DateTime.UtcNow,
                        FilteredCategory = testType
                    };

                    testingData.CriticalFailures = failedTests.Take(10).ToList();

                    return new SemanticTestingResultsResponseDto
                    {
                        Success = true,
                        TestResults = testResultsDto,
                        OverallScore = (decimal)(successRate / 100.0),
                        PassedTests = passedTests,
                        FailedTests = failedTests,
                        Data = testingData,
                        Timestamp = DateTime.UtcNow
                    };
                }
            }

            _logger.LogWarning("Failed to get testing results from Python service: {StatusCode}", response.StatusCode);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting comprehensive testing results");
            return null;
        }
    }

    public async Task<SemanticTriggerValidationResponseDto?> TriggerSystemValidationAsync(SemanticTriggerValidationRequestDto request, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                validation_scope = request.ValidationScope,
                priority = request.Priority,
                include_performance_benchmarks = request.IncludePerformanceBenchmarks,
                include_data_integrity_checks = request.IncludeDataIntegrityChecks,
                validation_options = request.ValidationOptions
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/optimization/validation/comprehensive"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var pythonResponse = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                if (pythonResponse != null && pythonResponse.TryGetValue("success", out var successObj) &&
                    successObj is JsonElement successElement && successElement.GetBoolean() &&
                    pythonResponse.TryGetValue("data", out var dataObj) && dataObj is JsonElement dataElement)
                {
                    return MapToSemanticTriggerValidationResponseDto(dataElement);
                }
            }

            _logger.LogWarning("Failed to trigger validation from Python service: {StatusCode}", response.StatusCode);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering system validation");
            return null;
        }
    }

    public async Task<SemanticValidationProgressResponseDto?> GetValidationProgressAsync(string validationId, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var response = await httpClient.GetAsync(_pythonClient.BuildUrl($"/api/v1/optimization/validation/{Uri.EscapeDataString(validationId)}/progress"), cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var pythonResponse = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                if (pythonResponse != null && pythonResponse.TryGetValue("success", out var successObj) &&
                    successObj is JsonElement successElement && successElement.GetBoolean() &&
                    pythonResponse.TryGetValue("data", out var dataObj) && dataObj is JsonElement dataElement)
                {
                    return new SemanticValidationProgressResponseDto
                    {
                        Success = true,
                        Data = MapToValidationProgressDataDto(dataElement),
                        Timestamp = DateTime.UtcNow
                    };
                }
            }

            _logger.LogWarning("Failed to get validation progress from Python service: {StatusCode}", response.StatusCode);
            return new SemanticValidationProgressResponseDto
            {
                Success = false,
                Data = new ValidationProgressDataDto(),
                Timestamp = DateTime.UtcNow
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting validation progress");
            return new SemanticValidationProgressResponseDto
            {
                Success = false,
                Data = new ValidationProgressDataDto(),
                Timestamp = DateTime.UtcNow
            };
        }
    }

    public async Task<SemanticPredictorMetricsResponseDto?> GetPredictorMetricsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var response = await httpClient.GetAsync(_pythonClient.BuildUrl($"/api/v1/optimization/predictor/metrics"), cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var pythonResponse = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                if (pythonResponse != null && pythonResponse.TryGetValue("success", out var successObj) &&
                    successObj is JsonElement successElement && successElement.GetBoolean() &&
                    pythonResponse.TryGetValue("data", out var dataObj) && dataObj is JsonElement dataElement)
                {
                    return new SemanticPredictorMetricsResponseDto
                    {
                        Success = true,
                        Data = MapToPredictorMetricsDataDto(dataElement),
                        Timestamp = DateTime.UtcNow
                    };
                }
            }

            _logger.LogWarning("Failed to get predictor metrics from Python service: {StatusCode}", response.StatusCode);
            return new SemanticPredictorMetricsResponseDto
            {
                Success = false,
                Data = new PredictorMetricsDataDto(),
                Timestamp = DateTime.UtcNow
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting predictor metrics");
            return new SemanticPredictorMetricsResponseDto
            {
                Success = false,
                Data = new PredictorMetricsDataDto(),
                Timestamp = DateTime.UtcNow
            };
        }
    }

    public async Task<SemanticLearningFromResultResponseDto?> ReportPredictionResultAsync(SemanticLearningFromResultRequestDto request, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                url = request.Url,
                predicted_quality = request.PredictedQuality,
                actual_quality = request.ActualQuality,
                metadata = request.Metadata
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/optimization/predictor/learn"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var pythonResponse = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                if (pythonResponse != null && pythonResponse.TryGetValue("success", out var successObj) &&
                    successObj is JsonElement successElement && successElement.GetBoolean())
                {
                    return new SemanticLearningFromResultResponseDto
                    {
                        Success = true,
                        Message = SemanticJsonHelpers.ExtractStringValue(pythonResponse, "message") ?? "Learning data recorded successfully",
                        Timestamp = DateTime.UtcNow,
                        LearningImpact = SemanticJsonHelpers.ExtractDoubleValue(pythonResponse, "learning_impact").ToString(),
                        ModelUpdated = SemanticJsonHelpers.ExtractBoolValue(pythonResponse, "model_updated")
                    };
                }
            }

            _logger.LogWarning("Failed to report prediction result to Python service: {StatusCode}", response.StatusCode);
            return new SemanticLearningFromResultResponseDto
            {
                Success = false,
                Message = "Failed to report prediction result",
                Timestamp = DateTime.UtcNow
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reporting prediction result");
            return new SemanticLearningFromResultResponseDto
            {
                Success = false,
                Message = "Error reporting prediction result",
                Timestamp = DateTime.UtcNow
            };
        }
    }

    // ── DTO-specific mappers (used only here) ───────────────────────────

    private static SemanticTriggerValidationResponseDto MapToSemanticTriggerValidationResponseDto(JsonElement element)
    {
        return new SemanticTriggerValidationResponseDto
        {
            Success = true,
            ValidationId = SemanticJsonHelpers.ExtractStringValue(element, "validation_id") ?? "",
            Status = SemanticJsonHelpers.ExtractStringValue(element, "status") ?? "",
            EstimatedDurationMinutes = SemanticJsonHelpers.ExtractIntValue(element, "estimated_duration_minutes"),
            ValidationScope = string.Join(", ", SemanticJsonHelpers.ExtractStringList(element, "validation_scope")),
            StartedAt = SemanticJsonHelpers.ExtractDateTimeValue(element, "started_at"),
            ProgressUrl = SemanticJsonHelpers.ExtractStringValue(element, "progress_url") ?? "",
            Message = SemanticJsonHelpers.ExtractStringValue(element, "message") ?? ""
        };
    }

    private static ValidationProgressDataDto MapToValidationProgressDataDto(JsonElement element)
    {
        var result = new ValidationProgressDataDto
        {
            ValidationId = SemanticJsonHelpers.ExtractStringValue(element, "validation_id") ?? "",
            Status = SemanticJsonHelpers.ExtractStringValue(element, "status") ?? "",
            ProgressPercent = SemanticJsonHelpers.ExtractIntValue(element, "progress_percent"),
            CurrentStage = SemanticJsonHelpers.ExtractStringValue(element, "current_stage") ?? "",
            StagesCompleted = SemanticJsonHelpers.ExtractStringList(element, "stages_completed"),
            StagesRemaining = SemanticJsonHelpers.ExtractStringList(element, "stages_remaining"),
            EstimatedCompletion = SemanticJsonHelpers.ExtractNullableDateTimeValue(element, "estimated_completion"),
            IssuesFound = SemanticJsonHelpers.ExtractIntValue(element, "issues_found"),
            Warnings = SemanticJsonHelpers.ExtractIntValue(element, "warnings")
        };

        if (element.TryGetProperty("issues", out var issuesElement) && issuesElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var issueElement in issuesElement.EnumerateArray())
            {
                result.Issues.Add(new ValidationIssueDto
                {
                    Severity = SemanticJsonHelpers.ExtractStringValue(issueElement, "severity") ?? "",
                    Component = SemanticJsonHelpers.ExtractStringValue(issueElement, "component") ?? "",
                    Description = SemanticJsonHelpers.ExtractStringValue(issueElement, "description") ?? "",
                    RecommendedAction = SemanticJsonHelpers.ExtractStringValue(issueElement, "recommended_action") ?? "",
                    Details = SemanticJsonHelpers.ExtractDictionaryObjectValues(issueElement, "details"),
                    DetectedAt = SemanticJsonHelpers.ExtractDateTimeValue(issueElement, "detected_at")
                });
            }
        }

        if (element.TryGetProperty("results", out var resultsElement))
        {
            result.Results = MapToValidationResultSummaryDto(resultsElement);
        }

        return result;
    }

    private static ValidationResultSummaryDto MapToValidationResultSummaryDto(JsonElement element)
    {
        var result = new ValidationResultSummaryDto
        {
            OverallStatus = SemanticJsonHelpers.ExtractStringValue(element, "overall_status") ?? "",
            OverallScore = SemanticJsonHelpers.ExtractDoubleValue(element, "overall_score"),
            TotalChecks = SemanticJsonHelpers.ExtractIntValue(element, "total_checks"),
            PassedChecks = SemanticJsonHelpers.ExtractIntValue(element, "passed_checks"),
            FailedChecks = SemanticJsonHelpers.ExtractIntValue(element, "failed_checks"),
            WarningChecks = SemanticJsonHelpers.ExtractIntValue(element, "warning_checks"),
            CriticalIssues = SemanticJsonHelpers.ExtractStringList(element, "critical_issues"),
            Recommendations = SemanticJsonHelpers.ExtractStringList(element, "recommendations"),
            PerformanceBenchmarks = SemanticJsonHelpers.ExtractDictionaryDoubleValues(element, "performance_benchmarks")
        };

        if (element.TryGetProperty("component_results", out var componentsElement))
        {
            foreach (var componentProperty in componentsElement.EnumerateObject())
            {
                result.ComponentResults[componentProperty.Name] = new ComponentValidationResultDto
                {
                    ComponentName = componentProperty.Name,
                    Status = SemanticJsonHelpers.ExtractStringValue(componentProperty.Value, "status") ?? "",
                    Score = SemanticJsonHelpers.ExtractDoubleValue(componentProperty.Value, "score"),
                    Checks = SemanticJsonHelpers.ExtractIntValue(componentProperty.Value, "checks"),
                    Passed = SemanticJsonHelpers.ExtractIntValue(componentProperty.Value, "passed"),
                    Failed = SemanticJsonHelpers.ExtractIntValue(componentProperty.Value, "failed"),
                    Warnings = SemanticJsonHelpers.ExtractIntValue(componentProperty.Value, "warnings"),
                    Metrics = SemanticJsonHelpers.ExtractDictionaryObjectValues(componentProperty.Value, "metrics")
                };
            }
        }

        return result;
    }

    private static PredictorMetricsDataDto MapToPredictorMetricsDataDto(JsonElement element)
    {
        var result = new PredictorMetricsDataDto
        {
            TotalPredictions = SemanticJsonHelpers.ExtractIntValue(element, "total_predictions"),
            AverageAccuracy = SemanticJsonHelpers.ExtractDoubleValue(element, "average_accuracy"),
            AverageConfidence = SemanticJsonHelpers.ExtractDoubleValue(element, "average_confidence"),
            ModelEfficiency = SemanticJsonHelpers.ExtractDoubleValue(element, "model_efficiency"),
            CacheHitRate = SemanticJsonHelpers.ExtractDoubleValue(element, "cache_hit_rate"),
            AveragePredictionTime = SemanticJsonHelpers.ExtractDoubleValue(element, "average_prediction_time"),
            FeatureImportance = SemanticJsonHelpers.ExtractDictionaryDoubleValues(element, "feature_importance"),
            LastModelUpdate = SemanticJsonHelpers.ExtractDateTimeValue(element, "last_model_update"),
            PredictionsToday = SemanticJsonHelpers.ExtractIntValue(element, "predictions_today"),
            TodaysAccuracy = SemanticJsonHelpers.ExtractDoubleValue(element, "todays_accuracy")
        };

        if (element.TryGetProperty("model_performance", out var modelPerfElement))
        {
            foreach (var modelProperty in modelPerfElement.EnumerateObject())
            {
                result.ModelPerformance[modelProperty.Name] = new ModelPerformanceDto
                {
                    ModelName = modelProperty.Name,
                    ModelVersion = SemanticJsonHelpers.ExtractStringValue(modelProperty.Value, "model_version") ?? "",
                    Predictions = SemanticJsonHelpers.ExtractIntValue(modelProperty.Value, "predictions"),
                    Accuracy = SemanticJsonHelpers.ExtractDoubleValue(modelProperty.Value, "accuracy"),
                    Precision = SemanticJsonHelpers.ExtractDoubleValue(modelProperty.Value, "precision"),
                    Recall = SemanticJsonHelpers.ExtractDoubleValue(modelProperty.Value, "recall"),
                    F1Score = SemanticJsonHelpers.ExtractDoubleValue(modelProperty.Value, "f1_score"),
                    AveragePredictionTime = SemanticJsonHelpers.ExtractDoubleValue(modelProperty.Value, "average_prediction_time"),
                    LastUsed = SemanticJsonHelpers.ExtractDateTimeValue(modelProperty.Value, "last_used"),
                    QualityBreakdown = SemanticJsonHelpers.ExtractDictionaryDoubleValues(modelProperty.Value, "quality_breakdown")
                };
            }
        }

        if (element.TryGetProperty("accuracy_trends", out var trendsElement) && trendsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var trendElement in trendsElement.EnumerateArray())
            {
                result.AccuracyTrends.Add(new PredictionAccuracyTrendDto
                {
                    Date = SemanticJsonHelpers.ExtractDateTimeValue(trendElement, "date"),
                    Accuracy = SemanticJsonHelpers.ExtractDoubleValue(trendElement, "accuracy"),
                    PredictionCount = SemanticJsonHelpers.ExtractIntValue(trendElement, "prediction_count"),
                    AverageConfidence = SemanticJsonHelpers.ExtractDoubleValue(trendElement, "average_confidence"),
                    ModelUsed = SemanticJsonHelpers.ExtractStringValue(trendElement, "model_used") ?? ""
                });
            }
        }

        return result;
    }
}
