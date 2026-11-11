# Python Scraper Service Architecture

> **Engine**: Crawl4AI

The Python scraper service is a FastAPI worker that handles web
fetching (rate-limited, with retries and a browser fallback), and data extraction. It uses Crawl4AI as
its scraping engine with adaptive orchestration.

> **Related subsystem docs**:
> - [ANTI_BOT.md](./ANTI_BOT.md) — the one canonical fetch path
> - [BOAT_ENRICHMENT.md](./BOAT_ENRICHMENT.md) — Redis-streams enrichment transport
> - [ADAPTIVE_LEARNING.md](./ADAPTIVE_LEARNING.md) — rule cache + `scraper:learning_rules` consumer
> - [FEATURE_MAP.md](./FEATURE_MAP.md#python-scraper) — full router + consumer inventory

## Architecture Principles

### Stateless Worker Pattern
- **No database access**: All persistence handled by ASP.NET master
- **Stream-based callbacks**: Python publishes typed envelopes to Redis
  Streams; .NET consumes via `XREADGROUP` in
  `ScraperStreamConsumerService`
- **Pure processing**: Focuses solely on scraping and data extraction
- **Horizontal scalability**: Multiple instances can run simultaneously

### Master-Worker Architecture
```
┌─────────────────────────────────────────────────────────────────────────────┐
│                           MASTER-WORKER PATTERN                              │
├─────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│  ┌────────────────────────┐                 ┌────────────────────────┐      │
│  │   ASP.NET Core         │  HTTP (signed)  │   Python Scraper       │      │
│  │      (MASTER)          │ ──────────────► │      (WORKER)          │      │
│  │                        │   commands      │                        │      │
│  │  - Orchestration       │                 │  - Crawl4AI Engine     │      │
│  │  - Database (SQL)      │ ◄─────────────┐ │  - AntiBotFetcher      │      │
│  │  - Business logic      │ Redis Streams │ │  - Local LLM           │      │
│  │  - SignalR hubs        │  (callbacks)  │ │  - URL Discovery       │      │
│  │  - Cancel key (Redis)  │ ──────────────┘ │  - Stream publisher    │      │
│  └────────────────────────┘                 └────────────────────────┘      │
│                                                                              │
└─────────────────────────────────────────────────────────────────────────────┘
```

### Callback Stream Catalog

All Python→.NET result traffic flows on these Redis Streams. Stream
names and `kind` discriminators are defined in
`scraper_service/streams/stream_constants.py` and
`DTOs/Scrapers/Streams/*.cs`.

| Stream | Purpose | ACK | Kinds |
|--------|---------|-----|-------|
| `scraper:status` | Run lifecycle transitions (running / completed / failed) | yes | — |
| `scraper:progress` | High-frequency progress updates | no (fire-and-forget) | — |
| `scraper:listings` | Extracted data payloads | yes | `boat`, `discovery`, `specification`, `extraction_review` |
| `scraper:semantic` | Semantic analysis + market intelligence | yes | `semantic_analysis`, `market_intelligence`, `recommendations`, `learning_feedback`, `adaptive_learning`, `analysis_progress`, `analysis_complete`, `market_update`, `recommendation_generated`, `learning_event`, `quality_prediction` |
| `scraper:heartbeat` | Periodic liveness pings | no (fire-and-forget) | — |
| `scraper:errors` | Classified error events | yes | — |
| `scraper:enrichment` | Enrichment pipeline events | yes | `callback`, `dom_capture` |
| `scraper:fixture` | Fixture / seed pipeline events | yes | `pipeline_completed`, `seed_item` |
| `scraper:worker` | Worker-level failures | yes | `failed` |

### End-to-End Flow

```
[Admin UI]
   │  POST /api/scrapers/{id}/run
   ▼
[ScraperController] ──► [PythonScraperService] ──HTTP──► [Python /api/v1/scrape]
                                                               │
                                                               ▼
                                         [ScrapingOrchestrator]
                                                 │
                                                 ▼
                                         [AntiBotFetcher] ──► [ContentExtractor]
                                                                      │
                                                                      ▼
                                                              [ListingProcessor]
                                                                      │
                                                                      ▼
                                   publish (typed envelope, kind=boat)
                                                                      │
                                                                      ▼
                        ┌──────────────── Redis Streams ─────────────┐
                        │ scraper:listings / scraper:status / ...    │
                        └────────────────────────────────────────────┘
                                                                      │
                                                 XREADGROUP (consumer group)
                                                                      │
                                                                      ▼
                                         [ScraperStreamConsumerService]
                                                 │
                                                 ▼
                    [IScraperCallbackManager.ProcessListingsAsync]
                                                 │
                                                 ▼
                              DB persistence + ISemanticBroadcaster
                                                                      │
                                                                      ▼
                                                           [Admin UI live via SignalR]
```

### Error Handling & Reliability

- **Idempotency**: `IScraperIdempotencyService` deduplicates by
  `(stream, messageId)` so redeliveries are safe.
- **Pending-list claim**: messages idle on the pending-entries list
  for >60s are claimed by the next available consumer via
  `XAUTOCLAIM`.
- **MAXLEN trimming**: each stream has an approximate cap (see
  `stream_constants.MAXLEN`) to bound memory.
- **Fire-and-forget streams** (`scraper:progress`, `scraper:heartbeat`):
  no ACK, no redelivery — loss-tolerant by design.

### Cancellation

- Redis key: `scraper:run:{runId}:cancel_requested`
- TTL: 24h (auto-expires in case the worker never observes it)
- Writer: .NET via `IScraperCancellationSignal`
- Reader: Python via `CancellationSignal.is_cancel_requested()` —
  checked between logical work units in the orchestrator, extractor,
  and processor loops
- Cleared on terminal status (completed / failed / cancelled)

---

## Service Structure

```
scraper_service/
├── api/                          # FastAPI endpoints
│   ├── crawl4ai_api.py          # Main scraping endpoints
│   ├── boat_extraction_api.py    # Boat-specific extraction
│   ├── llm_endpoints.py         # LLM endpoints
│   ├── health_check_api.py      # Health monitoring
│   └── monitoring_routes.py     # System monitoring
│
├── engines/                      # Core scraping engines
│
├── extraction/                   # Multi-stage extraction pipeline
│   ├── content_analyzer.py      # Website architecture analysis
│   └── semantic_classifier.py   # Content classification
│
├── adaptive/                     # Adaptive crawling components
│   ├── url_discovery_service.py # URL discovery with FlareSolverr
│   ├── site_analyzer.py         # Site structure analysis
│   └── pattern_learning.py      # Pattern caching & learning
│
├── integrations/                 # External service clients
│   ├── anti_bot/                # Anti-bot fetch pipeline (fetcher, classifier,
│   │                            #   circuit breaker, rate limiter, session pool,
│   │                            #   strategy learner, FlareSolverr client)
│   ├── aspnet_http_client.py    # Residual HTTP client (lifecycle only)
│   └── llm_client.py            # LLM integration
│
├── streams/                     # Redis Streams callback pipeline
│   ├── stream_constants.py     # Stream names, kinds, MAXLEN
│   ├── schemas.py              # Typed Pydantic envelopes
│   └── callback_publisher.py   # XADD publisher (Python → .NET)
│
├── semantic/                     # AI/ML components
│   ├── clustering_engine.py     # Boat clustering
│   ├── market_intelligence.py   # Market analysis
│   └── recommendation_engine.py # Personalized recommendations
│
├── schemas/                      # Data schemas
│   └── boat_extraction_schema.py # Boat data JSON schemas
│
├── quality/                      # Quality assessment
│   └── extraction_quality_scorer.py
│
├── monitoring/                   # Health & monitoring
│   └── health_monitor.py
│
├── middleware/                   # Request middleware
│   ├── error_handler.py
│   └── rate_limiter.py
│
├── config.py                     # Configuration management
├── main.py                       # FastAPI application entry
└── dependency_injection.py       # Service registration
```

---

## Core Components

### 1. FastAPI Application (`main.py`)

```python
from fastapi import FastAPI
from contextlib import asynccontextmanager

@asynccontextmanager
async def lifespan(app: FastAPI):
    """Application lifecycle management"""
    # Startup: Initialize services with graceful degradation
    app.state.services = {}

    # Initialize services - failures don't crash the app
    await graceful_service_init("flaresolverr", init_flaresolverr)
    await graceful_service_init("local_llm", init_local_llm)
    await graceful_service_init("redis", init_redis)
    await graceful_service_init("qdrant", init_qdrant)

    # Core components always initialized
    app.state.orchestrator = IntelligentScrapingOrchestrator()
    app.state.callback_publisher = get_callback_publisher()  # Redis Streams

    yield

    # Shutdown: Cleanup resources
    await cleanup_services()

app = FastAPI(
    title="Python Scraper Service",
    description="Crawl4AI-powered scraping microservice",
    lifespan=lifespan
)
```

### 2. Scraping Orchestrator

Located in `engines/`. Routes requests by scraping mode and strategy.

#### Scraping Modes

```python
class ScrapingMode(Enum):
    SINGLE_URL = "single_url"           # Scrape one URL
    BATCH_URLS = "batch_urls"           # Scrape multiple URLs
    ADAPTIVE_DISCOVERY = "adaptive"      # Discover & scrape
    DEEP_CRAWL = "deep_crawl"           # Full site crawl
    SAILBOAT_DISCOVERY = "sailboat_discovery"  # Specialized boat discovery
```

#### Scraping Strategies

```python
class ScrapingStrategy(Enum):
    FAST = "fast"                       # Speed priority
    COMPREHENSIVE = "comprehensive"      # Coverage priority
    STEALTH = "stealth"                 # Anti-detection priority
    QUALITY_FOCUSED = "quality_focused" # Extraction quality priority
```

#### Main Flow

```python
async def scrape(self, request: ScrapingRequest) -> ScrapingResult:
    """Main entry point for all scraping operations"""

    # 1. Determine scraping mode
    mode = self._determine_mode(request)

    # 2. Route to appropriate handler
    if mode == ScrapingMode.SAILBOAT_DISCOVERY:
        return await self._scrape_sailboat_discovery(request.url, request)
    elif mode == ScrapingMode.BATCH_URLS:
        return await self._scrape_batch(request.urls, request)
    else:
        return await self._scrape_single(request.url, request)
```

### 3. URL Discovery Service

Located at `adaptive/url_discovery_service.py`. **Includes FlareSolverr fallback** for Cloudflare-protected sites.

```python
async def discover_urls(
    self,
    seed_url: str,
    max_urls: int = 1000,
    max_depth: int = 3,
    site_analysis: Optional[Dict] = None,
    content_patterns: Optional[List[str]] = None
) -> Dict[str, Any]:
    """
    Recursively discover URLs with FlareSolverr fallback.

    Flow:
    1. Try plain HTTP request
    2. If 403 or Cloudflare detected → Use FlareSolverr
    3. Cache which domains need FlareSolverr
    4. Extract URLs from HTML content
    5. Categorize and prioritize URLs
    """

    async def fetch_page_content(url: str) -> Optional[str]:
        # Try plain HTTP first
        try:
            response = await session.get(url)
            if response.status == 403 or is_cloudflare_challenge(html):
                return await fetch_with_flaresolverr(url)
            return html
        except:
            return await fetch_with_flaresolverr(url)

    async def fetch_with_flaresolverr(url: str) -> Optional[str]:
        result = await smart_request(url, force_flaresolverr=True)
        return result.get("content") if result.get("success") else None
```

### 4. Extraction Pipeline

#### Multi-Stage Pipeline

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                        EXTRACTION PIPELINE                                   │
├─────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│  ┌─────────────┐    ┌─────────────┐    ┌─────────────┐    ┌─────────────┐  │
│  │   Crawl4AI  │───►│  Content    │───►│  Semantic   │───►│    LLM      │  │
│  │   Browser   │    │  Analyzer   │    │ Classifier  │    │  Processor  │  │
│  └─────────────┘    └─────────────┘    └─────────────┘    └─────────────┘  │
│        │                  │                  │                  │           │
│        ▼                  ▼                  ▼                  ▼           │
│     HTML/MD          Site Type         Quality Score      Structured       │
│                   Navigation Type     Content Type           JSON          │
│                   Dynamic Loading     Extraction Rec                       │
│                                                                              │
└─────────────────────────────────────────────────────────────────────────────┘
```

#### LLM Processor

The largest component in `extraction/`. Features:

```python
class LLMProcessor:
    """LLM extraction with local LLM server"""

    async def comprehensive_analysis(
        self,
        crawl_result,
        instruction: str,
        extraction_strategy=None,
        architecture_analysis=None,
        semantic_classification=None,
        quality_threshold=None,
        enable_caching=True,
        enable_fallback=True
    ) -> ExtractionResult:
        """
        Full extraction pipeline:
        1. Check pattern cache (vector similarity in Qdrant)
        2. If cached pattern exists (>0.75 similarity): Apply it
        3. Otherwise: Send to local LLM server with schema
        4. Parse and validate JSON response
        5. Evaluate quality across 5 dimensions
        6. Cache high-quality patterns (>0.7 quality)
        7. On failure: Fall back to regex extraction
        """
```

#### Quality Assessment

```python
def evaluate_quality(extraction_result) -> float:
    """
    Multi-dimensional quality scoring:

    - Completeness (40%): non_null_fields / total_fields
    - Semantic Relevance (20%): domain relevance score
    - Schema Compliance (20%): required fields present
    - Content Accuracy (10%): type-specific validation
    - Extraction Confidence (10%): LLM output clarity
    """
    return weighted_average([
        (completeness, 0.4),
        (relevance, 0.2),
        (compliance, 0.2),
        (accuracy, 0.1),
        (confidence, 0.1)
    ])
```

### 5. FlareSolverr Integration

Located at `integrations/anti_bot/flaresolverr_client.py`. The headless-browser fetch fallback is one component of the fetch-resilience subsystem; see `integrations/anti_bot/` for the full fetch pipeline (classifier, circuit breaker, rate limiter, strategy learner, session pool).

```python
class FlareSolverrClient:
    """Robust FlareSolverr client with circuit breaker"""

    def __init__(self, base_url: str = "http://localhost:8191"):
        self.base_url = base_url
        self.circuit_breaker = CircuitBreaker(
            failure_threshold=5,
            recovery_timeout=60
        )

    async def solve_challenge(self, url: str) -> Dict[str, Any]:
        """
        Bypass Cloudflare protection.

        Returns:
            {
                "success": True,
                "content": "<html>...",
                "cookies": [...],
                "user_agent": "..."
            }
        """

async def smart_request(url: str, force_flaresolverr: bool = False) -> Dict:
    """
    Smart request routing:
    1. Auto-detect if site needs FlareSolverr
    2. Use FlareSolverr if needed or forced
    3. Fall back to direct request
    """
```

### 6. Callback Publisher (stream-based)

Python reports results back to .NET exclusively via Redis Streams. The
publisher lives at `scraper_service/streams/callback_publisher.py`; a
thin residual HTTP client (`scraper_service/integrations/aspnet_http_client.py`)
handles the few remaining admin-style GETs / POSTs against
`/api/scrapers/lifecycle/*`.

```python
from scraper_service.streams import get_callback_publisher

publisher = get_callback_publisher()

# Lifecycle
await publisher.report_scraping_started(run_id, scraper_id)
await publisher.report_scraping_completed(run_id, scraper_id, results)
await publisher.report_scraping_failed(
    run_id, scraper_id, error="timeout", stack_trace=tb
)

# Progress (fire-and-forget)
await publisher.report_progress(run_id, {
    "phase": "extraction",
    "items_found": 150,
    "items_processed": 45,
    "completion_percentage": 30,
    "current_url": url,
})

# Results
await publisher.report_listings_found(
    run_id=run_id,
    scraper_configuration_id=scraper_id,
    listings=extracted_listings,
)
```

Every call serializes a typed Pydantic envelope (see
`scraper_service/streams/schemas.py`), appends it to the appropriate
stream via `XADD` with `MAXLEN ~`, and returns immediately. The .NET
consumer ACKs on successful processing; unprocessed messages are
reclaimed after 60s.

---

## Data Extraction Schemas

### Boat Discovery Schema

```python
def get_boat_discovery_schema():
    return {
        "type": "array",
        "items": {
            "type": "object",
            "properties": {
                "make": {"type": "string"},
                "model": {"type": "string"},
                "detail_url": {"type": "string"},
                "category": {"type": "string"},
                "year": {"type": "integer"},
                "length": {"type": "number"},
                "thumbnail_url": {"type": "string"},
                "brief_description": {"type": "string"}
            }
        }
    }
```

### Boat Listing Schema

```python
def get_boat_listing_schema():
    return {
        "type": "array",
        "items": {
            "type": "object",
            "required": ["title", "source_url"],
            "properties": {
                "title": {"type": "string"},
                "source_url": {"type": "string"},
                "price": {"type": "number"},
                "make": {"type": "string"},
                "model": {"type": "string"},
                "year": {"type": "integer"},
                "length_overall": {"type": "number"},
                "beam": {"type": "number"},
                "draft": {"type": "number"},
                "displacement": {"type": "number"},
                "hull_material": {"type": "string"},
                "rig_type": {"type": "string"},
                "engine_type": {"type": "string"},
                "engine_horsepower": {"type": "integer"},
                "berths": {"type": "integer"},
                "heads": {"type": "integer"},
                "city": {"type": "string"},
                "state": {"type": "string"},
                "country": {"type": "string"},
                "description": {"type": "string"},
                "main_image_url": {"type": "string"},
                "broker_name": {"type": "string"},
                "broker_phone": {"type": "string"},
                "condition": {"type": "string"}
            }
        }
    }
```

---

## Configuration

### Environment Variables

```bash
# Service
PYTHON_SERVICE_PORT=8001
LOG_LEVEL=INFO
DEVELOPMENT_MODE=false

# ASP.NET base URL — used ONLY for the narrow HTTP lifecycle surface
# at /api/scrapers/lifecycle/* and adaptive-learning rule fetches.
# Status/progress/results/enrichment all flow via Redis Streams.
ASPNET_BASE_URL=http://backend:7107
PYTHON_SCRAPER_API_KEY=your-secure-api-key

# FlareSolverr
FLARESOLVERR_URL=http://flaresolverr:8191

# Local LLM
LLM_URL=http://llm-gate.example.internal:1236  # fleet gate (never a node directly)
LLM_MODEL=fleet-default
LLM_MAX_TOKENS=8096
LLM_TEMPERATURE=0.3

# Redis
REDIS_URL=redis://:password@redis:6379/0

# Qdrant
QDRANT_URL=http://qdrant:6333

# Resources
MAX_CONCURRENT_SCRAPERS=5
```

### Docker Compose

```yaml
python-scraper:
  build:
    context: ./scraper_service
    dockerfile: Dockerfile
  container_name: python-scraper
  env_file:
    - .env
  environment:
    - ASPNET_BASE_URL=https://host.docker.internal:7106
    - FLARESOLVERR_URL=http://flaresolverr:8191
    - REDIS_URL=redis://:${REDIS_PASSWORD}@redis:6379/0
    - QDRANT_URL=http://qdrant:6333
  ports:
    - "8001:8001"
  depends_on:
    redis:
      condition: service_healthy
    flaresolverr:
      condition: service_healthy
  networks:
    - sailboat-network
```

---

## Health Monitoring

### Health Endpoint Response

```json
{
  "status": "healthy",
  "services": {
    "flaresolverr": "online",
    "local_llm": "online",
    "redis": "online",
    "qdrant": "online"
  },
  "active_sessions": 2,
  "metrics": {
    "extractions_total": 1523,
    "success_rate": 0.94,
    "avg_quality_score": 0.82,
    "cache_hit_rate": 0.45
  },
  "system_resources": {
    "cpu_percent": 45.2,
    "memory_percent": 62.1,
    "disk_percent": 35.8
  }
}
```

### Graceful Degradation

The service continues operating even when optional dependencies are unavailable:

| Service | If Unavailable |
|---------|----------------|
| FlareSolverr | Skip Cloudflare-protected sites |
| local LLM server | Fall back to regex extraction |
| Redis | Use in-memory caching |
| Qdrant | Disable pattern caching |

---

## Error Handling

### Circuit Breaker Pattern

```python
class CircuitBreaker:
    """Protects against cascading failures"""

    CLOSED = "closed"    # Normal operation
    OPEN = "open"        # Reject all requests
    HALF_OPEN = "half"   # Test recovery

    def __init__(self, failure_threshold=5, recovery_timeout=60):
        self.failure_threshold = failure_threshold
        self.recovery_timeout = recovery_timeout
        self.state = self.CLOSED
        self.failure_count = 0
```

### Retry Logic

```python
async def resilient_request(url: str, max_retries: int = 3):
    """Exponential backoff retry"""
    for attempt in range(max_retries):
        try:
            return await make_request(url)
        except TransientError:
            delay = 2 ** attempt  # 1, 2, 4 seconds
            await asyncio.sleep(delay)
    raise MaxRetriesExceeded(url)
```

---

## Performance Characteristics

### Scalability

- **Concurrent scraping**: Configurable via MAX_CONCURRENT_SCRAPERS
- **Pattern caching**: Reduces LLM calls by 40-60%
- **Connection pooling**: Efficient HTTP client management
- **Async throughout**: Non-blocking I/O

### Metrics

| Metric | Target | Alert |
|--------|--------|-------|
| Extraction success rate | > 90% | < 80% |
| Average quality score | > 0.7 | < 0.5 |
| Cache hit rate | > 40% | < 20% |
| Avg extraction time | < 5s | > 15s |

---

## Architecture Notes

This service uses Crawl4AI as its single scraping engine. Crawl4AI handles browser automation, anti-detection, and JavaScript rendering internally.

### Why Crawl4AI?

| Benefit | Description |
|---------|-------------|
| Single engine | No engine-switching complexity |
| Built-in stealth | Anti-detection handled internally |
| LLM integration | Native support for AI-powered extraction |
| Async by design | Non-blocking I/O throughout |

---

## Related Documentation

- [SCRAPING_SYSTEM_REQUIREMENTS.md](./SCRAPING_SYSTEM_REQUIREMENTS.md) - Requirements and verification checklist
- [SCRAPING_API_REFERENCE.md](./SCRAPING_API_REFERENCE.md) - API endpoint documentation
- [INTEGRATION_PATTERNS.md](./INTEGRATION_PATTERNS.md) - ASP.NET integration patterns
