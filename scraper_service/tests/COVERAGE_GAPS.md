# scraper_service coverage gaps

Source modules under `scraper_service/` (excluding `tests/`, venvs,
`__init__.py`, and `conftest.py`) that have no matching
`test_<basename>.py` or `<basename>_test.py` anywhere under `tests/`.

Regenerate via:

    python3 scraper_service/tests/_tools/find_missing_tests.py

## Summary

- Total source modules: 588
- Modules with a same-name test file: 105
- Modules without a same-name test file: 483
- Coverage (by name-match heuristic): 17.9%

## Total: 483 modules without tests

### _root/ — 6 missing

- `defaults.py`
- `dependency_injection.py`
- `main.py`
- `setup_services.py`
- `start_service.py`
- `validate_setup.py`

### adaptive/ — 24 missing

- `adaptive/crawling_strategy_engine/engine.py`
- `adaptive/crawling_strategy_engine/execution.py`
- `adaptive/crawling_strategy_engine/scripts.py`
- `adaptive/crawling_strategy_engine/selection.py`
- `adaptive/dynamic_content/_logger.py`
- `adaptive/dynamic_content/detection.py`
- `adaptive/dynamic_content/handler.py`
- `adaptive/dynamic_content/interaction.py`
- `adaptive/dynamic_content/scripts.py`
- `adaptive/learning_orchestrator_pkg/base.py`
- `adaptive/learning_orchestrator_pkg/coordination.py`
- `adaptive/learning_orchestrator_pkg/scheduling.py`
- `adaptive/learning_orchestrator_pkg/task_processing.py`
- `adaptive/site_analyzer_pkg/base.py`
- `adaptive/site_analyzer_pkg/navigation_content.py`
- `adaptive/site_analyzer_pkg/strategy.py`
- `adaptive/site_analyzer_pkg/structure.py`
- `adaptive/url_discovery/extraction.py`
- `adaptive/url_discovery/metrics.py`
- `adaptive/url_discovery/patterns.py`
- `adaptive/url_discovery/prioritization.py`
- `adaptive/url_discovery/robots.py`
- `adaptive/url_discovery_service.py`
- `adaptive/url_ranking_parser.py`

### api/ — 45 missing

- `api/adaptive_learning/background.py`
- `api/adaptive_learning/models.py`
- `api/adaptive_learning/routes_feedback.py`
- `api/adaptive_learning/routes_url.py`
- `api/adaptive_learning/store.py`
- `api/admin_api_pkg/_helpers.py`
- `api/admin_api_pkg/_shared.py`
- `api/admin_api_pkg/config_routes.py`
- `api/admin_api_pkg/reset_routes.py`
- `api/admin_api_pkg/sessions_routes.py`
- `api/admin_api_pkg/transport_capture_routes.py`
- `api/anti_bot_api.py`
- `api/api_utils.py`
- `api/crawl4ai/_shared.py`
- `api/crawl4ai/session_lifecycle.py`
- `api/crawl4ai/session_scrapers.py`
- `api/fixture_pipeline_api.py`
- `api/fixtures/_state.py`
- `api/fixtures/auto_pipeline.py`
- `api/fixtures/background.py`
- `api/fixtures/helpers.py`
- `api/fixtures/model_lab_routes.py`
- `api/fixtures/promotion_routes.py`
- `api/fixtures/service_cache.py`
- `api/image_download_api.py`
- `api/llm/inference_handler.py`
- `api/llm/prompt_templates.py`
- `api/llm/server_management.py`
- `api/llm_endpoints.py`
- `api/monitoring_routes_pkg/_shared.py`
- `api/monitoring_routes_pkg/errors_performance.py`
- `api/monitoring_routes_pkg/hardening_tracing.py`
- `api/monitoring_routes_pkg/health_basic.py`
- `api/monitoring_routes_pkg/health_extras.py`
- `api/scraper_health_api.py`
- `api/semantic/_shared.py`
- `api/semantic/analysis_lifecycle.py`
- `api/semantic/clustering_api.py`
- `api/semantic/market_api.py`
- `api/semantic/recommendations_api.py`
- `api/semantic_routes.py`
- `api/semantic_routes_pkg/_shared.py`
- `api/semantic_routes_pkg/cf_routes.py`
- `api/semantic_routes_pkg/embedding_routes.py`
- `api/vision_client.py`

