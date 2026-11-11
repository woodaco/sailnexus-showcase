"""
Single source of truth for all ASP.NET backend callback endpoint paths.
These MUST match the controller routes defined in the C# backend.
"""


class CallbackEndpoints:
    STATUS = "/api/python-scraper/status"
    PROGRESS = "/api/python-scraper/progress"
    LISTINGS = "/api/python-scraper/listings"
    HEARTBEAT = "/api/python-scraper/heartbeat/{scraper_id}"
    DISCOVERY = "/api/python-scraper/callback/discovery"
    SPECIFICATIONS = "/api/python-scraper/callback/specifications"
    SEMANTIC_ANALYSIS = "/api/python-scraper/semantic-analysis"
    MARKET_INTELLIGENCE = "/api/python-scraper/market-intelligence"
    RECOMMENDATIONS = "/api/python-scraper/recommendations"
    LEARNING_FEEDBACK = "/api/python-scraper/learning-feedback"
    EXTRACTION_CAPTURES = "/api/extraction-captures"
    DOM_REPLAY = "/api/extraction-captures/dom-replay"
    EXTRACTION_REVIEWS = "/api/extraction-reviews"
    ENRICHMENT_CALLBACK = "/api/python-scraper/enrichment-callback"
    DISCOVERED_BOATS = "/api/python-scraper/discovered-boats"
    ADAPTIVE_LEARNING = "/api/python-scraper/adaptive-learning"
    LEARNING_CALLBACK = "/api/SemanticIntelligence/learning-callback"
    SHOULD_CONTINUE = "/api/python-scraper/runs/{run_id}/should-continue"
    ACKNOWLEDGE_CANCEL = "/api/scrapers/lifecycle/runs/{run_id}/acknowledge-cancel"
    FIXTURE_PIPELINE_COMPLETED = "/api/python-scraper/fixture-pipeline-completed"
    FIXTURE_SEED_ITEM = "/api/python-scraper/fixture-seed-item"
    FIXTURE_SEED_COMPLETED = "/api/python-scraper/fixture-seed-completed"
    PIPELINE_RUN_STATUS = "/api/extraction-captures/pipeline-run-status"

    # Extended callback types for real-time semantic intelligence updates
    ANALYSIS_PROGRESS = "/api/python-callback/analysis-progress"
    ANALYSIS_COMPLETE = "/api/python-callback/analysis-complete"
    MARKET_UPDATE = "/api/python-callback/market-update"
    RECOMMENDATION_GENERATED = "/api/python-callback/recommendation-generated"
    LEARNING_EVENT = "/api/python-callback/learning-event"
    QUALITY_PREDICTION = "/api/python-callback/quality-prediction"
