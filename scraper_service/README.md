# Python Scraper Service

A production-grade FastAPI microservice for web scraping, data extraction, and semantic intelligence. This service acts as the worker component in the SailNexus master-worker architecture, handling all scraping operations, LLM-powered data extraction, and semantic analysis.

## Overview

The Python Scraper Service provides:

- **Web Scraping**: Powered by Crawl4AI for robust browser automation and content extraction
- **LLM Data Extraction**: Local LLM server integration for intelligent data extraction from web pages
- **Boat Discovery**: Specialized workflows for discovering and extracting boat listing data
- **Semantic Intelligence**: Clustering, market analysis, and recommendation engines
- **Adaptive Learning**: Self-improving extraction patterns based on feedback
- **Real-time Integration**: Webhook callbacks to the .NET backend for status updates

## Architecture

```
ASP.NET Core Backend (Master)
        |
        v
Python Scraper Service (Worker)
        |
        +-- Crawl4AI Engine (Browser Automation)
        +-- LLM Client (LLM Extraction)
        +-- Vector Service (Qdrant/In-Memory)
        +-- Semantic Intelligence (sklearn)
        +-- ASP.NET Callback Client
```

## Prerequisites

- **Python**: 3.11+ (3.11 recommended for Docker builds)
- **Node.js/npm**: Not required for this service
- **.NET Backend**: Must be running and accessible for configuration

### External Services (Optional but Recommended)

| Service | Purpose | Default Port |
|---------|---------|--------------|
| Local LLM server | LLM-powered data extraction | 1234 |
| Qdrant | Vector database for semantic search | 6333 |
| Redis | Caching and session storage | 6379 |
| FlareSolverr | Cloudflare bypass | 8191 |

The service operates in graceful degradation mode - it will start and function with reduced capabilities if external services are unavailable.

## Setup Instructions

### 1. Clone and Navigate

```bash
cd scraper_service
```

### 2. Create Virtual Environment

**Windows (PowerShell):**
```powershell
python -m venv venv
.\venv\Scripts\Activate.ps1
```

**Linux/macOS:**
```bash
python -m venv venv
source venv/bin/activate
```

### 3. Install Dependencies

```bash
pip install -r requirements.txt
```

For Windows-specific dependencies (if needed):
```bash
pip install -r requirements_windows.txt
```

### 4. Install Playwright Browsers (Required for Crawl4AI)

```bash
playwright install chromium
crawl4ai-setup
```

### 5. Configure Environment

Copy the template and configure your environment:

```bash
cp .env.template .env
```

Edit `.env` with your settings (see Environment Variables section below).

### 6. Ensure .NET Backend is Running

The Python service fetches ALL configuration from the .NET backend database. Ensure the backend is running:

```bash
# From the main project root
dotnet run
```

## Environment Variables

The service uses a minimal bootstrap configuration. **All other settings are loaded from the database via the .NET API.**

### Required Bootstrap Variables

```env
# Authentication credentials for .NET backend communication
PYTHON_SCRAPER_API_KEY=your_api_key_here
REQUEST_SIGNING_SECRET=your_signing_secret_here

# Backend URL (where to fetch configuration)
ASPNET_BASE_URL=http://localhost:7106
```

### Optional Variables

```env
# Log level (DEBUG, INFO, WARNING, ERROR, CRITICAL)
LOG_LEVEL=INFO

# Environment (development, production)
ENVIRONMENT=development
```

### Database-Managed Configuration

The following settings are managed in the database and fetched from the .NET API:

- LLM server URL, model, and settings
- Redis URL and credentials
- Qdrant URL
- FlareSolverr URL
- Scraper settings (timeouts, concurrency, etc.)
- Quality thresholds
- Resilience settings (retries, circuit breaker)
- Image processing settings

To modify these, use the application UI or update the database directly.

## Running the Service

### Development Mode

**Direct execution:**
```bash
python main.py
```

**With Uvicorn (recommended):**
```bash
uvicorn main:app --host 0.0.0.0 --port 8001 --reload
```

**Using the startup wrapper (includes dependency checks):**
```bash
python start_service.py
```

### Production Mode

```bash
uvicorn main:app --host 0.0.0.0 --port 8001 --workers 4
```

## API Endpoints

### Health Check

| Endpoint | Method | Description |
|----------|--------|-------------|
| `/health` | GET | Comprehensive health status |
| `/health/basic` | GET | Basic liveness check |
| `/health/detailed` | GET | Detailed diagnostics |
| `/health/services` | GET | External service status |
| `/health/config` | GET | Configuration status |
| `/health/resilience` | GET | Circuit breaker and retry stats |