### browser/ — 8 missing

- `browser/interaction/behavior.py`
- `browser/interaction/handlers_input.py`
- `browser/interaction/handlers_misc.py`
- `browser/interaction/handlers_pointer.py`
- `browser/interaction/models.py`
- `browser/resource_optimizer_models.py`
- `browser/stealth.py`
- `browser/user_agents.py`

### cancellation/ — 2 missing

- `cancellation/exceptions.py`
- `cancellation/poller.py`

### config/ — 22 missing

- `config/core.py`
- `config/core_pkg/accessors.py`
- `config/core_pkg/config_class.py`
- `config/core_pkg/init.py`
- `config/core_pkg/loading.py`
- `config/core_pkg/services_health.py`
- `config/database_config.py`
- `config/health_status.py`
- `config/loader.py`
- `config/redis_client.py`
- `config/schema.py`
- `config/schema_pkg/anti_bot.py`
- `config/schema_pkg/bootstrap.py`
- `config/schema_pkg/extraction.py`
- `config/schema_pkg/helpers.py`
- `config/schema_pkg/infra.py`
- `config/schema_pkg/llm.py`
- `config/schema_pkg/quality_tools.py`
- `config/service_discovery.py`
- `config/service_timeouts.py`
- `config/settings.py`
- `config/test_fixtures.py`

### constants/ — 5 missing

- `constants/callback_endpoints.py`
- `constants/config_keys.py`
- `constants/http_headers.py`
- `constants/moderation.py`
- `constants/session_status.py`

### engines/ — 12 missing

- `engines/crawl4ai_pkg/engine.py`
- `engines/crawl4ai_pkg/functions.py`
- `engines/orchestrator/backend_comm.py`
- `engines/orchestrator/helpers.py`
- `engines/orchestrator/lazy_components.py`
- `engines/orchestrator/lifecycle.py`
- `engines/orchestrator/scrape_modes.py`
- `engines/page_navigator/_shared.py`
- `engines/page_navigator/fetch.py`
- `engines/page_navigator/helpers.py`
- `engines/page_navigator/navigator.py`
- `engines/page_navigator/pipeline_capture.py`

### extraction/ — 13 missing

- `extraction/adaptive_rules_cache.py`
- `extraction/boat_discovery_workflow.py`
- `extraction/element_tracker_models.py`
- `extraction/image_extractor_parts/llm_strategy.py`
- `extraction/image_extractor_parts/structured_data.py`
- `extraction/image_url_optimizer.py`
- `extraction/json_repair_pkg/helpers.py`
- `extraction/json_repair_pkg/mining.py`
- `extraction/json_repair_pkg/parser.py`
- `extraction/json_repair_pkg/post_processing.py`
- `extraction/template_preprocessor/core.py`
- `extraction/template_preprocessor/images.py`
- `extraction/template_preprocessor/json_ld.py`

### extraction_pipeline/ — 7 missing

- `extraction_pipeline/budget_builder.py`
- `extraction_pipeline/content_cleaner.py`
- `extraction_pipeline/json_validator.py`
- `extraction_pipeline/pipeline.py`
- `extraction_pipeline/result.py`
- `extraction_pipeline/scoring.py`
- `extraction_pipeline/truncation.py`

### integrations/ — 30 missing

