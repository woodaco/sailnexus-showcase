"""
Shared fixtures for integration tests.

These fixtures handle:
- Solver (Byparr, formerly FlareSolverr) availability detection (HTTP health check, not TCP socket)
- Local LLM server availability detection (HTTP health check with model verification)
- Test rate limiting to avoid hammering external sites
- HTML caching for faster re-runs
- Pre-configured client fixtures for the solver, SailboatData navigator, and LLM extractor
- All 9 config providers initialized before any test runs

IMPORTANT: These tests require the Byparr solver to be running (docker service name
`flaresolverr`, image `ghcr.io/thephaseless/byparr`):
    docker run -d --name flaresolverr -p 8191:8191 ghcr.io/thephaseless/byparr:latest

For LLM extraction tests, a local LLM server must also be running with a model loaded.
"""

import pytest
import pytest_asyncio
import asyncio
import hashlib
import os
import json
import logging
import httpx
from pathlib import Path
from typing import Dict, Optional
from datetime import datetime

logger = logging.getLogger(__name__)

# STEP 1: Load real .env and set test mode BEFORE importing scraper modules
# This allows the service to start without the .NET backend while using real secrets
SCRAPER_ROOT = Path(__file__).parent.parent.parent
import dotenv
dotenv.load_dotenv(SCRAPER_ROOT / ".env")          # scraper_service/.env
dotenv.load_dotenv(SCRAPER_ROOT.parent / ".env")   # repo root .env (fallback)

os.environ["PYTHON_TEST_MODE"] = "true"
if not os.environ.get("ASPNET_BASE_URL"):
    os.environ["ASPNET_BASE_URL"] = "http://localhost:5000"

# Constants
FLARESOLVERR_URL = "http://localhost:8191"
LLM_SERVER_URL = "http://localhost:1234"

# Cache directory for HTML snapshots
CACHE_DIR = Path(__file__).parent / "cached_html"


# STEP 2: Initialize the ConfigLoader with test-mode fixtures
#
# The 11 individual config providers were replaced in Phase 1 by the single
# ConfigLoader + BootstrapPayload snapshot. Integration tests get a validated
# in-memory snapshot from build_test_mode_payload(); the snapshot is atomic,
# frozen, and matches the .NET LlmDefaults so cross-boundary assertions stay
# consistent.
#
# If a test needs to override specific fields (e.g. real LLM URL pointing at
# a running local server), use loader._snapshot = snapshot.model_copy(
# update={"llm": snapshot.llm.model_copy(update={"llm_url": LLM_SERVER_URL})}
# ) after the fixture load.

from config import get_config_loader
from config.test_fixtures import build_test_mode_payload

_loader = get_config_loader()
_snapshot = build_test_mode_payload()

# Override the LLM URL with the real local server URL if the test suite points
# to one — this lets extraction integration tests actually exercise the LLM.
if LLM_SERVER_URL:
    _snapshot = _snapshot.model_copy(update={
        "llm": _snapshot.llm.model_copy(update={
            "llm_url": LLM_SERVER_URL,
            "timeout_seconds": max(_snapshot.llm.timeout_seconds, 120),
            "is_enabled": True,
        }),
    })

_loader._snapshot = _snapshot

logger.info("Single ConfigLoader initialized for integration tests (LLM_SERVER_URL=%s)", LLM_SERVER_URL)


# STEP 3: HTTP health checks (not TCP socket checks)

def _check_flaresolverr_health() -> bool:
    """Check if the solver (FlareSolverr / Byparr) is running via a synchronous
    root GET. Byparr returns HTTP 500 on sessions.list (the old probe), so this
    probes root `/` instead — FlareSolverr answers 200, Byparr 301 -> /docs;
    anything < 500 means the solver is up."""
    try:
        response = httpx.get(
            f"{FLARESOLVERR_URL}/",
            follow_redirects=True,
            timeout=5.0,
        )
        if response.status_code < 500:
            logger.info(f"solver health check passed at {FLARESOLVERR_URL}")
            return True
    except Exception as e:
        logger.info(f"solver not available at {FLARESOLVERR_URL}: {e}")
    return False