### Scraping Endpoints (`/api/v1`)

| Endpoint | Method | Description |
|----------|--------|-------------|
| `/api/v1/scrape` | POST | Scrape a single URL |
| `/api/v1/scrape/batch` | POST | Batch scrape multiple URLs |
| `/api/v1/scrape/adaptive` | POST | Adaptive scraping with learning |
| `/api/v1/scrape/status/{session_id}` | GET | Get scraping session status |
| `/api/v1/scrape/cancel/{session_id}` | POST | Cancel a scraping session |

### Boat Extraction (`/api/v1/boat-extraction`)

| Endpoint | Method | Description |
|----------|--------|-------------|
| `/api/v1/boat-extraction/discover-boats` | POST | Extract boat listings from URLs |
| `/api/v1/boat-extraction/extract-specifications` | POST | Extract detailed boat specs |
| `/api/v1/boat-extraction/job/{job_id}` | GET | Get extraction job status |
| `/api/v1/boat-extraction/jobs` | GET | List all active jobs |
| `/api/v1/boat-extraction/enrich-boat` | POST | Enrich boat data from SailboatData.com |
| `/api/v1/boat-extraction/test-extraction` | POST | Debug extraction on single URL |

### LLM Endpoints (`/api/v1/llm`)

| Endpoint | Method | Description |
|----------|--------|-------------|
| `/api/v1/llm/generate` | POST | Generate text with LLM |
| `/api/v1/llm/extract` | POST | Extract structured data from HTML |
| `/api/v1/llm/analyze-condition` | POST | Analyze boat condition from images |
| `/api/v1/llm/market-prediction` | POST | Predict market value |
| `/api/v1/llm/models` | GET | List available models |
| `/api/v1/llm/health` | GET | LLM service health |

### Semantic Intelligence (`/api/v1/semantic`)

| Endpoint | Method | Description |
|----------|--------|-------------|
| `/api/v1/semantic/cluster` | POST | Cluster boat listings |
| `/api/v1/semantic/analyze-market` | POST | Market intelligence analysis |
| `/api/v1/semantic/recommend` | POST | Get personalized recommendations |
| `/api/v1/semantic/search` | POST | Semantic search |
| `/api/v1/semantic/similar/{listing_id}` | GET | Find similar listings |

### Admin Endpoints (`/api/v1/admin`)

| Endpoint | Method | Description |
|----------|--------|-------------|
| `/api/v1/admin/config/reload` | POST | Reload configuration from database |
| `/api/v1/admin/cache/clear` | POST | Clear all caches |
| `/api/v1/admin/sessions` | GET | List active browser sessions |

## Integration with .NET Backend

### Configuration Flow

1. Python service starts with bootstrap config (API key, backend URL)
2. Service calls .NET API to fetch full configuration
3. Configuration is cached and refreshed periodically
4. Webhook endpoint receives config change notifications

### Callback Pattern

The Python service reports results back to .NET via webhooks:

```python
# Example: Reporting extraction results
aspnet_client = get_aspnet_client()
await aspnet_client.report_listing_extracted(
    run_id=run_id,
    listing_data=extracted_data,
    source_url=url
)
```

### Supported Callbacks

- `report_scraping_progress` - Progress updates during scraping
- `report_scraping_failed` - Error reporting
- `report_listing_extracted` - Individual listing data
- `report_semantic_analysis_results` - Clustering results
- `report_market_intelligence_results` - Market analysis
- `report_recommendation_results` - Recommendation data

## Testing

### Run All Tests

```bash
# Set test mode to avoid backend dependency
$env:PYTHON_TEST_MODE = "true"  # PowerShell
export PYTHON_TEST_MODE=true     # Bash

pytest tests/ -v
```

### Run Specific Test Categories

```bash
# Unit tests only
pytest tests/ -v -m "unit"

# Integration tests (requires running services)
pytest tests/ -v -m "integration"

# Exclude slow tests
pytest tests/ -v -m "not slow"
```

### Test with Coverage

```bash
pytest tests/ --cov=. --cov-report=html
```

### TEST MODE

The service supports a TEST MODE for running without the .NET backend:

```bash
# Enable test mode
export PYTHON_TEST_MODE=true

# Service starts with mock configuration
python main.py
```

