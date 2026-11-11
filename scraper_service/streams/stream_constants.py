"""Redis Streams constants for scraper event communication."""

from enum import IntEnum

# Stream names
STREAM_STATUS = "scraper:status"
STREAM_PROGRESS = "scraper:progress"
STREAM_LISTINGS = "scraper:listings"
STREAM_SEMANTIC = "scraper:semantic"
STREAM_HEARTBEAT = "scraper:heartbeat"
STREAM_ERRORS = "scraper:errors"
STREAM_ENRICHMENT = "scraper:enrichment"
STREAM_FIXTURE = "scraper:fixture"
STREAM_WORKER = "scraper:worker"
STREAM_LEARNING_RULES = "scraper:learning_rules"

# Consumer group
CONSUMER_GROUP = "scraper-dotnet-consumer"
CONSUMER_PREFIX = "consumer"

# MAXLEN per stream (approximate trimming)
MAXLEN = {
    STREAM_STATUS: 10_000,
    STREAM_PROGRESS: 1_000,
    STREAM_LISTINGS: 50_000,
    STREAM_SEMANTIC: 10_000,
    STREAM_HEARTBEAT: 500,
    STREAM_ERRORS: 5_000,
    STREAM_ENRICHMENT: 10_000,
    STREAM_FIXTURE: 5_000,
    STREAM_WORKER: 5_000,
    STREAM_LEARNING_RULES: 10_000,
}

# Streams requiring ACK (reliable delivery)
ACK_REQUIRED_STREAMS = frozenset({
    STREAM_STATUS,
    STREAM_LISTINGS,
    STREAM_SEMANTIC,
    STREAM_ERRORS,
    STREAM_ENRICHMENT,
    STREAM_FIXTURE,
    STREAM_WORKER,
    STREAM_LEARNING_RULES,
})

# Streams that are fire-and-forget (loss-tolerant)
FIRE_AND_FORGET_STREAMS = frozenset({STREAM_PROGRESS, STREAM_HEARTBEAT})

ALL_STREAMS = ACK_REQUIRED_STREAMS | FIRE_AND_FORGET_STREAMS


# Message kind discriminators (for streams that multiplex multiple payload types)

# scraper:listings kinds
KIND_LISTINGS_BOAT = "boat"
KIND_LISTINGS_DISCOVERY = "discovery"

# scraper:semantic kinds
KIND_SEMANTIC_ANALYSIS = "semantic_analysis"
KIND_SEMANTIC_MARKET_INTELLIGENCE = "market_intelligence"
KIND_SEMANTIC_RECOMMENDATIONS = "recommendations"
KIND_SEMANTIC_LEARNING_FEEDBACK = "learning_feedback"
KIND_SEMANTIC_ANALYSIS_PROGRESS = "analysis_progress"
KIND_SEMANTIC_ANALYSIS_COMPLETE = "analysis_complete"
KIND_SEMANTIC_MARKET_UPDATE = "market_update"
KIND_SEMANTIC_RECOMMENDATION_GENERATED = "recommendation_generated"
KIND_SEMANTIC_LEARNING_EVENT = "learning_event"
KIND_SEMANTIC_QUALITY_PREDICTION = "quality_prediction"

# scraper:enrichment kinds
KIND_ENRICHMENT_DOM_CAPTURE = "dom_capture"

# scraper:fixture kinds
KIND_FIXTURE_PIPELINE_COMPLETED = "pipeline_completed"
KIND_FIXTURE_SEED_ITEM = "seed_item"

# scraper:worker kinds
KIND_WORKER_FAILED = "failed"

# scraper:learning_rules kinds — mirrors LearningRuleKinds in
# DTOs/Scrapers/Streams/LearningRulePayload.cs. The .NET consumer's
# dispatch arm switches on these exact strings.
KIND_LEARNING_RULE_PROPOSED = "rule_proposed"
KIND_LEARNING_RULE_APPLIED = "rule_applied"
KIND_LEARNING_RULE_DEACTIVATED = "rule_deactivated"
KIND_LEARNING_RULE_METRIC_UPDATED = "rule_metric_updated"


class ScraperErrorCode(IntEnum):
    """Error codes matching the .NET ScraperErrorCode enum."""

    Unknown = 0
    NetworkError = 100
    ConnectionRefused = 101
    DnsResolutionFailed = 102
    TimeoutError = 200
    PageLoadTimeout = 201
    ExtractionTimeout = 202
    BotDetection = 300
    CloudflareBlock = 301
    CaptchaRequired = 302
    RateLimit = 400
    Http429 = 401
    Http403 = 402
    ProcessCrash = 500
    BrowserCrash = 501
    LlmError = 600
    LlmTimeout = 601
    LlmMalformedResponse = 602
    ExtractionError = 700
    JsonParseError = 701
    SchemaValidationError = 702
    HeartbeatTimeout = 800
    RunOrphaned = 801