def _check_llm_server_health() -> tuple[bool, bool]:
    """
    Check if the local LLM server is running and has models available.
    GETs /v1/models and verifies the response contains a 'data' key.

    Returns:
        Tuple of (is_running, has_models)
    """
    try:
        response = httpx.get(
            f"{LLM_SERVER_URL}/v1/models",
            timeout=5.0,
        )
        if response.status_code == 200:
            data = response.json()
            if "data" in data:
                models = data["data"]
                has_models = len(models) > 0
                if has_models:
                    model_names = [m.get("id", "unknown") for m in models[:5]]
                    logger.info(f"Local LLM health check passed with {len(models)} model(s): {model_names}")
                else:
                    logger.warning("Local LLM server is running but has no models loaded")
                return True, has_models
            else:
                logger.warning("Local LLM server response missing 'data' key")
                return True, False
        else:
            logger.warning(f"Local LLM health check returned HTTP {response.status_code}")
            return False, False
    except httpx.ConnectError as e:
        logger.info(f"Local LLM server not available at {LLM_SERVER_URL}: {e}")
        return False, False
    except httpx.TimeoutException as e:
        logger.warning(f"Local LLM health check timed out: {e}")
        return False, False
    except Exception as e:
        logger.error(f"Local LLM health check failed with unexpected error: {e}")
        return False, False


# Fixtures

@pytest.fixture(scope="session")
def event_loop():
    """Create an event loop for the test session."""
    loop = asyncio.new_event_loop()
    yield loop
    loop.close()


@pytest.fixture(scope="session")
def flaresolverr_available() -> bool:
    """Check if FlareSolverr is running and available via HTTP health check."""
    return _check_flaresolverr_health()


@pytest.fixture(scope="session")
def llm_server_available() -> bool:
    """Check if the local LLM server is running and available."""
    is_running, _ = _check_llm_server_health()
    return is_running


@pytest.fixture(scope="session")
def llm_available() -> bool:
    """
    Check if the local LLM server is running AND has at least one model loaded.
    Use this fixture when you need actual LLM inference capability.
    """
    is_running, has_models = _check_llm_server_health()
    if is_running and not has_models:
        logger.warning(
            "Local LLM server is running but has no models. "
            "Load a model in the LLM server before running LLM tests."
        )
    return is_running and has_models


@pytest.fixture(scope="session")
def flaresolverr_client(flaresolverr_available):
    """
    Pre-configured FlareSolverrClient instance (session-scoped).
    Skips if FlareSolverr is not available.
    """
    if not flaresolverr_available:
        pytest.skip("FlareSolverr not running on localhost:8191")

    from integrations.anti_bot import FlareSolverrClient
    client = FlareSolverrClient(base_url=FLARESOLVERR_URL)
    return client


@pytest.fixture
def sailboatdata_navigator():
    """
    Function-scoped fixture that returns an initialized SailboatDataNavigator.
    Note: The navigator must be initialized asynchronously by the test via
    await navigator.initialize() before use.
    """
    from services.sailboatdata_navigator import SailboatDataNavigator
    navigator = SailboatDataNavigator()
    return navigator


@pytest.fixture
def llm_extractor():
    """
    Function-scoped fixture that returns the shared ExtractionPipeline.

    The old ``SailboatDataLLMExtractor`` was deleted in Phase 2e; the
    DB-driven :class:`extraction_pipeline.ExtractionPipeline` is the
    single replacement and resolves the sailboatdata.com-specific
    template + pre-extraction hook automatically.
    """
    from dependency_injection import get_extraction_pipeline
    return get_extraction_pipeline()


