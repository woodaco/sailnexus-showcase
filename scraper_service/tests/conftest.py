import os
os.environ.setdefault("PYTHON_TEST_MODE", "true")

import pytest
import asyncio
import sys
from unittest.mock import Mock, AsyncMock
from typing import Dict, Any, List

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


@pytest.fixture(scope="session")
def event_loop():
    loop = asyncio.get_event_loop_policy().new_event_loop()
    yield loop
    loop.close()


@pytest.fixture(scope="session", autouse=True)
def initialize_llm_config():
    from config import get_config_loader
    from config.test_fixtures import build_test_mode_payload
    from config.health_status import HealthStatusValues

    loader = get_config_loader()
    if not loader.is_loaded:
        snapshot = build_test_mode_payload()
        loader._snapshot = snapshot
        HealthStatusValues.load_from_bootstrap(snapshot.enums.enums)


@pytest.fixture(autouse=True)
def _reset_http_pool_cache():
    """Drop the process-wide ``_clients`` cache in :mod:`transport.http_pool`
    between every test.

    Without this, the first test to touch ``get_client(HttpClientKind.Llm)``
    caches a real ``httpx.AsyncClient`` on the module. Subsequent tests
    (e.g. ``tests/test_llm_providers.py::TestLocalLlmProvider`` which do
    ``with patch('httpx.AsyncClient'): ...``) patch the class but can't
    reach the cached instance, so the real client is used and the mocked
    response never comes back — causing ``test_generate_success`` and 6
    sibling tests to fail only when run after ~30 earlier test files.

    Clearing the cache forces ``get_client`` to rebuild on next call, at
    which point the in-scope ``patch('httpx.AsyncClient')`` intercepts
    construction correctly. The cost is trivial (dict re-init; no sockets
    are opened until a call is made)."""
    import transport.http_pool as _hp
    _hp._clients.clear()
    yield
    _hp._clients.clear()


@pytest.fixture(autouse=True)
def _ensure_python_test_mode_env():
    """Some tests set/pop ``PYTHON_TEST_MODE`` in an unbalanced way
    (e.g. ``finally: os.environ.pop(...)``). Once it's gone, downstream
    services that gate real HTTP calls behind the env var go to the
    network and time out. Reassert before *and* after each test."""
    os.environ["PYTHON_TEST_MODE"] = "true"
    yield
    os.environ["PYTHON_TEST_MODE"] = "true"


@pytest.fixture(autouse=True)
def _reset_aspnet_http_client_singleton():
    """Drop the process-wide ``_aspnet_http_client`` singleton between tests.

    Without this, the first test that touches
    ``integrations.aspnet_http_client.get_aspnet_http_client()`` instantiates
    a real ``AspNetHttpClient`` against whatever ``ASPNET_BASE_URL`` was in
    the bootstrap config at that moment. The instance keeps an httpx client
    pointed at that URL. Any subsequent test that imports
    ``aspnet_http_client`` (e.g. through ``config_polling._refresh_llm_routes``
    or background-loaded adaptive-learning state) gets the cached instance
    and the call goes out to the real network — ``getaddrinfo`` blocks
    until pytest-timeout fires.

    Resetting before and after each test keeps the singleton scoped to a
    single test's setup."""
    try:
        import integrations.aspnet_client_pkg as _ap
        _ap._aspnet_http_client = None
    except Exception:
        pass
    yield
    try:
        import integrations.aspnet_client_pkg as _ap
        _ap._aspnet_http_client = None
    except Exception:
        pass


@pytest.fixture
def sample_boat_data() -> Dict[str, Any]:
    return {
        "id": "boat-12345",
        "title": "2005 Catalina 34 MkII",
        "make": "Catalina",
        "model": "34 MkII",
        "year": 2005,
        "price": 75000,
        "currency": "USD",
        "length_overall": 34.0,
        "beam": 11.8,
        "draft": 5.5,
        "displacement": 11900,
        "location": "San Diego, CA",
        "city": "San Diego",
        "state": "California",
        "country": "United States",
        "description": "Well-maintained cruiser with many upgrades. New sails in 2020.",
        "hull_material": "Fiberglass",
        "engine_type": "Diesel",
        "fuel_type": "Diesel",
        "boat_type": "Sailboat",
        "condition": "Good",
        "source_url": "https://example.com/boat/12345",
        "images": [
            "https://example.com/images/boat1.jpg",
            "https://example.com/images/boat2.jpg"
        ],
        "listing_date": "2024-01-15"
    }


@pytest.fixture
def sample_boat_data_minimal() -> Dict[str, Any]:
    return {
        "title": "Used Sailboat",
        "price": 25000
    }


