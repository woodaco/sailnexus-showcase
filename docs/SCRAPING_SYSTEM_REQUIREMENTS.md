# Scraping System Requirements & Specifications

Requirements, data flow, and verification checklist for the SailNexus scraping system.

---

## Table of Contents

1. [System Overview](#system-overview)
2. [Data Requirements](#data-requirements)
3. [End-to-End Flow](#end-to-end-flow)
4. [Service Dependencies](#service-dependencies)
5. [API Contracts](#api-contracts)
6. [Callback Protocol](#callback-protocol)
7. [Extraction Pipeline](#extraction-pipeline)
8. [Quality Assurance](#quality-assurance)
9. [Verification Checklist](#verification-checklist)
10. [Troubleshooting Guide](#troubleshooting-guide)

---

## System Overview

The scraping system follows a **master-worker architecture**:

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                           MASTER-WORKER ARCHITECTURE                         │
├─────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│  ┌──────────────────────┐          ┌──────────────────────┐                 │
│  │   Svelte Frontend    │◄────────►│   ASP.NET Backend    │                 │
│  │                      │ SignalR  │      (MASTER)        │                 │
│  │  - Dashboard UI      │          │                      │                 │
│  │  - Real-time status  │          │  - Orchestration     │                 │
│  │  - Scraper controls  │          │  - Database (SQL)    │                 │
│  └──────────────────────┘          │  - Business logic    │                 │
│                                    │  - SignalR hubs      │                 │
│                                    └──────────┬───────────┘                 │
│                                               │                              │
│                              HTTP API ────────┼──────── HTTP Callbacks      │
│                                               │                              │
│                                    ┌──────────▼───────────┐                 │
│                                    │   Python Scraper     │                 │
│                                    │      (WORKER)        │                 │
│                                    │                      │                 │
│                                    │  - Crawl4AI engine   │                 │
│                                    │  - FlareSolverr      │                 │
│                                    │  - Local LLM     │                 │
│                                    │  - URL discovery     │                 │
│                                    │  - Data extraction   │                 │
│                                    └──────────────────────┘                 │
│                                                                              │
└─────────────────────────────────────────────────────────────────────────────┘
```

### Key Principles

1. **Stateless Worker**: Python service has no database access; all persistence via ASP.NET
2. **Streams-Based Callback**: Python publishes typed envelopes onto Redis Streams (`scraper:status`, `scraper:progress`, `scraper:listings`, etc.); .NET consumes via `ScraperStreamConsumerService`. See [INTEGRATION_PATTERNS.md](./INTEGRATION_PATTERNS.md) and [FEATURE_MAP.md](./FEATURE_MAP.md#redis-streams-canonical-inventory).
3. **Narrow HTTP Lifecycle**: Python calls back to `.NET` over HTTP only for boot/shutdown/registration at `/api/scrapers/lifecycle/*`.
4. **Real-Time Updates**: SignalR broadcasts originate from the stream consumer (not from inbound HTTP) and reach connected frontends.
5. **Graceful Degradation**: Services start even if optional dependencies unavailable.

---

## Data Requirements

### Minimum Required Fields (BoatListing Entity)

These fields **MUST** be extracted for a listing to be saved:

| Field | Type | Max Length | Validation | Description |
|-------|------|------------|------------|-------------|
| `Title` | string | 200 | Required, non-empty | Listing title/name |
| `SourceUrl` | string | 500 | Required, valid URL | Link to original listing |
| `Source` | string | 100 | Required | Website name (YachtWorld, etc.) |
| `Price` | decimal | 18,2 | Required, > 0 | Asking price in USD |

### Strongly Recommended Fields

These fields significantly improve listing quality and user experience:

| Field | Type | Max Length | Description |
|-------|------|------------|-------------|
| `Make` | string | 100 | Manufacturer (Catalina, Beneteau) |
| `Model` | string | 100 | Model name (380, Oceanis 41) |
| `Year` | int | - | Year of manufacture |
| `LengthOverall` | decimal | 8,2 | Length in feet (LOA) |
| `Description` | string | MAX | Full listing description |
| `MainImageUrl` | string | 500 | Primary photo URL |
| `City` | string | 100 | Location city |
| `State` | string | 50 | Location state/province |
| `Country` | string | 50 | Location country |
| `BoatType` | string | 50 | Sailboat, Catamaran, etc. |

### Optional Specification Fields

| Category | Fields |
|----------|--------|
| **Dimensions** | `Beam`, `Draft`, `Displacement` |
| **Sail** | `RigType`, `MainsailArea`, `JibArea`, `TotalSailArea` |
| **Hull** | `HullMaterial`, `HullConfiguration`, `KeelType` |
| **Engine** | `EngineType`, `EngineMake`, `EngineHorsepower`, `EngineYear`, `EngineHours` |
| **Accommodations** | `Berths`, `Heads`, `Cabins` |
| **Capacities** | `FuelCapacity`, `WaterCapacity`, `HoldingTankCapacity` |
| **Broker** | `BrokerName`, `BrokerCompany`, `BrokerPhone`, `BrokerEmail`, `SellerType` |
| **Condition** | `Condition`, `LastSurveyDate`, `Surveyor` |
| **Features** | `Equipment` (JSON), `Electronics` (JSON), `Safety` (JSON) |

### Data Quality Constraints

```csharp
// Validation rules applied during import
MinPrice = 1000 USD
MaxPrice = 10,000,000 USD
MinLength = 10 feet
MaxLength = 200 feet
MinYear = 1950
MaxYear = CurrentYear + 2
```

---

## End-to-End Flow

### Complete Scraping Pipeline

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                         COMPLETE SCRAPING PIPELINE                           │
├─────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│  1. USER CLICKS "START SCRAPER"                                             │
│     └─► Frontend → POST /api/scrapers/{id}/run                              │
│                                                                              │
│  2. ASP.NET CREATES RUN & NOTIFIES                                          │
│     └─► Creates ScraperRun in DB (Status: Running)                          │
│     └─► SignalR: ScrapingStarted                                            │
│                                                                              │
│  3. ASP.NET CALLS PYTHON SERVICE                                            │
│     └─► POST http://python-scraper:8001/api/v1/scrape                       │
│     └─► Payload: run_id, scraper_id, url, data_type, config                 │
│                                                                              │
│  4. PYTHON DISCOVERS URLS                                                   │
│     └─► URL Discovery Service fetches seed URL                              │
│     └─► Uses FlareSolverr if Cloudflare detected                            │
│     └─► Returns list of discovered boat listing URLs                        │
│                                                                              │
│  5. PYTHON SCRAPES EACH PAGE                                                │
│     └─► Crawl4AI fetches HTML → Markdown                                    │
│     └─► ContentAnalyzer analyzes site structure                             │
│     └─► SemanticClassifier assesses content quality                         │
│     └─► LLMProcessor extracts structured boat data                          │
│     └─► Returns JSON array of boats                                         │
│                                                                              │
│  6. PYTHON PUBLISHES TO REDIS STREAMS                                       │
│     └─► XADD scraper:status     (run lifecycle)                             │
│     └─► XADD scraper:progress   (%, stage, current URL)                     │
│     └─► XADD scraper:listings   (extracted boats)                           │
│     └─► XADD scraper:errors / heartbeat / semantic as appropriate           │
│                                                                              │
│  7. ASP.NET ScraperStreamConsumerService READS + DISPATCHES                 │
│     └─► XREADGROUP sailnexus-backend → typed manager calls                  │
│     └─► IScraperIdempotencyService keys on (stream, messageId)              │
│     └─► Creates/Updates BoatListing entities, broadcasts via SignalR        │
│     └─► XACK after persistence                                              │
│                                                                              │
│  8. USER SEES RESULTS                                                       │
│     └─► SignalR: ScrapingCompleted                                          │
│     └─► Dashboard shows new listings count                                  │
│     └─► Boat listings appear in search results                              │
│                                                                              │
└─────────────────────────────────────────────────────────────────────────────┘
```

### Sequence Diagram

```
User        Frontend       ASP.NET        Python         FlareSolverr    Local LLM server
 │            │              │              │                 │            │
 │──Click────►│              │              │                 │            │
 │            │──POST /run──►│              │                 │            │
 │            │              │──Create Run──│                 │            │
 │            │◄──SignalR────│              │                 │            │
 │            │              │──POST /scrape───────────────►│              │
 │            │              │              │──GET seed_url──►│            │
 │            │              │              │◄──HTML──────────│            │
 │            │              │              │                 │            │
 │            │              │              │──Extract prompt─────────────►│
 │            │              │              │◄──JSON data─────────────────│
 │            │              │              │                 │            │
 │            │              │              │──XADD scraper:listings──►(Redis)
 │            │              │              │──XADD scraper:status────►(Redis)
 │            │              │◄──XREADGROUP from stream consumer─────────│
 │            │              │──Save listings + broadcast via SignalR    │
 │            │◄──SignalR────│              │                 │            │
 │◄───UI─────►│              │              │                 │            │
```

---

## Service Dependencies

### Required Services

| Service | Port | Container Name | Purpose | Health Check |
|---------|------|----------------|---------|--------------|
| **ASP.NET Backend** | 7106 | - | Master orchestrator | `/health` |
| **Python Scraper** | 8001 | python-scraper | Worker service | `/api/v1/health` |
| **FlareSolverr** | 8191 | flaresolverr | Headless-browser fetch fallback | `/` |
| **SQL Server** | 1433 | - | Data persistence | TCP connect |

### Recommended Services

| Service | Port | Container Name | Purpose | Fallback |
|---------|------|----------------|---------|----------|
| **Fleet LLM gate** | 1236 (clawbox) | - | LLM extraction | Regex-based extraction |
| **Redis** | 6379 | redis | Caching, sessions | In-memory cache |
| **Qdrant** | 6333 | qdrant | Vector search, patterns | No pattern caching |

### Docker Network Configuration

```yaml
# docker-compose.yml network setup
networks:
  sailboat-network:
    driver: bridge
    ipam:
      config:
        - subnet: 172.20.0.0/16

# Container hostnames within network:
# - python-scraper:8001
# - flaresolverr:8191
# - redis:6379
# - qdrant:6333
```

### Environment Variables

```bash
# Python Scraper Service
PYTHON_SERVICE_PORT=8001
ASPNET_BASE_URL=https://host.docker.internal:7106
FLARESOLVERR_URL=http://flaresolverr:8191
LLM_URL=http://llm-gate.example.internal:1236  # fleet gate (never a node directly)
LLM_MODEL=fleet-default
REDIS_URL=redis://:password@redis:6379/0
QDRANT_URL=http://qdrant:6333
PYTHON_SCRAPER_API_KEY=your-secure-key

# ASP.NET Backend
PythonScraperService__BaseUrl=http://localhost:8001
PythonScraperService__ApiKey=your-secure-key
```

---

## API Contracts

### Python Service Endpoints

#### Core Scraping

| Endpoint | Method | Purpose |
|----------|--------|---------|
| `/api/v1/scrape` | POST | Single URL scraping with Crawl4AI |
| `/api/v1/batch` | POST | Batch URL processing |
| `/api/v1/sailboat-discovery` | POST | Sailboat discovery (two-phase) |
| `/api/v1/batch-sailboat-discovery` | POST | Multi-site sailboat discovery |
| `/api/v1/discover` | POST | URL discovery from domain |
| `/api/v1/explore` | POST | Website exploration |
| `/api/v1/analyze` | POST | Website structure analysis |

#### LLM & Extraction

| Endpoint | Method | Purpose |
|----------|--------|---------|
| `/api/v1/llm/extract-data` | POST | LLM-based data extraction |
| `/api/v1/llm/analyze-boat-condition` | POST | Boat condition analysis |
| `/api/v1/llm/natural-language-search` | POST | NL to structured search |

#### Health & Monitoring

| Endpoint | Method | Purpose |
|----------|--------|---------|
| `/health` | GET | Basic health check |
| `/api/v1/health` | GET | Detailed health |
| `/api/v1/monitoring/health` | GET | Detailed system status |
| `/api/v1/validation/status` | GET | Service validation status |

### Scraping Request Format

```json
{
  "url": "https://example.com/boats",
  "run_id": 123,
  "scraper_id": 1,
  "data_type": "boat_discovery",
  "use_intelligent_discovery": true,
  "max_pages": 50,
  "max_depth": 3,
  "config": {
    "extraction_mode": "HYBRID",
    "quality_threshold": 0.6,
    "browser_config": {
      "headless": true,
      "javascript": true
    }
  }
}
```

### Scraping Response Format

```json
{
  "success": true,
  "extracted_data": [
    {
      "title": "2019 Catalina 355",
      "price": 189000,
      "source_url": "https://example.com/boats/123",
      "make": "Catalina",
      "model": "355",
      "year": 2019,
      "length_overall": 35.5,
      "description": "...",
      "main_image_url": "https://..."
    }
  ],
  "metadata": {
    "total_urls_discovered": 150,
    "sailboat_urls_identified": 45,
    "pages_scraped": 45,
    "extraction_quality": 0.85
  },
  "errors": [],
  "warnings": [],
  "processing_time_ms": 12500
}
```

---

## Callback Protocol — Redis Streams

There are **no HTTP callback endpoints** for status / progress /
listings. Python publishes typed envelopes onto per-domain Redis
streams; `.NET`'s `ScraperStreamConsumerService` reads them via
`XREADGROUP` and dispatches to typed manager calls.

Full inventory: [FEATURE_MAP.md](./FEATURE_MAP.md#redis-streams-canonical-inventory).
Wire-level examples + envelope shapes: [INTEGRATION_PATTERNS.md](./INTEGRATION_PATTERNS.md).

### Stream summary

| Stream | Purpose | Schema |
|---|---|---|
| `scraper:status` | Run lifecycle (`running`, `completed`, `failed`, `cancelled`) | `DTOs/Scrapers/Streams/StatusPayload.cs` ↔ `scraper_service/streams/schemas.py` |
| `scraper:progress` | Progress %, stage, current URL | `DTOs/Scrapers/Streams/ProgressPayload.cs` |
| `scraper:listings` | Extracted boats (batch) | `DTOs/Scrapers/Streams/ListingsPayload.cs` |
| `scraper:semantic` | Per-listing semantic payloads (clusters, scores) | `DTOs/Scrapers/Streams/SemanticPayload.cs` |
| `scraper:errors` | Error events with stack trace | `DTOs/Scrapers/Streams/ErrorPayload.cs` |
| `scraper:heartbeat` | Liveness pings | `DTOs/Scrapers/Streams/HeartbeatPayload.cs` |

### Publish (Python)

```python
from scraper_service.streams import get_callback_publisher

publisher = get_callback_publisher()
await publisher.report_status(run_id, scraper_configuration_id=s_id, status="completed")
await publisher.report_progress(run_id, progress_pct=42.0, stage="extracting",
                                items_found=150, items_processed=45)
await publisher.report_listings_found(run_id, scraper_configuration_id=s_id,
                                      listings=extracted)
```

### Consume (.NET)

`Services/Scrapers/Streams/ScraperStreamConsumerService.cs`. One
consumer group `sailnexus-backend` per stream. Idempotency via
`IScraperIdempotencyService` keyed on `(stream, messageId)`. Pending
messages idle >60s are claimed via `XAUTOCLAIM`.

### Cancellation

Redis key `scraper:run:{runId}:cancel_requested` (24h TTL). `.NET`
sets it via `IScraperCancellationSignal`; Python polls via
`CancellationSignal.is_cancel_requested()`. Terminal status clears
the key.

### HTTP lifecycle (the only HTTP callback path)

`/api/scrapers/lifecycle/*` — Python calls home over HTTP for
boot, shutdown, and registration only. Not used for status,
progress, or results.

---

## Extraction Pipeline

### Multi-Stage Intelligent Pipeline

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                       EXTRACTION PIPELINE STAGES                             │
├─────────────────────────────────────────────────────────────────────────────┤
│                                                                              │
│  STAGE 1: PAGE FETCH                                                        │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  URL → [Try aiohttp] → [403/Cloudflare?] → [FlareSolverr] → HTML    │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                    │                                         │
│                                    ▼                                         │
│  STAGE 2: CONTENT CONVERSION                                                │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  HTML → [Crawl4AI] → Markdown (rendered page content)               │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                    │                                         │
│                                    ▼                                         │
│  STAGE 3: CONTENT ANALYSIS                                                  │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  [ContentAnalyzer]                                                   │   │
│  │   - Site type (marketplace, catalog, directory)                     │   │
│  │   - Navigation patterns (pagination, load-more)                     │   │
│  │   - Dynamic loading detection                                       │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                    │                                         │
│                                    ▼                                         │
│  STAGE 4: SEMANTIC CLASSIFICATION                                           │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  [SemanticClassifier]                                                │   │
│  │   - Content type (listing, category, search_results)                │   │
│  │   - Quality assessment (completeness, density)                      │   │
│  │   - Extraction recommendation (extract/skip)                        │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                    │                                         │
│                                    ▼                                         │
│  STAGE 5: LLM EXTRACTION                                                    │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  [LLMProcessor] → Local LLM server                                           │   │
│  │   - Check pattern cache (Qdrant vector similarity)                  │   │
│  │   - If cached: Apply cached pattern (fast)                          │   │
│  │   - If not: Send to Local LLM server with schema                           │   │
│  │   - Parse JSON response                                             │   │
│  │   - Validate against schema                                         │   │
│  │   - Cache high-quality patterns                                     │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                    │                                         │
│                                    ▼                                         │
│  STAGE 6: QUALITY ASSESSMENT                                                │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  Quality Score = weighted average of:                                │   │
│  │   - Completeness (40%): non_null_fields / total_fields              │   │
│  │   - Semantic Relevance (20%): domain relevance score                │   │
│  │   - Schema Compliance (20%): required_fields_present                │   │
│  │   - Content Accuracy (10%): type-specific validation                │   │
│  │   - Extraction Confidence (10%): LLM output clarity                 │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                    │                                         │
│                                    ▼                                         │
│  STAGE 7: OUTPUT                                                            │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  Structured Boat Data (JSON) → Callback to ASP.NET → Database       │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
└─────────────────────────────────────────────────────────────────────────────┘
```

### Extraction Strategies

| Strategy | When Used | Speed | Accuracy |
|----------|-----------|-------|----------|
| **Pattern Reuse** | Similar page to cached pattern (>0.75 similarity) | Very Fast | High |
| **LLM Extraction** | New page structure | Slow | Very High |
| **Hybrid** | Structured site with some dynamic content | Medium | High |
| **Fallback Regex** | LLM unavailable or timeout | Fast | Medium |

### Boat Listing JSON Schema

```json
{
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

## Quality Assurance

### Data Validation Rules

```csharp
// Applied during import
public class BoatListingValidator
{
    public bool Validate(BoatListingDto listing)
    {
        // Required fields
        if (string.IsNullOrEmpty(listing.Title)) return false;
        if (string.IsNullOrEmpty(listing.SourceUrl)) return false;
        if (string.IsNullOrEmpty(listing.Source)) return false;
        if (listing.Price <= 0) return false;

        // Range validation
        if (listing.Price < 1000 || listing.Price > 10_000_000) return false;
        if (listing.LengthOverall < 10 || listing.LengthOverall > 200) return false;
        if (listing.Year < 1950 || listing.Year > DateTime.Now.Year + 2) return false;

        return true;
    }
}
```

### Duplicate Detection

```sql
-- Unique constraint
CREATE UNIQUE INDEX IX_BoatListings_Source_ExternalId
ON BoatListings (Source, ExternalListingId)
WHERE ExternalListingId IS NOT NULL;
```

### Quality Metrics

| Metric | Target | Alert Threshold |
|--------|--------|-----------------|
| Extraction success rate | > 90% | < 80% |
| Average quality score | > 0.7 | < 0.5 |
| Listings with images | > 80% | < 60% |
| Listings with full specs | > 50% | < 30% |

---

## Verification Checklist

### Pre-Deployment Verification

- [ ] **Docker Services Running**
  ```bash
  docker ps | grep -E "python-scraper|flaresolverr|redis|qdrant"
  ```

- [ ] **Service Health Checks**
  ```bash
  curl http://localhost:8001/api/v1/health
  curl http://localhost:8191/
  curl http://llm-gate.example.internal:1236/v1/models
  ```

- [ ] **API Keys Match**
  - Check `PYTHON_SCRAPER_API_KEY` in Python .env
  - Check `PythonScraperService:ApiKey` in ASP.NET appsettings

- [ ] **Network Connectivity**
  ```bash
  # From Python container
  docker exec python-scraper curl -k https://host.docker.internal:7106/health
  docker exec python-scraper curl http://flaresolverr:8191/
  ```

- [ ] **LLM Model Available**
  ```bash
  curl -s http://llm-gate.example.internal:1236/v1/models | grep fleet-default
  ```

- [ ] **Database Connected**
  ```bash
  dotnet ef database update --context SailboatNexusContext
  ```

- [ ] **SignalR Hubs Accessible**
  - WebSocket connection to `/scraperHub`
  - nginx routing configured for hub endpoints

### Runtime Verification

- [ ] **Start Scraper Test**
  1. Click "Start Scraper" in admin dashboard
  2. Verify SignalR notification received
  3. Check Python logs for request received
  4. Verify FlareSolverr used for protected sites
  5. Confirm callback received by ASP.NET
  6. Verify listings saved to database

- [ ] **Error Handling Test**
  1. Stop FlareSolverr container
  2. Start scraper targeting Cloudflare-protected site
  3. Verify graceful degradation
  4. Verify error reported via callback

---

## Troubleshooting Guide

### Common Issues

#### "0 Items Discovered"

**Symptoms**: Scraper completes but finds no URLs

**Causes & Solutions**:
1. **Cloudflare blocking**: FlareSolverr not working
   - Check FlareSolverr container health
   - Verify FLARESOLVERR_URL environment variable

2. **URL discovery using plain HTTP**: Fixed in Dec 2024
   - URL discovery now uses FlareSolverr fallback

3. **Site structure changed**: Patterns don't match
   - Run `/api/v1/analyze` to update site analysis

#### "Callback Failed"

**Symptoms**: Python extracts data but ASP.NET doesn't receive it

**Causes & Solutions**:
1. **API key mismatch**
   - Verify `X-API-Key` header matches both services

2. **Network isolation**
   - Check `ASPNET_BASE_URL` reachable from Python container

3. **SSL certificate issues**
   - Use `host.docker.internal` for local development

#### "LLM Extraction Failed"

**Symptoms**: Falls back to regex extraction, low quality

**Causes & Solutions**:
1. **LLM server not accessible**
   - Verify LLM_URL points to host machine IP (not localhost)

2. **Model not loaded**
   - Load the model in your LLM server

3. **Timeout**: Content too large
   - LLM has 120 second timeout; large pages may fail

#### "SignalR Disconnected"

**Symptoms**: No real-time updates in dashboard

**Causes & Solutions**:
1. **nginx routing incorrect** (Fixed Dec 2024)
   - Hubs now routed via regex pattern matching

2. **JWT token expired**
   - Refresh authentication token

3. **WebSocket not upgraded**
   - Check nginx `proxy_set_header Upgrade` configuration

---

## Appendix: Key File Locations

### ASP.NET Backend

| Component | Path |
|-----------|------|
| Scraper Controller | `Controllers/ScraperController.cs` |
| Stream Consumer | `Services/Scrapers/Streams/ScraperStreamConsumerService.cs` (replaces legacy callback controller — see CLAUDE.md) |
| Python Scraper Manager | `Managers/Concrete/PythonScraperManager.cs` |
| Scraper Data Engine | `Engines/Concrete/ScraperDataEngine.cs` |
| BoatListing Model | `Models/Listings/BoatListing.cs` |
| SignalR Hub | `Hubs/ScraperHub.cs` |

### Python Scraper Service

| Component | Path |
|-----------|------|
| Main API | `scraper_service/api/crawl4ai_api.py` |
| URL Discovery | `scraper_service/adaptive/url_discovery_service.py` |
| Orchestrator | `scraper_service/engines/` |
| LLM Processor | `scraper_service/extraction/` |
| ASP.NET HTTP client | `scraper_service/integrations/aspnet_http_client.py` |
| Callback publisher (Redis Streams) | `scraper_service/integrations/callback_publisher.py` |
| Anti-bot fetch pipeline | `scraper_service/integrations/anti_bot/` |

### Configuration

| File | Purpose |
|------|---------|
| `docker-compose.yml` | Service orchestration |
| `config/nginx/nginx.conf` | Reverse proxy configuration |
| `scraper_service/.env` | Python environment variables |
| `appsettings.json` | ASP.NET configuration |