- `integrations/_callback_proxy.py`
- `integrations/anti_bot/builder.py`
- `integrations/anti_bot/check_direct_fetches.py`
- `integrations/anti_bot/flaresolverr_client.py`
- `integrations/anti_bot/warmup.py`
- `integrations/aspnet_client_pkg/base.py`
- `integrations/aspnet_client_pkg/llm_routing.py`
- `integrations/aspnet_client_pkg/monitoring.py`
- `integrations/aspnet_client_pkg/scraper_lifecycle.py`
- `integrations/aspnet_client_pkg/semantic_fixtures.py`
- `integrations/aspnet_http_client.py`
- `integrations/callback_publisher.py`
- `integrations/callback_publisher_parts/_helpers.py`
- `integrations/callback_publisher_parts/broadcasts.py`
- `integrations/callback_publisher_parts/fixtures.py`
- `integrations/callback_publisher_parts/listings_captures.py`
- `integrations/callback_publisher_parts/progress.py`
- `integrations/callback_publisher_parts/run_lifecycle.py`
- `integrations/callback_publisher_parts/semantic_results.py`
- `integrations/callback_publisher_parts/worker_errors.py`
- `integrations/cancellation_signal.py`
- `integrations/llm_model_utils.py`
- `integrations/load_balancer.py`
- `integrations/net_callback/semantic_analysis_writer.py`
- `integrations/qdrant_integration_service/_shared.py`
- `integrations/qdrant_integration_service/collections_def.py`
- `integrations/qdrant_integration_service/indexing.py`
- `integrations/qdrant_integration_service/search_helpers.py`
- `integrations/qdrant_integration_service/service.py`
- `integrations/qdrant_integration_service/setup.py`

### middleware/ — 1 missing

- `middleware/auth.py`

### ml/ — 8 missing

- `ml/price_model/api.py`
- `ml/price_model/predict.py`
- `ml/price_model/train.py`
- `ml/quality_prediction/combination.py`
- `ml/quality_prediction/feature_extraction.py`
- `ml/quality_prediction/lifecycle.py`
- `ml/quality_prediction/predictors.py`
- `ml/quality_prediction/types.py`

### models/ — 113 missing