@pytest.fixture
def sample_boat_data_complete() -> Dict[str, Any]:
    return {
        "id": "boat-99999",
        "title": "2020 Beneteau Oceanis 46.1",
        "make": "Beneteau",
        "model": "Oceanis 46.1",
        "year": 2020,
        "price": 425000,
        "currency": "USD",
        "length_overall": 46.0,
        "beam": 15.0,
        "draft": 6.5,
        "displacement": 22500,
        "location": "Newport, RI",
        "city": "Newport",
        "state": "Rhode Island",
        "country": "United States",
        "description": "Brand new condition, fully loaded with all options.",
        "hull_material": "Fiberglass",
        "engine_type": "Yanmar 57HP",
        "engine_horsepower": 57,
        "fuel_type": "Diesel",
        "boat_type": "Sailboat",
        "condition": "Excellent",
        "source_url": "https://example.com/boat/99999",
        "main_image": "https://example.com/images/main.jpg",
        "images": [
            "https://example.com/images/boat1.jpg",
            "https://example.com/images/boat2.jpg",
            "https://example.com/images/boat3.jpg"
        ],
        "features": [
            "Bow thruster",
            "Full electronics package",
            "Solar panels",
            "Watermaker"
        ],
        "listing_date": "2024-01-01",
        "broker_name": "Test Yacht Sales",
        "broker_phone": "(555) 123-4567",
        "hin": "BENE12345A020"
    }


@pytest.fixture
def sample_html() -> str:
    return '''
    <!DOCTYPE html>
    <html>
    <head>
        <title>2005 Catalina 34 For Sale</title>
    </head>
    <body>
        <div class="boat-listing">
            <h1 class="listing-title">2005 Catalina 34 MkII</h1>
            <div class="price">$75,000</div>
            <div class="specs">
                <span class="length">34 ft</span>
                <span class="year">2005</span>
            </div>
            <div class="description">
                Well-maintained cruiser with many upgrades.
            </div>
            <div class="images">
                <img src="https://example.com/images/boat1.jpg" />
                <img src="https://example.com/images/boat2.jpg" />
            </div>
        </div>
    </body>
    </html>
    '''


@pytest.fixture
def sample_scraped_boats() -> List[Dict[str, Any]]:
    return [
        {
            "id": "boat-1",
            "title": "2010 Catalina 34",
            "make": "Catalina",
            "model": "34",
            "year": 2010,
            "price": 85000,
            "length": 34,
            "location": "San Diego, CA"
        },
        {
            "id": "boat-2",
            "title": "2015 Beneteau 38",
            "make": "Beneteau",
            "model": "38",
            "year": 2015,
            "price": 150000,
            "length": 38,
            "location": "Newport, RI"
        },
        {
            "id": "boat-3",
            "title": "2005 Hunter 33",
            "make": "Hunter",
            "model": "33",
            "year": 2005,
            "price": 55000,
            "length": 33,
            "location": "Annapolis, MD"
        },
        {
            "id": "boat-4",
            "title": "2018 Jeanneau 44",
            "make": "Jeanneau",
            "model": "44",
            "year": 2018,
            "price": 250000,
            "length": 44,
            "location": "Miami, FL"
        },
        {
            "id": "boat-5",
            "title": "2012 Catalina 35",
            "make": "Catalina",
            "model": "35",
            "year": 2012,
            "price": 95000,
            "length": 35,
            "location": "San Francisco, CA"
        }
    ]


@pytest.fixture
def sample_user_preferences() -> Dict[str, Any]:
    return {
        "price_range": {"min": 50000, "max": 150000},
        "boat_type": "Sailboat",
        "min_length": 30,
        "max_length": 40,
        "preferred_makes": ["Catalina", "Hunter", "Beneteau"],
        "location_preference": "California",
        "year_min": 2005,
        "features": ["furling mainsail", "autopilot"]
    }


@pytest.fixture
def mock_vector_service():
    mock = AsyncMock()
    mock.qdrant_client = AsyncMock()
    mock.collections = {
        'sailboat_listings': 'sailboat_listings',
        'visited_urls': 'visited_urls',
        'patterns': 'patterns_embeddings'
    }
    mock._get_embedding = AsyncMock(return_value=[0.1] * 384)
    mock.search = AsyncMock(return_value=[])
    mock.upsert = AsyncMock(return_value=True)
    return mock


@pytest.fixture
def mock_qdrant_client():
    mock = AsyncMock()
    mock.get_collections = AsyncMock(return_value=Mock(collections=[]))
    mock.delete_collection = AsyncMock(return_value=True)
    mock.create_collection = AsyncMock(return_value=True)
    mock.get_collection = AsyncMock(return_value=Mock(points_count=0))
    mock.query_points = AsyncMock(return_value=Mock(points=[]))
    mock.close = AsyncMock()
    return mock


@pytest.fixture
def mock_redis_client():
    mock = AsyncMock()
    mock.dbsize = AsyncMock(return_value=10)
    mock.flushdb = AsyncMock(return_value=True)
    mock.close = AsyncMock()
    mock.get = AsyncMock(return_value=None)
    mock.set = AsyncMock(return_value=True)
    mock.delete = AsyncMock(return_value=1)
    return mock


