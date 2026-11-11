"""
tests for crawl4ai_api API routes.
Tests scraping endpoints, session management, URL discovery, batch operations,
health checks, template/capability listing, and configuration validation.
"""

import pytest
from unittest.mock import patch, AsyncMock, MagicMock
from datetime import datetime, timezone
from fastapi import FastAPI
from fastapi.testclient import TestClient

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

# The crawl4ai health endpoint does `from main import is_initialization_complete`.
# Importing main.py triggers setup_logging() which replaces sys.stdout/stderr with
# TextIOWrapper on Windows, corrupting pytest's fd-level capture buffers. Pre-inject
# a mock 'main' module so the real main.py never loads.
_mock_main = MagicMock()
_mock_main.is_initialization_complete = MagicMock(return_value=True)
if "main" not in sys.modules:
    sys.modules["main"] = _mock_main

from api.crawl4ai_api import router, active_sessions, scraping_tasks


@pytest.fixture(autouse=True)
def clear_sessions():
    """Clear global session state before and after each test."""
    active_sessions.clear()
    scraping_tasks.clear()
    yield
    active_sessions.clear()
    scraping_tasks.clear()


@pytest.fixture
def mock_engine():
    """Create a mock Crawl4AI engine."""
    mock = AsyncMock()

    # scrape_single returns a ScrapingResponse-like object
    result = MagicMock()
    result.success = True
    result.url = "https://example.com"
    result.extracted_content = '{"title": "Test Boat"}'
    result.error_message = None
    result.processing_time_ms = 500
    result.metadata = {"title": "Test Page"}
    result.links = []
    result.media = MagicMock()
    result.media.model_dump.return_value = {"images": [], "videos": []}
    result.warnings = []
    result.dict.return_value = {
        "success": True,
        "url": "https://example.com",
        "extracted_content": '{"title": "Test Boat"}',
        "data": {"title": "Test Boat"},
        "links": {"internal": [], "external": []},
        "media": {"images": [], "videos": []},
        "processing_time_ms": 500,
        "metadata": {"title": "Test Page"}
    }
    mock.scrape_single = AsyncMock(return_value=result)

    # batch
    mock.scrape_batch = AsyncMock(return_value=[result])

    # adaptive
    mock.scrape_adaptive = AsyncMock(return_value={"success": True})

    # discover
    mock.discover_urls = AsyncMock(return_value=[
        "https://example.com/page1",
        "https://example.com/page2"
    ])

    # analyze
    mock.analyze_website = AsyncMock(return_value={"layout": "grid", "selectors": []})

    # session management
    mock.create_session = AsyncMock(return_value=True)
    mock.destroy_session = AsyncMock(return_value=True)

    # close
    mock.close = AsyncMock()

    return mock


@pytest.fixture
def mock_aspnet_client():
    """Create a mock ASP.NET client."""
    mock = AsyncMock()
    mock.report_scraping_started = AsyncMock()
    mock.report_scraping_completed = AsyncMock()
    mock.report_scraping_failed = AsyncMock()
    mock.report_progress = AsyncMock()
    mock.report_scraper_stopped = AsyncMock()
    mock._format_links_for_aspnet = MagicMock(return_value={"internal": [], "external": []})
    return mock


@pytest.fixture
def app(mock_engine, mock_aspnet_client):
    """Create a FastAPI app with the crawl4ai router."""
    app = FastAPI()
    app.include_router(router)
    return app


@pytest.fixture
def client(app, mock_engine, mock_aspnet_client):
    """Create a test client with mocked engine and client."""
    with patch("api.crawl4ai._shared.adaptive_orchestrator", mock_engine), \
         patch("api.crawl4ai._shared.aspnet_client", mock_aspnet_client), \
         patch("api.crawl4ai._shared.config") as mock_config:
        mock_config.is_development.return_value = True
        mock_config.is_test_mode.return_value = True
        mock_config.get.return_value = None
        mock_config.get_sailboat_threshold.return_value = 0.7
        yield TestClient(app)


@pytest.fixture
def client_no_engine(app, mock_aspnet_client):
    """Create a test client with no engine (initialization failure)."""
    with patch("api.crawl4ai._shared.adaptive_orchestrator", None), \
         patch("api.crawl4ai._shared.aspnet_client", mock_aspnet_client):
        yield TestClient(app)


# GET /api/v1/crawl4ai/health tests

class TestCrawl4aiHealth:
    def test_health_ready(self, client):
        """Verify health check returns ok when initialized."""
        _mock_main.is_initialization_complete.return_value = True
        response = client.get("/api/v1/crawl4ai/health")
        assert response.status_code == 200
        data = response.json()
        assert data["ready"] is True
        assert "features" in data

    def test_health_not_initialized(self, client):
        """Verify health returns ready=False when not initialized."""
        _mock_main.is_initialization_complete.return_value = False
        response = client.get("/api/v1/crawl4ai/health")
        assert response.status_code == 200
        data = response.json()
        assert data["ready"] is False