@pytest_asyncio.fixture
async def rate_limiter():
    """Simple rate limiter to avoid hammering external sites."""
    last_request: Dict[str, float] = {}

    async def limit(domain: str, min_delay: float = 2.0):
        """Wait at least min_delay seconds between requests to the same domain."""
        now = asyncio.get_event_loop().time()
        if domain in last_request:
            elapsed = now - last_request[domain]
            if elapsed < min_delay:
                await asyncio.sleep(min_delay - elapsed)
        last_request[domain] = asyncio.get_event_loop().time()

    return limit


class HTMLCache:
    """Cache for HTML responses to speed up test re-runs.

    Implements proper eviction:
    - Expired entries (>max_age_hours) are deleted on read miss
    - Max 20 entries enforced on write (LRU eviction by cached_at timestamp)
    - Max 50MB total size enforced on write
    - cleanup() can be called explicitly to purge all expired entries
    """

    MAX_ENTRIES = 50
    MAX_TOTAL_SIZE_MB = 100

    def __init__(self, cache_dir: Path = CACHE_DIR):
        self.cache_dir = cache_dir
        self.cache_dir.mkdir(parents=True, exist_ok=True)

    def _get_cache_key(self, url: str) -> str:
        """Generate a cache key from URL."""
        return hashlib.md5(url.encode()).hexdigest()

    def _get_cache_path(self, url: str) -> Path:
        """Get the cache file path for a URL."""
        return self.cache_dir / f"{self._get_cache_key(url)}.html"

    def _get_metadata_path(self, url: str) -> Path:
        """Get the metadata file path for a URL."""
        return self.cache_dir / f"{self._get_cache_key(url)}.json"

    def get(self, url: str, max_age_hours: float = 24.0) -> Optional[str]:
        """Get cached HTML if available and not expired. Deletes expired entries."""
        cache_path = self._get_cache_path(url)
        metadata_path = self._get_metadata_path(url)

        if not cache_path.exists() or not metadata_path.exists():
            return None

        try:
            with open(metadata_path, "r") as f:
                metadata = json.load(f)

            cached_at = datetime.fromisoformat(metadata["cached_at"])
            age_hours = (datetime.now() - cached_at).total_seconds() / 3600

            if age_hours > max_age_hours:
                self._delete_entry(cache_path, metadata_path)
                return None

            with open(cache_path, "r", encoding="utf-8") as f:
                return f.read()
        except (json.JSONDecodeError, KeyError, ValueError, OSError) as e:
            logger.warning(f"Failed to read HTML cache for {url}: {e}")
            self._delete_entry(cache_path, metadata_path)
            return None

    def set(self, url: str, html: str) -> None:
        """Cache HTML content. Evicts oldest entries if limits exceeded."""
        self._evict_if_needed()

        cache_path = self._get_cache_path(url)
        metadata_path = self._get_metadata_path(url)

        try:
            with open(cache_path, "w", encoding="utf-8") as f:
                f.write(html)

            with open(metadata_path, "w") as f:
                json.dump({
                    "url": url,
                    "cached_at": datetime.now().isoformat(),
                    "size": len(html)
                }, f)
        except OSError as e:
            logger.warning(f"Failed to write HTML cache for {url}: {e}")

    def cleanup(self, max_age_hours: float = 24.0) -> int:
        """Delete all expired entries. Returns count of entries deleted."""
        deleted = 0
        for meta_path in self.cache_dir.glob("*.json"):
            try:
                with open(meta_path, "r") as f:
                    metadata = json.load(f)
                cached_at = datetime.fromisoformat(metadata["cached_at"])
                age_hours = (datetime.now() - cached_at).total_seconds() / 3600
                if age_hours > max_age_hours:
                    html_path = meta_path.with_suffix(".html")
                    self._delete_entry(html_path, meta_path)
                    deleted += 1
            except (json.JSONDecodeError, KeyError, ValueError, OSError):
                self._delete_entry(meta_path.with_suffix(".html"), meta_path)
                deleted += 1
        return deleted

    def _evict_if_needed(self) -> None:
        """Evict oldest entries if cache exceeds size or count limits."""
        entries = self._get_all_entries()

        # Evict if over entry count limit (keep MAX_ENTRIES - 1 to make room for new one)
        if len(entries) >= self.MAX_ENTRIES:
            entries.sort(key=lambda e: e["cached_at"])
            to_remove = entries[:len(entries) - self.MAX_ENTRIES + 1]
            for entry in to_remove:
                self._delete_entry(entry["html_path"], entry["meta_path"])
                logger.debug(f"Evicted cache entry for {entry.get('url', 'unknown')} (count limit)")

        # Evict if over total size limit
        total_size = sum(e["html_path"].stat().st_size for e in self._get_all_entries() if e["html_path"].exists())
        max_bytes = self.MAX_TOTAL_SIZE_MB * 1024 * 1024
        if total_size > max_bytes:
            entries = self._get_all_entries()
            entries.sort(key=lambda e: e["cached_at"])
            while total_size > max_bytes and entries:
                oldest = entries.pop(0)
                if oldest["html_path"].exists():
                    total_size -= oldest["html_path"].stat().st_size
                self._delete_entry(oldest["html_path"], oldest["meta_path"])
                logger.debug(f"Evicted cache entry for {oldest.get('url', 'unknown')} (size limit)")

    def _get_all_entries(self) -> list:
        """Get all cache entries with metadata."""
        entries = []
        for meta_path in self.cache_dir.glob("*.json"):
            try:
                with open(meta_path, "r") as f:
                    metadata = json.load(f)
                entries.append({
                    "url": metadata.get("url", ""),
                    "cached_at": metadata.get("cached_at", "1970-01-01T00:00:00"),
                    "html_path": meta_path.with_suffix(".html"),
                    "meta_path": meta_path,
                })
            except (json.JSONDecodeError, OSError):
                entries.append({
                    "url": "",
                    "cached_at": "1970-01-01T00:00:00",
                    "html_path": meta_path.with_suffix(".html"),
                    "meta_path": meta_path,
                })
        return entries

    @staticmethod
    def _delete_entry(html_path: Path, meta_path: Path) -> None:
        """Delete a cache entry (both HTML and metadata files)."""
        try:
            if html_path.exists():
                html_path.unlink()
        except OSError:
            pass
        try:
            if meta_path.exists():
                meta_path.unlink()
        except OSError:
            pass