- `models/AdaptiveCrawlResult.py`
- `models/AdaptiveInsights.py`
- `models/AdaptiveLearningResultData.py`
- `models/AdaptiveScrapingRequest.py`
- `models/AdaptiveScrapingResponse.py`
- `models/AdaptiveStrategyConfig.py`
- `models/AnalysisErrorDto.py`
- `models/AnalysisExecutionMetadataDto.py`
- `models/AnalysisMetadataData.py`
- `models/AnalysisResultsDto.py`
- `models/ApiResponse.py`
- `models/BaseScraperModel.py`
- `models/BatchScrapingRequest.py`
- `models/BatchScrapingResponse.py`
- `models/BoatDiscoverySchema.py`
- `models/BoatSpecsDataType.py`
- `models/BoatSpecsProperties.py`
- `models/BoatSpecsSchema.py`
- `models/BrowserConfig.py`
- `models/BusinessInsightData.py`
- `models/CSSExtractionConfig.py`
- `models/CSSField.py`
- `models/CentroidFeatureImportanceData.py`
- `models/CentroidNamedFeatureData.py`
- `models/CentroidNormalizedFeatureData.py`
- `models/CentroidQualityMetricData.py`
- `models/ClusterCentroidData.py`
- `models/ClusterItemDto.py`
- `models/ClusterMetadataData.py`
- `models/ClusterRepresentativeItemData.py`
- `models/ClusterResultDto.py`
- `models/ClusteringResultsDto.py`
- `models/CompetitiveLandscapeData.py`
- `models/ComponentStatus.py`
- `models/CookieConfig.py`
- `models/CrawlMetadata.py`
- `models/CrawlerRunConfig.py`
- `models/CreateWorkerRequest.py`
- `models/DiscoverUrlsRequest.py`
- `models/DiscoverUrlsResponse.py`
- `models/DiscoveredBoatModelItem.py`
- `models/DiscoveredBoatModelProperties.py`
- `models/DiscoveredUrl.py`
- `models/DiscoveryConfig.py`
- `models/DispatcherConfig.py`
- `models/ExtractDataRequest.py`
- `models/ExtractDataResponse.py`
- `models/ExtractionConfig.py`
- `models/ExtractionMode.py`
- `models/ExtractionSchema.py`
- `models/ExtractionStrategyModel.py`
- `models/ExtractionType.py`
- `models/GeolocationConfig.py`
- `models/HealthComponents.py`
- `models/HealthStatus.py`
- `models/InvestmentOpportunityData.py`
- `models/LLMExtractionConfig.py`
- `models/LLMExtractionStrategy.py`
- `models/LearningAdaptationData.py`
- `models/LearningCallbackData.py`
- `models/LearningOutcomeData.py`
- `models/LearningPerformanceMetricsData.py`
- `models/LearningRecommendationData.py`
- `models/LinkInfo.py`
- `models/LinkPreviewConfig.py`
- `models/MarketContextData.py`
- `models/MarketIntelligenceCallbackData.py`
- `models/MarketIntelligenceResultData.py`
- `models/MarketPredictionData.py`
- `models/MarketSegmentData.py`
- `models/MediaCollection.py`
- `models/MediaItem.py`
- `models/PersonalizationFactorsData.py`
- `models/PriceAnalysisResultData.py`
- `models/ProcessedCrawlResult.py`
- `models/RecommendationCallbackData.py`
- `models/RepresentativeItemDto.py`
- `models/SailboatListingItem.py`
- `models/SailboatListingProperties.py`
- `models/SailboatListingSchema.py`
- `models/SchemaProperty.py`
- `models/ScraperAlertType.py`
- `models/ScraperRunDetails.py`
- `models/ScraperRunStatus.py`
- `models/ScraperRunStatusEnum.py`
- `models/ScraperStatus.py`
- `models/ScraperType.py`
- `models/ScrapingProgressUpdate.py`
- `models/ScrapingRequest.py`
- `models/ScrapingResponse.py`
- `models/SemanticAnalysisCallbackData.py`
- `models/SemanticAnalysisCallbackRequest.py`
- `models/SemanticAnalysisResultData.py`
- `models/SemanticClusterData.py`
- `models/SemanticRecommendationItemData.py`
- `models/SemanticRecommendationResultData.py`
- `models/StartScrapingResponse.py`
- `models/StopScrapingRequest.py`
- `models/StopScrapingResponse.py`
- `models/SystemResources.py`
- `models/TrendAnalysisData.py`
- `models/ValidationConfig.py`
- `models/VirtualScrollConfig.py`
- `models/WebsiteAnalysis.py`
- `models/WebsiteAnalysisRequest.py`
- `models/WebsiteAnalysisResponse.py`
- `models/WorkerInfo.py`
- `models/enrichment_dtos.py`
- `models/enums.py`
- `models/frontier_metrics.py`
- `models/progress_events.py`
- `models/protocols.py`
- `models/scraper_phases.py`

### monitoring/ — 4 missing

- `monitoring/health/deep_checks.py`
- `monitoring/health/metrics_loops.py`
- `monitoring/health/recovery.py`
- `monitoring/health_monitor.py`

### observability/ — 2 missing

- `observability/log_filter.py`
- `observability/run_context.py`

### optimization/ — 6 missing

- `optimization/production_optimizer/_shared.py`
- `optimization/production_optimizer/lifecycle.py`
- `optimization/production_optimizer/metrics_collection.py`
- `optimization/production_optimizer/optimization_rules.py`
- `optimization/production_optimizer/optimizer.py`
- `optimization/runtime_components.py`

### quality/ — 17 missing