@pytest.fixture
def mock_aspnet_client():
    mock = AsyncMock()
    mock.report_semantic_analysis_results = AsyncMock(return_value=True)
    mock.report_market_intelligence_results = AsyncMock(return_value=True)
    mock.report_recommendation_results = AsyncMock(return_value=True)
    mock.report_learning_adaptation_results = AsyncMock(return_value=True)
    mock.report_scraping_failed = AsyncMock(return_value=True)
    mock.report_scraping_progress = AsyncMock(return_value=True)
    mock.report_listing_extracted = AsyncMock(return_value=True)
    return mock


@pytest.fixture
def mock_llm_client():
    mock = AsyncMock()
    mock.query_model = AsyncMock(return_value='{"result": "success"}')
    mock.is_available = AsyncMock(return_value=True)
    mock.get_models = AsyncMock(return_value=["llama3", "mistral"])
    return mock


@pytest.fixture
def mock_llm_processor():
    mock = AsyncMock()
    mock.extract_data = AsyncMock(return_value={
        "title": "Test Boat",
        "price": 50000,
        "year": 2010
    })
    mock.analyze_content = AsyncMock(return_value={
        "content_type": "boat_listing",
        "quality_score": 0.85
    })
    return mock


@pytest.fixture
def mock_config():
    mock = Mock()
    mock.get = Mock(side_effect=lambda key, default=None: {
        'LLM_URL': 'http://localhost:1234',
        'LLM_MODEL': 'llama3',
        'MAX_CONCURRENT_SCRAPERS': 10,
        'MAX_CONCURRENT_REQUESTS': 5,
        'QDRANT_URL': 'http://localhost:6333',
        'REDIS_URL': 'redis://localhost:6379',
        'ASPNET_BASE_URL': 'http://localhost:5000'
    }.get(key, default))
    mock.get_int = Mock(side_effect=lambda key, default=0: {
        'MAX_CONCURRENT_SCRAPERS': 10,
        'MAX_CONCURRENT_REQUESTS': 5,
        'MAX_CONCURRENT_DOWNLOADS': 20
    }.get(key, default))
    mock.get_float = Mock(side_effect=lambda key, default=0.0: {
        'QUALITY_THRESHOLD': 0.5,
        'SIMILARITY_THRESHOLD': 0.7
    }.get(key, default))
    mock.get_bool = Mock(side_effect=lambda key, default=False: {
        'ENABLE_DEDUPLICATION': True,
        'ENABLE_ENRICHMENT': True
    }.get(key, default))
    mock.get_general_threshold = Mock(return_value=0.5)
    return mock


@pytest.fixture
def mock_httpx_response():
    def _create_response(status_code=200, json_data=None, text=""):
        mock = Mock()
        mock.status_code = status_code
        mock.json = Mock(return_value=json_data or {})
        mock.text = text
        mock.raise_for_status = Mock()
        if status_code >= 400:
            mock.raise_for_status.side_effect = Exception(f"HTTP {status_code}")
        return mock
    return _create_response


@pytest.fixture
def mock_aiohttp_session():
    mock = AsyncMock()
    mock.post = AsyncMock()
    mock.get = AsyncMock()
    mock.close = AsyncMock()
    return mock


@pytest.fixture
def generate_boat_listing():
    def _generator(**kwargs):
        base = {
            "id": f"boat-{kwargs.get('id', 'test')}",
            "title": f"{kwargs.get('year', 2010)} {kwargs.get('make', 'Test')} {kwargs.get('model', 'Boat')}",
            "make": kwargs.get('make', 'Test'),
            "model": kwargs.get('model', 'Boat'),
            "year": kwargs.get('year', 2010),
            "price": kwargs.get('price', 50000),
            "length_overall": kwargs.get('length', 30),
            "location": kwargs.get('location', 'Test Location'),
            "source_url": kwargs.get('url', 'https://example.com/test')
        }
        base.update(kwargs)
        return base
    return _generator


@pytest.fixture
def generate_search_result():
    def _generator(**kwargs):
        return {
            "item_id": kwargs.get('item_id', 'result-1'),
            "boat_data": kwargs.get('boat_data', {}),
            "similarity_score": kwargs.get('similarity', 0.85),
            "relevance_score": kwargs.get('relevance', 0.80),
            "market_analysis": kwargs.get('market_analysis', {}),
            "recommendation_reasons": kwargs.get('reasons', ["Test reason"])
        }
    return _generator


@pytest.fixture
def run_async():
    def _run(coro):
        return asyncio.get_event_loop().run_until_complete(coro)
    return _run


@pytest.fixture(autouse=True)
def cleanup_after_test():
    yield


def pytest_configure(config):
    config.addinivalue_line(
        "markers", "slow: marks tests as slow (deselect with '-m \"not slow\"')"
    )
    config.addinivalue_line(
        "markers", "integration: marks tests as integration tests"
    )
    config.addinivalue_line(
        "markers", "unit: marks tests as unit tests"
    )