@pytest.fixture
def html_cache():
    """Fixture providing HTML cache for tests."""
    return HTMLCache()


@pytest.fixture
def test_urls():
    """URLs for testing various marketplaces."""
    return {
        # SailboatData.com - Cloudflare protected, spec database
        "sailboatdata_search": "https://sailboatdata.com/search",
        "sailboatdata_catalina_27": "https://sailboatdata.com/sailboat/catalina-27",
        "sailboatdata_hunter_33": "https://sailboatdata.com/sailboat/hunter-33",
        "sailboatdata_beneteau_38": "https://sailboatdata.com/sailboat/beneteau-first-38",

        # Simple unprotected site for testing direct HTTP
        "httpbin": "https://httpbin.org/html",

        # Marketplace URLs for listing extraction tests
        # Note: These may need to be updated if listings expire
        "yachtworld_base": "https://www.yachtworld.com/boats-for-sale",
        "boattrader_base": "https://www.boattrader.com/boats-for-sale",
        "sailboatlistings_base": "https://www.sailboatlistings.com",
        "boats_com_base": "https://www.boats.com",
    }


@pytest.fixture
def validation_helpers():
    """Helper functions for validating extraction results."""

    class Validators:
        @staticmethod
        def is_valid_price(price) -> bool:
            """Check if price is in valid range."""
            if price is None:
                return False
            if isinstance(price, str):
                import re
                match = re.search(r'[\d,]+(?:\.\d{2})?', price.replace(',', ''))
                if match:
                    try:
                        price = float(match.group().replace(',', ''))
                    except ValueError:
                        return False
            return 1000 <= float(price) <= 50_000_000

        @staticmethod
        def is_valid_year(year) -> bool:
            """Check if year is in valid range (1900-2027)."""
            if year is None:
                return False
            try:
                year = int(year)
                return 1900 <= year <= 2027
            except (ValueError, TypeError):
                return False

        @staticmethod
        def is_valid_length(length) -> bool:
            """Check if length is reasonable for a boat (5-200 feet)."""
            if length is None:
                return False
            try:
                length = float(length)
                return 5.0 <= length <= 200.0
            except (ValueError, TypeError):
                return False

        @staticmethod
        def is_valid_image_url(url: str) -> bool:
            """Check if URL looks like a valid image URL."""
            if not url or not isinstance(url, str):
                return False
            return url.startswith(("http://", "https://")) and any(
                ext in url.lower() for ext in [".jpg", ".jpeg", ".png", ".gif", ".webp"]
            ) or "/images/" in url.lower() or "/photos/" in url.lower()

        @staticmethod
        def has_minimum_content(html: str, min_length: int = 10000) -> bool:
            """Check if HTML has minimum expected content length."""
            return html is not None and len(html) >= min_length

        @staticmethod
        def is_not_error_page(html: str) -> bool:
            """Check that HTML is not a browser error page."""
            if not html:
                return False
            error_indicators = [
                "Copyright 2024 The Chromium Authors",
                "this site can't be reached",
                "err_connection_refused",
                "404 Not Found",
                "access denied",
            ]
            html_lower = html.lower()
            return not any(ind in html_lower for ind in error_indicators)

    return Validators()