- `quality/_enrichment_types.py`
- `quality/_scorer_types.py`
- `quality/content_validation/advanced_validators.py`
- `quality/content_validation/core_validators.py`
- `quality/content_validation/rules.py`
- `quality/dedup/cross_source.py`
- `quality/dedup/pattern_analysis.py`
- `quality/dedup/similarity_methods.py`
- `quality/dedup/string_similarity.py`
- `quality/enrichment_stages/stage_runners.py`
- `quality/enrichment_stages/standardizers.py`
- `quality/quality_assessment/pipeline.py`
- `quality/quality_assessment/recommendations.py`
- `quality/quality_assessment/stages.py`
- `quality/quality_assessment/types.py`
- `quality/scoring/dimension_scorers.py`
- `quality/scoring/ml_features.py`

### schemas/ — 3 missing

- `schemas/boat_listing/json_schema.py`
- `schemas/boat_listing/model.py`
- `schemas/boat_listing/parity.py`

### scripts/ — 1 missing

- `scripts/index_existing_data.py`

### semantic/ — 33 missing

- `semantic/_clustering_types.py`
- `semantic/clustering/algorithms.py`
- `semantic/clustering/analysis.py`
- `semantic/clustering/preflight.py`
- `semantic/collaborative_filtering_engine/data_sync.py`
- `semantic/collaborative_filtering_engine/engine.py`
- `semantic/collaborative_filtering_engine/matrices.py`
- `semantic/collaborative_filtering_engine/models.py`
- `semantic/collaborative_filtering_engine/recommendations.py`
- `semantic/coordinator/analysis.py`
- `semantic/coordinator/engines.py`
- `semantic/coordinator/models.py`
- `semantic/learning/adaptation_engine.py`
- `semantic/learning/adaptation_rules.py`
- `semantic/learning/feature_extraction.py`
- `semantic/learning/metrics.py`
- `semantic/learning/pattern_discovery.py`
- `semantic/learning/persistence.py`
- `semantic/learning/reinforcement.py`
- `semantic/learning/strategy_prediction.py`
- `semantic/learning/supervised.py`
- `semantic/learning/unsupervised.py`
- `semantic/market/competitive_analysis.py`
- `semantic/market/investment_opportunity.py`
- `semantic/market/trend_analysis.py`
- `semantic/recsys/analytics_helpers.py`
- `semantic/recsys/cold_start_handler.py`
- `semantic/recsys/personalization_engine.py`
- `semantic/recsys/ranking_pipeline.py`
- `semantic/recsys/search_types.py`
- `semantic/semantic_orchestrator/core.py`
- `semantic/semantic_orchestrator/handlers.py`
- `semantic/semantic_orchestrator/models.py`

### services/ — 17 missing

- `services/monitoring_models.py`
- `services/sailboatdata/dom_mixin.py`
- `services/sailboatdata/fetch_mixin.py`
- `services/sailboatdata/matching_mixin.py`
- `services/scheduler_service/core.py`
- `services/scheduler_service/models.py`
- `services/site_hooks/sailboatdata.py`
- `services/vector/domain_writers.py`
- `services/vector/embeddings.py`
- `services/vector/index_manager.py`
- `services/vector/index_manager_parts/_common.py`
- `services/vector/index_manager_parts/collections.py`
- `services/vector/index_manager_parts/import_export.py`
- `services/vector/index_manager_parts/lifecycle.py`
- `services/vector/index_manager_parts/maintenance.py`
- `services/vector/index_manager_parts/vector_ops.py`
- `services/vector/memory_backend.py`

### streams/ — 4 missing

- `streams/idempotency.py`
- `streams/redis_stream_publisher.py`
- `streams/schemas.py`
- `streams/stream_constants.py`

### templates/ — 5 missing

- `templates/boats_com_template.py`
- `templates/boattrader_template.py`
- `templates/sailboatdata_template.py`
- `templates/sailboatlistings_template.py`
- `templates/yachtworld_template.py`

### testing/ — 10 missing

- `testing/platform/end_to_end_tests.py`
- `testing/platform/graph_tests.py`
- `testing/platform/integration_tests.py`
- `testing/platform/orchestrator_tests.py`
- `testing/platform/performance_tests.py`
- `testing/platform/predictor_tests.py`
- `testing/platform/production_tests.py`
- `testing/platform/quality_tests.py`
- `testing/platform_test_runner.py`
- `testing/test_types.py`