In TEST MODE:
- Uses default/mock configuration values
- External services (local LLM, Qdrant, Redis) are disabled
- Service starts quickly without backend dependency
- Useful for CI/CD and local development

## Docker Deployment

### Build the Image

```bash
docker build -t python-scraper .
```

### Run with Docker Compose

```bash
docker-compose up -d
```

### Docker Compose Services

The included `docker-compose.yml` provides:

| Service | Port | Description |
|---------|------|-------------|
| python-scraper | 8001 | Main scraper service |
| flaresolverr | 8192 | Cloudflare bypass |
| redis | 6380 | Caching (with password auth) |
| qdrant | 6333, 6334 | Vector database |

### Environment in Docker

For Docker deployments, the service automatically adjusts localhost URLs:

- `localhost:6379` -> `redis:6379`
- `localhost:6333` -> `qdrant:6333`
- `localhost:8191` -> `flaresolverr:8191`
- `localhost:1234` -> `host.docker.internal:1234` (local LLM server on host)

### Docker Health Check

```bash
# Check service health
curl http://localhost:8001/api/v1/health

# View container logs
docker logs python-scraper
```

## Project Structure

```
scraper_service/
├── main.py                 # FastAPI application entry point
├── start_service.py        # Startup wrapper with checks
├── config.py               # Configuration management
├── dependency_injection.py # DI container
├── api/                    # API route handlers
│   ├── crawl4ai_api.py     # Scraping endpoints
│   ├── llm_endpoints.py    # LLM endpoints
│   ├── boat_extraction_api.py
│   ├── semantic_api.py
│   └── health_check_api.py
├── engines/                # Core scraping engines
│   └── crawl4ai_engine.py
├── extraction/             # Data extraction modules
│   ├── llm_processor.py    # LLM-based extraction (ONLY method)
│   ├── content_analyzer.py
│   └── boat_discovery_workflow.py
├── semantic/               # Semantic intelligence
│   ├── clustering_engine.py
│   └── recommendation_engine.py
├── integrations/           # External service clients
│   ├── aspnet_client.py
│   ├── llm_client.py
│   └── proxy_service.py
├── middleware/             # Request middleware
│   ├── auth.py
│   ├── rate_limiter.py
│   └── error_handler.py
├── models/                 # Pydantic data models
├── services/               # Business logic services
│   ├── vector_service.py
│   └── enrichment_service.py
├── tests/                  # Test suite
│   ├── conftest.py
│   └── test_*.py
├── requirements.txt        # Python dependencies
├── Dockerfile              # Production Docker image
├── docker-compose.yml      # Development stack
└── .env.template           # Environment template
```

## Troubleshooting

### Service Won't Start

1. **Check .NET Backend**: Ensure it's running at the configured `ASPNET_BASE_URL`
2. **Verify API Key**: Confirm `PYTHON_SCRAPER_API_KEY` matches backend configuration
3. **Check Logs**: Review startup logs for specific errors

### External Services Unavailable

The service logs warnings but continues with degraded functionality:

```
WARNING: Local LLM not available - LLM features disabled
WARNING: Qdrant not available - vector search disabled
```

### Scraping Failures

1. **Check FlareSolverr**: Some sites require Cloudflare bypass
2. **Review Rate Limits**: Adjust `DELAY_BETWEEN_REQUESTS` in database
3. **Enable Debug Logging**: Set `LOG_LEVEL=DEBUG` to see detailed output

### Configuration Not Loading

1. **Verify Backend Connection**: Check `ASPNET_BASE_URL` is correct
2. **Check API Key**: Ensure credentials are valid
3. **Force Reload**: Call `/api/v1/admin/config/reload`

## Performance Tuning

### Concurrency Settings (in database)

- `MAX_CONCURRENT_REQUESTS`: Parallel page fetches
- `MAX_CONCURRENT_SCRAPERS`: Simultaneous scraping jobs
- `BULKHEAD_MAX_PARALLELIZATION`: Request bulkhead limit

### Resilience Settings (in database)

- `MAX_RETRIES`: Retry attempts for failed requests
- `CIRCUIT_BREAKER_FAILURE_THRESHOLD`: Failures before circuit opens
- `CIRCUIT_BREAKER_DURATION_SECONDS`: Circuit open duration

### Memory Optimization

- Set appropriate `MAX_CONCURRENT_REQUESTS` based on available RAM
- Consider using Redis for session caching
- Monitor with `/health/detailed` endpoint

## License

This project is part of the SailNexus platform. See the main repository for license information.