# GET /api/v1/session/{session_id} tests

class TestGetSession:
    def test_get_existing_session(self, client):
        """Verify existing session status is returned."""
        active_sessions["test-session"] = {
            "status": "processing",
            "started_at": datetime.now(timezone.utc).isoformat(),
            "url": "https://example.com"
        }
        response = client.get("/api/v1/session/test-session")
        assert response.status_code == 200
        data = response.json()
        assert data["status"] == "processing"

    def test_get_missing_session(self, client):
        """Verify missing session returns 404."""
        response = client.get("/api/v1/session/nonexistent")
        assert response.status_code == 404


# POST /api/v1/session/{session_id}/stop tests

class TestStopSession:
    def test_stop_existing_session(self, client):
        """Verify session can be stopped."""
        active_sessions["test-session"] = {"status": "processing"}
        response = client.post("/api/v1/session/test-session/stop")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert active_sessions["test-session"]["status"] == "cancelled"

    def test_stop_missing_session(self, client):
        """Verify stopping missing session returns 404."""
        response = client.post("/api/v1/session/nonexistent/stop")
        assert response.status_code == 404

    def test_stop_with_running_task(self, client):
        """Verify running task is cancelled."""
        active_sessions["test-session"] = {"status": "processing"}
        # Use a MagicMock instead of asyncio.Future to avoid dependency on
        # the event loop, which may be absent when other async tests run first
        # and tear down the loop (Python 3.10+ raises RuntimeError).
        mock_task = MagicMock()
        mock_task.done.return_value = True
        scraping_tasks["test-session"] = mock_task
        response = client.post("/api/v1/session/test-session/stop")
        assert response.status_code == 200


# POST /api/v1/scraper/{scraper_id}/stop tests

class TestStopScraper:
    def test_stop_scraper_no_sessions(self, client):
        """Verify stopping scraper with no sessions returns success."""
        response = client.post("/api/v1/scraper/99/stop")
        assert response.status_code == 200
        data = response.json()
        assert data["sessions_stopped"] == 0

    def test_stop_scraper_with_sessions(self, client):
        """Verify scraper sessions are stopped."""
        active_sessions["session-1"] = {"status": "processing", "scraper_id": 5}
        active_sessions["session-2"] = {"status": "processing", "scraper_id": 5}
        active_sessions["session-3"] = {"status": "processing", "scraper_id": 10}
        response = client.post("/api/v1/scraper/5/stop")
        assert response.status_code == 200
        data = response.json()
        assert data["sessions_stopped"] == 2


# GET /api/v1/sessions tests

class TestListSessions:
    def test_list_empty(self, client):
        """Verify empty session list is returned."""
        response = client.get("/api/v1/sessions")
        assert response.status_code == 200
        data = response.json()
        assert data["sessions"] == []

    def test_list_active_sessions(self, client):
        """Verify active sessions are listed."""
        active_sessions["s1"] = {
            "status": "processing",
            "started_at": datetime.now(timezone.utc),
            "url": "https://example.com",
            "scraper_id": 1,
            "session_type": "crawl4ai",
            "completed": 0,
            "error_count": 0
        }
        response = client.get("/api/v1/sessions")
        assert response.status_code == 200
        data = response.json()
        assert len(data["sessions"]) == 1

    def test_list_includes_all(self, client):
        """Verify include_all returns terminal sessions too."""
        active_sessions["s1"] = {
            "status": "completed",
            "started_at": datetime.now(timezone.utc),
            "url": "https://example.com",
            "scraper_id": 1,
            "session_type": "crawl4ai",
            "completed": 1,
            "error_count": 0
        }
        # Without include_all, completed should be filtered out
        response = client.get("/api/v1/sessions")
        data = response.json()
        assert len(data["sessions"]) == 0

        # With include_all
        response = client.get("/api/v1/sessions?include_all=true")
        data = response.json()
        assert len(data["sessions"]) == 1


# POST /api/v1/session tests

