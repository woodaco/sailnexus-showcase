# Scraping API Reference

> **Base URL**: `http://python-scraper:8001` (Docker) or `http://localhost:8001` (local)
>
> **Authoritative source**: the runtime OpenAPI spec at
> `GET /swagger/v1/swagger.json` (on the .NET backend) is the source of
> truth for every endpoint shape. `scripts/generate-frontend-types.sh`
> consumes that spec to generate the frontend TypeScript clients. This
> document is a human-readable overview — when it drifts from swagger,
> swagger wins.
>
> **Python→.NET callbacks are no longer HTTP.** They flow over Redis
> Streams. See [PYTHON_SCRAPER_ARCHITECTURE.md](./PYTHON_SCRAPER_ARCHITECTURE.md)
> for the stream catalog.

Reference for Python scraper service API endpoints (worker-side) and
the .NET master-side scraper/anti-bot/lifecycle endpoints.

---

## Table of Contents

1. [Authentication](#authentication)
2. [Core Scraping Endpoints](#core-scraping-endpoints)
3. [Session Management](#session-management)
4. [LLM Endpoints](#llm-endpoints)
5. [Health & Monitoring](#health--monitoring)
6. [Semantic Intelligence](#semantic-intelligence)
7. [Boat Extraction](#boat-extraction)
8. [.NET Master Endpoints](#net-master-endpoints)

---

## Authentication

### API Key Authentication

All requests from ASP.NET backend must include:

```http
X-API-Key: {PYTHON_SCRAPER_API_KEY}
```

Requests without valid API key return `401 Unauthorized`.

---

## Core Scraping Endpoints

### POST `/api/v1/scrape`

Scrape a single URL with Crawl4AI engine.

**Request Body**:
```json
{
  "url": "https://example.com/boats/listing-123",
  "run_id": 123,
  "scraper_id": 1,
  "data_type": "boat_listings",
  "config": {
    "extraction_mode": "HYBRID",
    "browser_config": {
      "headless": true,
      "javascript": true,
      "viewport_width": 1920,
      "viewport_height": 1080
    },
    "extraction_strategy": {
      "type": "LLMExtractionStrategy",
      "instruction": "Extract boat listing data"
    }
  }
}
```

**Response** (200 OK):
```json
{
  "success": true,
  "url": "https://example.com/boats/listing-123",
  "extracted_content": {...},
  "html": "<html>...</html>",
  "markdown": "# Boat Listing...",
  "metadata": {
    "title": "2019 Catalina 355",
    "status_code": 200
  },
  "links": {
    "internal": ["..."],
    "external": ["..."]
  },
  "media": {
    "images": ["..."],
    "videos": []
  },
  "processing_time_ms": 2500
}
```

---

### POST `/api/v1/batch`

Scrape multiple URLs with concurrency control.

**Request Body**:
```json
{
  "urls": [
    "https://example.com/boats/1",
    "https://example.com/boats/2",
    "https://example.com/boats/3"
  ],
  "run_id": 123,
  "scraper_id": 1,
  "concurrency": 3,
  "config": {
    "extraction_mode": "HYBRID"
  }
}
```

**Response** (200 OK):
```json
{
  "success": true,
  "total_urls": 3,
  "successful": 3,
  "failed": 0,
  "results": [
    {"url": "...", "success": true, "extracted_content": {...}},
    {"url": "...", "success": true, "extracted_content": {...}},
    {"url": "...", "success": true, "extracted_content": {...}}
  ],
  "processing_time_ms": 7500
}
```

---

### POST `/api/v1/sailboat-discovery`

Sailboat listing discovery with two-phase approach.

**Request Body**:
```json
{
  "url": "https://yachtworld.com/boats-for-sale",
  "run_id": 123,
  "scraper_id": 1,
  "max_pages": 50,
  "max_depth": 3,
  "quality_threshold": 0.25,
  "data_type": "boat_discovery"
}
```

**Response** (200 OK):
```json
{
  "success": true,
  "extracted_data": [
    {
      "title": "2019 Catalina 355",
      "price": 189000,
      "source_url": "https://yachtworld.com/boats/123",
      "make": "Catalina",
      "model": "355",
      "year": 2019,
      "length_overall": 35.5,
      "city": "San Diego",
      "state": "CA",
      "country": "USA"
    }
  ],
  "metadata": {
    "discovery_stats": {
      "total_urls_discovered": 150,
      "sailboat_urls_identified": 45,
      "listing_pages_found": 5,
      "detail_pages_found": 40,
      "duplicates_avoided": 12,
      "pages_scraped": 45
    }
  },
  "quality_scores": {
    "average_extraction_quality": 0.85,
    "completeness": 0.78
  },
  "errors": [],
  "warnings": [],
  "processing_time_ms": 45000
}
```

---

### POST `/api/v1/batch-sailboat-discovery`

Batch sailboat discovery across multiple websites.

**Request Body**:
```json
{
  "urls": [
    "https://yachtworld.com/boats-for-sale",
    "https://boattrader.com/boats/sail",
    "https://boats.com/sailboats"
  ],
  "run_id": 123,
  "scraper_id": 1,
  "max_pages_per_site": 25,
  "max_depth": 3
}
```

**Response** (200 OK):
```json
{
  "success": true,
  "aggregate_stats": {
    "total_websites_processed": 3,
    "total_urls_discovered": 450,
    "total_sailboat_urls_identified": 135,
    "total_sailboat_listings_found": 128,
    "total_duplicates_avoided": 15
  },
  "website_results": [
    {"url": "https://yachtworld.com/...", "listings_found": 45},
    {"url": "https://boattrader.com/...", "listings_found": 52},
    {"url": "https://boats.com/...", "listings_found": 31}
  ],
  "all_extracted_data": [...],
  "processing_time_ms": 120000
}
```

---

### POST `/api/v1/discover`

Discover URLs from a domain using URL seeding.

**Request Body**:
```json
{
  "domain": "yachtworld.com",
  "max_urls": 1000,
  "max_depth": 3,
  "content_patterns": ["sailboat", "yacht", "listing"]
}
```

**Response** (200 OK):
```json
{
  "discovered_urls": [
    "https://yachtworld.com/boats/123",
    "https://yachtworld.com/boats/456"
  ],
  "url_details": {
    "https://yachtworld.com/boats/123": {
      "category": "boat_details",
      "priority_score": 0.9,
      "depth": 2
    }
  },
  "total_discovered": 150,
  "seed_url": "https://yachtworld.com",
  "max_depth_reached": 3
}
```

---

### POST `/api/v1/explore`

Explore website structure using deep crawling.

**Request Body**:
```json
{
  "url": "https://example.com",
  "max_pages": 50,
  "analyze_structure": true
}
```

---

### POST `/api/v1/analyze`

Analyze website structure and recommend scraping strategy.

**Request Body**:
```json
{
  "url": "https://example.com"
}
```

**Response** (200 OK):
```json
{
  "base_url": "https://example.com",
  "domain": "example.com",
  "site_structure": {
    "site_type": "marketplace",
    "depth_levels": {"1": 10, "2": 45, "3": 120}
  },
  "navigation_analysis": {
    "pagination_type": "numbered",
    "has_infinite_scroll": false
  },
  "content_patterns": {
    "listing_patterns": ["/boats/", "/listing/"],
    "detail_patterns": ["/boat/\\d+"]
  },
  "crawling_strategy": {
    "primary_strategy": "breadth_first",
    "recommended_depth": 3
  },
  "recommended_settings": {
    "use_javascript": true,
    "wait_for_selector": ".listing-grid",
    "scroll_to_bottom": false
  }
}
```

---

## Session Management

### POST `/api/v1/session`

Create a new scraping session.

**Request Body**:
```json
{
  "session_id": "custom-session-123",
  "config": {
    "browser_type": "chromium",
    "headless": true
  }
}
```

### GET `/api/v1/session/{session_id}`

Get session status and results.

### POST `/api/v1/session/{session_id}/stop`

Stop an active scraping session.

### DELETE `/api/v1/session/{session_id}`

Destroy session and cleanup resources.

### GET `/api/v1/sessions`

List all active scraping sessions.

---

## LLM Endpoints

### POST `/api/v1/llm/extract-data`

Extract structured data from HTML using local LLM server.

**Request Body**:
```json
{
  "html": "<html>...</html>",
  "extraction_template": "Extract boat listing: title, price, make, model, year, length",
  "model": "gemma3:4b"
}
```

**Response** (200 OK):
```json
{
  "success": true,
  "data": {
    "title": "2019 Catalina 355",
    "price": 189000,
    "make": "Catalina",
    "model": "355",
    "year": 2019,
    "length": 35.5
  },
  "model_used": "gemma3:4b",
  "confidence": 0.92
}
```

### POST `/api/v1/llm/analyze-boat-condition`

Analyze boat condition from images and description.

### POST `/api/v1/llm/market-prediction`

Generate market prediction for a sailboat.

### POST `/api/v1/llm/estimate-market-value`

Estimate market value based on comparables.

### POST `/api/v1/llm/natural-language-search`

Convert natural language to structured search criteria.

**Request Body**:
```json
{
  "query": "blue water cruiser under 200k with at least 40 feet",
  "user_id": "user-123"
}
```

**Response** (200 OK):
```json
{
  "structured_criteria": {
    "boat_type": "sailboat",
    "min_length": 40,
    "max_price": 200000,
    "features": ["blue_water"]
  }
}
```

### GET `/api/v1/llm/models`

List available LLM models.

### GET `/api/v1/llm/health`

Check LLM service health.

---

## Health & Monitoring

### GET `/health`

Basic health check.

**Response** (200 OK):
```json
{
  "status": "healthy",
  "service": "python-scraper",
  "version": "1.0.0"
}
```

### GET `/api/v1/health`

Detailed health check with service dependencies.

**Response** (200 OK):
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
  "system_resources": {
    "cpu_percent": 45.2,
    "memory_percent": 62.1,
    "disk_percent": 35.8
  }
}
```

### GET `/api/v1/monitoring/health`

Detailed system health with component status.

**Query Parameters**:
- `check_type`: `basic` | `detailed` | `deep`

### GET `/api/v1/monitoring/errors`

Get error statistics.

**Query Parameters**:
- `time_window`: seconds (default: 3600)

### GET `/api/v1/monitoring/performance`

Get performance metrics.

### GET `/api/v1/validation/status`

Get validation and service status.

### POST `/api/v1/validation/run`

Run end-to-end validation.

### POST `/api/v1/validation/force-recovery/{service_name}`

Force recovery for a specific service.

---

## Semantic Intelligence

### POST `/api/v1/semantic/cluster`

Cluster boat listings by semantic similarity.

**Request Body**:
```json
{
  "listings": [
    {"id": 1, "title": "...", "description": "..."},
    {"id": 2, "title": "...", "description": "..."}
  ],
  "num_clusters": 5
}
```

### POST `/api/v1/semantic/analyze`

Perform semantic analysis on listings.

### POST `/api/v1/semantic/market-intelligence`

Generate market intelligence insights.

### POST `/api/v1/semantic/recommendations`

Generate personalized boat recommendations.

### POST `/api/v1/semantic/search`

Semantic search on boat listings.

---

## Boat Extraction

### POST `/api/v1/boat-extraction/discover-boats`

Start boat discovery extraction job.

**Request Body**:
```json
{
  "urls": ["https://sailboatdata.com/sailboat/catalina-355"],
  "extraction_type": "specifications"
}
```

**Response** (200 OK):
```json
{
  "job_id": "job-abc-123",
  "status": "started",
  "urls_queued": 1
}
```

### GET `/api/v1/boat-extraction/job/{job_id}`

Get extraction job status.

### GET `/api/v1/boat-extraction/results/{job_id}`

Get extraction job results.

### POST `/api/v1/boat-extraction/specifications`

Extract detailed boat specifications.

---

## .NET Master Endpoints

The following endpoints live on the ASP.NET backend. Full shapes live
in the OpenAPI spec — only the surface area is listed here.

### Scraper management — `/api/scrapers/*`
- `GET    /api/scrapers` — list configurations
- `GET    /api/scrapers/{id}` — detail
- `POST   /api/scrapers/{id}/run` — start a run
- `POST   /api/scrapers/{id}/cancel` — request cancellation (sets
  `scraper:run:{runId}:cancel_requested`)
- `GET    /api/scrapers/{id}/runs` — run history

### Scraper worker lifecycle — `/api/scrapers/lifecycle/*`
Called by the Python worker on boot/shutdown. This is the only
HTTP surface Python uses against the master; all result payloads go
via Redis Streams.

- `POST   /api/scrapers/lifecycle/register`
- `POST   /api/scrapers/lifecycle/deregister`
- `POST   /api/scrapers/lifecycle/heartbeat` (legacy — heartbeats now
  flow on `scraper:heartbeat` stream)

### Anti-bot observability — `/api/anti-bot/*`
- `GET    /api/anti-bot/status` — per-domain learner / breaker /
  session-pool snapshot (10s cache)
- `POST   /api/anti-bot/reset/{domain}`
- `POST   /api/anti-bot/reset-all`

### Anti-bot configuration — `/api/AntiBotConfiguration`
CRUD over the single-row anti-bot config (rate limits, session TTLs,
breaker thresholds, protected domains, UA strings).

### Scraper service configuration — `/api/ScraperServiceConfiguration`
CRUD over scraper-service-wide configuration (concurrency caps,
extraction thresholds, …).

> **Callbacks from Python are not HTTP.** They are published to Redis
> Streams (`scraper:status`, `scraper:listings`, `scraper:progress`,
> `scraper:semantic`, `scraper:heartbeat`, `scraper:errors`,
> `scraper:enrichment`, `scraper:fixture`, `scraper:worker`) and
> consumed by `ScraperStreamConsumerService`. See
> [PYTHON_SCRAPER_ARCHITECTURE.md](./PYTHON_SCRAPER_ARCHITECTURE.md)
> for stream kinds and envelope schemas.

---

## Error Responses

All endpoints return errors in this format:

```json
{
  "success": false,
  "error": "Error message",
  "error_code": "EXTRACTION_FAILED",
  "details": {
    "url": "https://example.com",
    "stage": "llm_extraction"
  }
}
```

### Common Error Codes

| Code | Description |
|------|-------------|
| `INVALID_URL` | URL is malformed or unreachable |
| `CLOUDFLARE_BLOCKED` | FlareSolverr failed to bypass |
| `EXTRACTION_FAILED` | Data extraction failed |
| `LLM_TIMEOUT` | LLM request timed out |
| `LLM_UNAVAILABLE` | LLM service not reachable |
| `VALIDATION_ERROR` | Request validation failed |
| `RATE_LIMITED` | Too many requests |

---

## Rate Limits

| Endpoint Category | Limit |
|-------------------|-------|
| Scraping endpoints | 10 req/min |
| Discovery endpoints | 5 req/min |
| LLM endpoints | 20 req/min |
| Health endpoints | Unlimited |