@pytest.fixture
def sample_boat_data():
    """Sample boat data for enrichment tests."""
    return [
        {"make": "Catalina", "model": "27", "year": 1990},
        {"make": "Hunter", "model": "33", "year": 1995},
        {"make": "Beneteau", "model": "First 38", "year": 2000},
        {"make": "Jeanneau", "model": "Sun Odyssey 44", "year": 2010},
        {"make": "Lagoon", "model": "42", "year": 2018},
    ]


# Fixture discovery via shared fixture_helpers module

from tests.integration.fixture_helpers import discover_fixtures as _discover_fixtures


@pytest.fixture(scope="session")
def fixtures_dir():
    """Path to the integration test fixtures directory."""
    return Path(__file__).parent / "fixtures"


@pytest.fixture(scope="session")
def all_marketplace_fixtures(fixtures_dir):
    """Discover all marketplace fixture directories (yachtworld, boattrader, sailboatlistings)."""
    return _discover_fixtures(
        site_filter={"yachtworld", "boattrader", "sailboatlistings"},
        base_dir=fixtures_dir,
    )


@pytest.fixture(scope="session")
def all_sailboatdata_fixtures(fixtures_dir):
    """Discover all sailboatdata fixture directories."""
    return _discover_fixtures(
        site_filter={"sailboatdata"},
        base_dir=fixtures_dir,
    )


def pytest_configure(config):
    """Configure custom pytest markers."""
    config.addinivalue_line(
        "markers", "slow: marks tests as slow (may take > 30 seconds)"
    )
    config.addinivalue_line(
        "markers", "requires_local_llm: marks tests that require a local LLM server"
    )
    config.addinivalue_line(
        "markers", "byparr: marks tests that require the Byparr solver"
    )
    config.addinivalue_line(
        "markers", "flaresolverr: (alias) legacy name for the byparr marker"
    )
    config.addinivalue_line(
        "markers", "sailboatdata: marks tests specific to sailboatdata.com"
    )
    config.addinivalue_line(
        "markers", "marketplace: marks tests for marketplace listings"
    )
    config.addinivalue_line(
        "markers", "fixture_extraction: Tests running extraction pipeline against saved HTML fixtures (requires local LLM server)"
    )