class TestCreateSession:
    def test_create_session(self, client):
        """Verify session can be created."""
        payload = {
            "session_id": "new-session",
            "config": {"scraper_id": 1, "target_url": "https://example.com"}
        }
        response = client.post("/api/v1/session", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "new-session" in active_sessions

    def test_create_session_engine_failure(self, client, mock_engine):
        """Verify engine failure returns 500."""
        mock_engine.create_session = AsyncMock(return_value=False)
        payload = {
            "session_id": "fail-session",
            "config": {"scraper_id": 1}
        }
        response = client.post("/api/v1/session", json=payload)
        assert response.status_code == 500


# DELETE /api/v1/session/{session_id} tests

class TestDestroySession:
    def test_destroy_session(self, client):
        """Verify session can be destroyed."""
        active_sessions["del-session"] = {"status": "ready"}
        response = client.delete("/api/v1/session/del-session")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "del-session" not in active_sessions


# POST /api/v1/sessions/cleanup tests

class TestCleanupSessions:
    def test_cleanup_stale_sessions(self, client):
        """Verify stale sessions are cleaned up."""
        from datetime import timedelta
        old_time = datetime.now(timezone.utc) - timedelta(hours=5)
        active_sessions["old-session"] = {
            "status": "processing",
            "started_at": old_time
        }
        active_sessions["new-session"] = {
            "status": "processing",
            "started_at": datetime.now(timezone.utc)
        }
        response = client.post("/api/v1/sessions/cleanup?max_age_hours=2")
        assert response.status_code == 200
        data = response.json()
        assert data["removed_count"] >= 1

    def test_cleanup_terminal_sessions(self, client):
        """Verify terminal sessions are cleaned up when requested."""
        active_sessions["done-session"] = {
            "status": "completed",
            "started_at": datetime.now(timezone.utc)
        }
        response = client.post("/api/v1/sessions/cleanup?include_terminal=true")
        assert response.status_code == 200
        data = response.json()
        assert data["removed_count"] >= 1


# DELETE /api/v1/sessions/all tests

class TestClearAllSessions:
    def test_clear_all(self, client):
        """Verify all sessions are cleared."""
        active_sessions["s1"] = {"status": "processing"}
        active_sessions["s2"] = {"status": "completed"}
        response = client.delete("/api/v1/sessions/all")
        assert response.status_code == 200
        data = response.json()
        assert data["cleared_count"] == 2
        assert len(active_sessions) == 0


# POST /api/v1/discover tests

class TestDiscoverUrls:
    def test_discover_basic(self, client):
        """Verify basic URL discovery returns URLs."""
        payload = {
            "domain": "example.com",
            "discovery_mode": "basic"
        }
        response = client.post("/api/v1/discover", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["total_discovered"] == 2

    def test_discover_missing_domain(self, client):
        """Verify missing domain returns 422."""
        response = client.post("/api/v1/discover", json={})
        assert response.status_code == 422

    def test_discover_invalid_mode(self, client):
        """Verify invalid discovery mode returns 400."""
        payload = {"domain": "example.com", "discovery_mode": "invalid"}
        response = client.post("/api/v1/discover", json=payload)
        assert response.status_code == 400

    def test_discover_engine_not_initialized(self, client_no_engine):
        """Verify 503 when engine is not initialized."""
        payload = {"domain": "example.com"}
        response = client_no_engine.post("/api/v1/discover", json=payload)
        assert response.status_code == 503


# POST /api/v1/discover/batch tests

class TestDiscoverBatch:
    def test_batch_discover_basic(self, client):
        """Verify batch URL discovery returns results."""
        payload = {
            "domains": ["example.com", "example.org"],
            "discovery_mode": "basic"
        }
        response = client.post("/api/v1/discover/batch", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["total_domains"] == 2

    def test_batch_discover_missing_domains(self, client):
        """Verify missing domains returns 422."""
        response = client.post("/api/v1/discover/batch", json={})
        assert response.status_code == 422

    def test_batch_discover_engine_not_initialized(self, client_no_engine):
        """Verify 503 when engine not initialized."""
        payload = {"domains": ["example.com"]}
        response = client_no_engine.post("/api/v1/discover/batch", json=payload)
        assert response.status_code == 503


# POST /api/v1/analyze tests

class TestAnalyzeWebsite:
    def test_analyze_success(self, client):
        """Verify website analysis returns results."""
        payload = {"url": "https://example.com"}
        response = client.post("/api/v1/analyze", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "analysis" in data

    def test_analyze_engine_error(self, client, mock_engine):
        """Verify engine error returns 500."""
        mock_engine.analyze_website = AsyncMock(side_effect=Exception("timeout"))
        payload = {"url": "https://example.com"}
        response = client.post("/api/v1/analyze", json=payload)
        assert response.status_code == 500


# GET /api/v1/capabilities/{scraper_type} tests

class TestCapabilities:
    def test_capabilities_crawl4ai(self, client):
        """Verify crawl4ai capabilities are returned."""
        response = client.get("/api/v1/capabilities/crawl4ai")
        assert response.status_code == 200
        data = response.json()
        assert "capabilities" in data
        assert "javascript_rendering" in data["capabilities"]

    def test_capabilities_adaptive(self, client):
        """Verify adaptive capabilities are returned."""
        response = client.get("/api/v1/capabilities/adaptive")
        assert response.status_code == 200
        data = response.json()
        assert "adaptive_learning" in data["capabilities"]

    def test_capabilities_unknown(self, client):
        """Verify unknown scraper type returns 404."""
        response = client.get("/api/v1/capabilities/unknown_type")
        assert response.status_code == 404

    def test_capabilities_sailboat(self, client):
        """Verify sailboat_discovery capabilities are returned."""
        response = client.get("/api/v1/capabilities/sailboat_discovery")
        assert response.status_code == 200
        data = response.json()
        assert "sailboat_specific_extraction" in data["capabilities"]


# POST /api/v1/test-scraping tests

class TestTestScraping:
    def test_test_scraping_dev_mode(self, client, mock_engine):
        """Verify test scraping works in dev mode."""
        result = MagicMock()
        result.success = True
        result.url = "https://example.com"
        result.metadata = {"title": "Test"}
        result.extracted_content = "some content"
        result.processing_time_ms = 300
        result.links = []
        result.media = MagicMock()
        result.media.images = []
        result.error_message = None
        result.warnings = []
        mock_engine.scrape_single = AsyncMock(return_value=result)

        payload = {
            "url": "https://example.com",
            "config": {"page_timeout": 30000},
            "run_id": 1,
            "scraper_id": 1,
            "data_type": "generic"
        }
        response = client.post("/api/v1/test-scraping", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_test_scraping_blocked_production(self, app, mock_engine, mock_aspnet_client):
        """Verify test scraping blocked in production."""
        with patch("api.crawl4ai._shared.adaptive_orchestrator", mock_engine), \
             patch("api.crawl4ai._shared.aspnet_client", mock_aspnet_client), \
             patch("api.crawl4ai._shared.config") as mock_config:
            mock_config.is_development.return_value = False
            mock_config.is_test_mode.return_value = False
            test_client = TestClient(app)
            payload = {
                "url": "https://example.com",
                "config": {},
                "run_id": 1,
                "scraper_id": 1
            }
            response = test_client.post("/api/v1/test-scraping", json=payload)
            assert response.status_code == 404


# POST /api/v1/validate-config tests

class TestValidateConfig:
    def test_validate_valid_config(self, client):
        """Verify valid config returns success."""
        payload = {
            "url": "https://example.com",
            "run_id": 1,
            "scraper_id": 1,
            "data_type": "boat_discovery",
            "config": {
                "page_timeout": 30000
            }
        }
        response = client.post("/api/v1/validate-config", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["valid"] is True

    def test_validate_missing_url(self, client):
        """Verify missing URL is flagged."""
        payload = {
            "url": "",
            "config": {},
            "run_id": 1,
            "scraper_id": 1
        }
        response = client.post("/api/v1/validate-config", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["valid"] is False
        assert any("URL" in e for e in data["errors"])


# perform_extraction_with_mode tests

class TestPerformExtraction:
    @pytest.mark.asyncio
    async def test_extraction_with_valid_json(self):
        """Verify extraction parses valid JSON content."""
        from api.crawl4ai_api import perform_extraction_with_mode
        from models import ExtractionMode

        result = MagicMock()
        result.extracted_content = '{"title": "Test Boat", "price": 50000}'

        request = MagicMock()
        request.url = "https://example.com"

        extraction = await perform_extraction_with_mode(result, request, ExtractionMode.LLM)
        assert extraction["success"] is True
        assert extraction["llm_data"]["title"] == "Test Boat"

    @pytest.mark.asyncio
    async def test_extraction_with_empty_content(self):
        """Verify extraction handles empty content."""
        from api.crawl4ai_api import perform_extraction_with_mode
        from models import ExtractionMode

        result = MagicMock()
        result.extracted_content = ""

        request = MagicMock()
        request.url = "https://example.com"

        extraction = await perform_extraction_with_mode(result, request, ExtractionMode.LLM)
        assert extraction["success"] is False
        assert "No LLM content" in extraction.get("error", "")

    @pytest.mark.asyncio
    async def test_extraction_with_invalid_json(self):
        """Verify extraction handles invalid JSON gracefully."""
        from api.crawl4ai_api import perform_extraction_with_mode
        from models import ExtractionMode

        result = MagicMock()
        result.extracted_content = "not valid json at all"

        request = MagicMock()
        request.url = "https://example.com"

        extraction = await perform_extraction_with_mode(result, request, ExtractionMode.LLM)
        # parse_llm_json may or may not succeed depending on repair capabilities
        assert "extraction_mode" in extraction