### tools/ — 10 missing

- `tools/boat_knowledge.py`
- `tools/capture_fixture.py`
- `tools/definitions/config.py`
- `tools/definitions/tools.py`
- `tools/extract_fixtures.py`
- `tools/fixture_serializer.py`
- `tools/fixture_validator.py`
- `tools/run_pipeline.py`
- `tools/tool_executor.py`
- `tools/web_search.py`

### transport/ — 42 missing

- `transport/capability.py`
- `transport/chat_streaming.py`
- `transport/cloud_retry.py`
- `transport/composite_transport.py`
- `transport/concurrency.py`
- `transport/embedding_preprocessor.py`
- `transport/http_pool.py`
- `transport/local_transport.py`
- `transport/middleware.py`
- `transport/middleware_pkg/_contextvars.py`
- `transport/middleware_pkg/_hashing.py`
- `transport/middleware_pkg/budget.py`
- `transport/middleware_pkg/caching.py`
- `transport/middleware_pkg/logging.py`
- `transport/model_loading.py`
- `transport/observability/activity_publisher.py`
- `transport/observability/llm_cancellation.py`
- `transport/observability/router_observer.py`
- `transport/observability/token_batcher.py`
- `transport/protocol.py`
- `transport/provider_gate.py`
- `transport/provider_rate_limiter.py`
- `transport/provider_routing.py`
- `transport/providers/anthropic_provider.py`
- `transport/providers/azure_provider.py`
- `transport/providers/base.py`
- `transport/providers/factory.py`
- `transport/providers/local_provider.py`
- `transport/providers/openai_provider.py`
- `transport/queued_server_worker/state.py`
- `transport/queued_server_worker/worker.py`
- `transport/response_cache.py`
- `transport/router/cold_start.py`
- `transport/router/core.py`
- `transport/router/error_classification.py`
- `transport/server_config_resolver.py`
- `transport/server_health/checker.py`
- `transport/server_health/metrics.py`
- `transport/server_health/monitor.py`
- `transport/server_health_monitor.py`
- `transport/tool_loop.py`
- `transport/transport_lifecycle.py`

### utils/ — 4 missing

- `utils/browser_interaction.py`
- `utils/fixture_file_writer.py`
- `utils/js_expansion_scripts.py`
- `utils/logging_setup.py`

### validators/ — 10 missing

- `validators/end_to_end/auth_data_tests.py`
- `validators/end_to_end/config_schema_tests.py`
- `validators/end_to_end/connectivity_tests.py`
- `validators/end_to_end/integration_perf_tests.py`
- `validators/end_to_end/reporting_helpers.py`
- `validators/service/checks.py`
- `validators/service/monitoring.py`
- `validators/service/recovery.py`
- `validators/service/types.py`
- `validators/service/validator.py`

### vector/ — 19 missing

- `vector/content_similarity_pkg/analysis.py`
- `vector/content_similarity_pkg/base.py`
- `vector/content_similarity_pkg/clustering.py`
- `vector/content_similarity_pkg/pipelines.py`
- `vector/content_similarity_pkg/search.py`
- `vector/knowledge_graph/clusters_insights.py`
- `vector/knowledge_graph/nodes.py`
- `vector/knowledge_graph/query_utils.py`
- `vector/knowledge_graph/relationships.py`
- `vector/knowledge_graph/spatial_temporal.py`
- `vector/pattern_learning/adaptive.py`
- `vector/pattern_learning/cache.py`
- `vector/pattern_learning/core.py`
- `vector/pattern_learning/signatures.py`
- `vector/vector_optimization_service/_shared.py`
- `vector/vector_optimization_service/discovery.py`
- `vector/vector_optimization_service/engine.py`
- `vector/vector_optimization_service/optimization_ops.py`
- `vector/vector_optimization_service/scheduling.py`
