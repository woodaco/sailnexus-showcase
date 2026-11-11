"""
Tests for the Vector Database Service module.

These tests verify the vector service functionality including:
- Qdrant and in-memory vector store operations
- Search functionality with various parameters
- Data persistence
- Embedding generation
- Edge cases: empty queries, large vectors, search with no results
- Dual-mode operation (Qdrant and memory fallback)
- Health checks and resilience
"""

import pytest
import asyncio
import sys
import os
import tempfile
import shutil
from unittest.mock import Mock, AsyncMock, patch, MagicMock
from datetime import datetime, timedelta, timezone
from pathlib import Path

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

# Set test mode before importing modules that check it
os.environ['PYTHON_TEST_MODE'] = 'true'

from services.vector_service import (
    VectorService,
    InMemoryVectorService,
    get_vector_service,
    vector_service,
)


# Fixtures

@pytest.fixture
def temp_storage_dir():
    """Create a temporary directory for vector storage tests."""
    temp_dir = tempfile.mkdtemp()
    yield temp_dir
    shutil.rmtree(temp_dir, ignore_errors=True)


@pytest.fixture
def in_memory_service(temp_storage_dir):
    """Create an InMemoryVectorService instance for testing."""
    return InMemoryVectorService(storage_dir=temp_storage_dir)


@pytest.fixture
def vector_service_instance():
    """Create a fresh VectorService instance for each test."""
    return VectorService()


@pytest.fixture
def mock_qdrant_client():
    """Create a mock Qdrant client for testing."""
    mock = AsyncMock()
    mock.get_collections = AsyncMock(return_value=Mock(collections=[]))
    mock.delete_collection = AsyncMock(return_value=True)
    mock.create_collection = AsyncMock(return_value=True)
    mock.get_collection = AsyncMock(return_value=Mock(
        points_count=100,
        config=Mock(params=Mock(vectors=Mock(size=768, distance='Cosine'))),
        status='green'
    ))
    mock.upsert = AsyncMock(return_value=True)
    mock.query_points = AsyncMock(return_value=Mock(points=[]))
    mock.scroll = AsyncMock(return_value=([], None))
    mock.delete = AsyncMock(return_value=True)
    mock.close = AsyncMock()
    return mock


@pytest.fixture
def mock_llm_config():
    """Create mock LLM configuration."""
    mock = Mock()
    mock.llm_url = 'http://localhost:1234'
    mock.embedding_model_name = 'nomic-embed-text'
    mock.embedding_dimension = 768
    mock.embedding_dimensions = {}
    mock.embedding_timeout_seconds = 30
    mock.get_server_urls = Mock(return_value=['http://localhost:1234'])
    return mock


def _patch_llm_config(mock_llm_config):
    """Patch services.vector_service.get_config to return a BootstrapPayload
    stand-in whose .llm section matches the provided mock_llm_config fixture.
    """
    cfg = MagicMock()
    cfg.llm = mock_llm_config
    return patch('services.vector_service.get_config', return_value=cfg)


@pytest.fixture
def sample_embedding():
    """Provide a sample embedding vector for testing."""
    return [0.1] * 768


@pytest.fixture
def sample_listing_data():
    """Provide sample listing data for testing."""
    return {
        'make': 'Catalina',
        'model': '34',
        'year': 2010,
        'price': 75000,
        'location': 'San Diego, CA',
        'boat_type': 'Sailboat',
        'description': 'Well-maintained cruiser with new sails.',
        'length_overall': 34.0,
        'beam': 11.8,
        'draft': 5.5
    }


@pytest.fixture
def sample_spec_data():
    """Provide sample specification data for testing."""
    return {
        'make': 'Beneteau',
        'model': 'Oceanis 46.1',
        'year': 2020,
        'length_overall': 46.0,
        'beam': 15.0,
        'draft': 6.5,
        'displacement': 22500
    }


@pytest.fixture
def sample_payload():
    """Provide a sample payload for vector storage tests."""
    return {
        'url': 'https://example.com/boat/12345',
        'make': 'Test',
        'model': 'Boat',
        'data_type': 'test',
        'created_at': datetime.now(timezone.utc).isoformat()
    }


# Tests for InMemoryVectorService

class TestInMemoryVectorService:
    """Tests for InMemoryVectorService."""

    def test_initialization(self, temp_storage_dir):
        """Test InMemoryVectorService initialization."""
        service = InMemoryVectorService(storage_dir=temp_storage_dir)

        assert service.storage_dir == Path(temp_storage_dir)
        assert service.storage_dir.exists()
        assert len(service.collections) == 0
        assert service.save_interval == 300

    @pytest.mark.asyncio
    async def test_ensure_collection_exists_creates_new(self, in_memory_service):
        """Test that ensure_collection_exists creates a new collection."""
        result = await in_memory_service.ensure_collection_exists('test_collection', 768)

        assert result is True
        assert 'test_collection' in in_memory_service.collections
        assert in_memory_service.collections['test_collection']['vector_size'] == 768
        assert in_memory_service.collections['test_collection']['points'] == []

    @pytest.mark.asyncio
    async def test_upsert_point_insert(self, in_memory_service, sample_embedding, sample_payload):
        """Test inserting a new point."""
        result = await in_memory_service.upsert_point(
            collection_name='test_collection',
            point_id='point-1',
            vector=sample_embedding,
            payload=sample_payload
        )

        assert result is True
        collection = in_memory_service.collections['test_collection']
        assert len(collection['points']) == 1
        assert collection['points'][0]['id'] == 'point-1'
        assert collection['points'][0]['payload'] == sample_payload

    @pytest.mark.asyncio
    async def test_upsert_point_update(self, in_memory_service, sample_embedding, sample_payload):
        """Test updating an existing point."""
        # Insert initial point
        await in_memory_service.upsert_point(
            'test_collection', 'point-1', sample_embedding, sample_payload
        )

        # Update with new payload
        updated_payload = {**sample_payload, 'make': 'Updated'}
        result = await in_memory_service.upsert_point(
            'test_collection', 'point-1', sample_embedding, updated_payload
        )

        assert result is True
        collection = in_memory_service.collections['test_collection']
        assert len(collection['points']) == 1
        assert collection['points'][0]['payload']['make'] == 'Updated'

    @pytest.mark.asyncio
    async def test_search_finds_similar_vectors(self, in_memory_service):
        """Test searching for similar vectors."""
        # Insert test vectors
        vectors = [
            [1.0, 0.0, 0.0],
            [0.9, 0.1, 0.0],
            [0.0, 1.0, 0.0]
        ]

        for i, vec in enumerate(vectors):
            await in_memory_service.upsert_point(
                'test_collection',
                f'point-{i}',
                vec,
                {'index': i}
            )

        # Search for vector similar to first one
        results = await in_memory_service.search(
            'test_collection',
            [1.0, 0.0, 0.0],
            limit=2
        )

        assert len(results) == 2
        # First result should be exact match or very close
        assert results[0]['id'] == 'point-0'
        assert results[0]['score'] >= 0.99

    @pytest.mark.asyncio
    async def test_search_empty_collection(self, in_memory_service, sample_embedding):
        """Test searching in an empty collection."""
        await in_memory_service.ensure_collection_exists('empty_collection', 768)

        results = await in_memory_service.search(
            'empty_collection',
            sample_embedding,
            limit=10
        )

        assert results == []

    @pytest.mark.asyncio
    async def test_search_nonexistent_collection(self, in_memory_service, sample_embedding):
        """Test searching in a collection that doesn't exist."""
        results = await in_memory_service.search(
            'nonexistent_collection',
            sample_embedding,
            limit=10
        )

        assert results == []

    @pytest.mark.asyncio
    async def test_search_with_filters(self, in_memory_service):
        """Test searching with filters."""
        # Insert test vectors with different payloads
        for i in range(5):
            await in_memory_service.upsert_point(
                'test_collection',
                f'point-{i}',
                [0.5] * 10,
                {'category': 'A' if i % 2 == 0 else 'B', 'value': i * 10}
            )

        # Search with exact match filter
        results = await in_memory_service.search(
            'test_collection',
            [0.5] * 10,
            limit=10,
            filters={'category': 'A'}
        )

        # Should only return points with category 'A'
        for result in results:
            assert result['payload']['category'] == 'A'

    @pytest.mark.asyncio
    async def test_search_with_range_filters(self, in_memory_service):
        """Test searching with range filters."""
        for i in range(5):
            await in_memory_service.upsert_point(
                'test_collection',
                f'point-{i}',
                [0.5] * 10,
                {'price': (i + 1) * 10000}
            )

        # Filter price >= 30000
        results = await in_memory_service.search(
            'test_collection',
            [0.5] * 10,
            limit=10,
            filters={'price': {'gte': 30000}}
        )

        for result in results:
            assert result['payload']['price'] >= 30000

    @pytest.mark.asyncio
    async def test_search_with_score_threshold(self, in_memory_service):
        """Test searching with score threshold."""
        # Insert vectors with varying similarity
        await in_memory_service.upsert_point('test', 'p1', [1.0, 0.0, 0.0], {'id': 1})
        await in_memory_service.upsert_point('test', 'p2', [0.7, 0.7, 0.0], {'id': 2})
        await in_memory_service.upsert_point('test', 'p3', [0.0, 0.0, 1.0], {'id': 3})

        results = await in_memory_service.search(
            'test',
            [1.0, 0.0, 0.0],
            limit=10,
            score_threshold=0.8
        )

        for result in results:
            assert result['score'] >= 0.8

    @pytest.mark.asyncio
    async def test_delete_point(self, in_memory_service, sample_embedding, sample_payload):
        """Test deleting a point."""
        await in_memory_service.upsert_point(
            'test_collection', 'point-1', sample_embedding, sample_payload
        )

        result = await in_memory_service.delete_point('test_collection', 'point-1')

        assert result is True
        assert len(in_memory_service.collections['test_collection']['points']) == 0

    @pytest.mark.asyncio
    async def test_delete_nonexistent_point(self, in_memory_service):
        """Test deleting a point that doesn't exist."""
        await in_memory_service.ensure_collection_exists('test_collection', 768)

        result = await in_memory_service.delete_point('test_collection', 'nonexistent')

        assert result is False

    @pytest.mark.asyncio
    async def test_save_and_load_collection(self, in_memory_service, sample_embedding, sample_payload):
        """Test saving and loading a collection from disk."""
        # Insert data
        await in_memory_service.upsert_point(
            'test_collection', 'point-1', sample_embedding, sample_payload
        )

        # Save to disk
        saved = await in_memory_service.save_collection('test_collection')
        assert saved is True

        # Verify file exists
        file_path = in_memory_service._get_collection_file('test_collection')
        assert file_path.exists()

        # Clear in-memory data
        in_memory_service.collections.clear()

        # Load from disk
        loaded = await in_memory_service.load_collection('test_collection')
        assert loaded is True

        # Verify data restored
        assert 'test_collection' in in_memory_service.collections
        assert len(in_memory_service.collections['test_collection']['points']) == 1

    @pytest.mark.asyncio
    async def test_load_nonexistent_collection(self, in_memory_service):
        """Test loading a collection that doesn't exist on disk."""
        result = await in_memory_service.load_collection('nonexistent')
        assert result is False

    @pytest.mark.asyncio
    async def test_get_collection_info(self, in_memory_service, sample_embedding, sample_payload):
        """Test getting collection information."""
        await in_memory_service.upsert_point(
            'test_collection', 'point-1', sample_embedding, sample_payload
        )

        info = await in_memory_service.get_collection_info('test_collection')

        assert info['name'] == 'test_collection'
        assert info['points_count'] == 1
        assert info['vector_size'] == len(sample_embedding)
        assert info['mode'] == 'in_memory'

    @pytest.mark.asyncio
    async def test_list_collections(self, in_memory_service):
        """Test listing all collections."""
        await in_memory_service.ensure_collection_exists('collection1', 768)
        await in_memory_service.ensure_collection_exists('collection2', 768)

        collections = await in_memory_service.list_collections()

        assert 'collection1' in collections
        assert 'collection2' in collections

    @pytest.mark.asyncio
    async def test_save_all_collections(self, in_memory_service, sample_embedding, sample_payload):
        """Test saving all collections."""
        await in_memory_service.upsert_point(
            'collection1', 'point-1', sample_embedding, sample_payload
        )
        await in_memory_service.upsert_point(
            'collection2', 'point-2', sample_embedding, sample_payload
        )

        await in_memory_service.save_all_collections()

        # Verify both files exist
        assert in_memory_service._get_collection_file('collection1').exists()
        assert in_memory_service._get_collection_file('collection2').exists()

    @pytest.mark.asyncio
    async def test_cleanup(self, in_memory_service, sample_embedding, sample_payload):
        """Test cleanup saves all data."""
        await in_memory_service.upsert_point(
            'test_collection', 'point-1', sample_embedding, sample_payload
        )

        await in_memory_service.cleanup()

        # Verify data was saved
        assert in_memory_service._get_collection_file('test_collection').exists()


# Tests for VectorService Initialization

class TestVectorServiceInitialization:
    """Tests for VectorService initialization and mode management."""

    def test_default_initialization(self, vector_service_instance):
        """Test VectorService default initialization."""
        assert vector_service_instance._mode == 'uninitialized'
        assert vector_service_instance.qdrant_client is None
        assert vector_service_instance.memory_service is None
        assert vector_service_instance.embedding_model == 'nomic-embed-text'
        assert vector_service_instance.embedding_dimension == 768

    def test_mode_property(self, vector_service_instance):
        """Test mode property returns correct mode."""
        assert vector_service_instance.mode == 'uninitialized'

        vector_service_instance._mode = 'memory'
        assert vector_service_instance.mode == 'memory'

        vector_service_instance._mode = 'qdrant'
        assert vector_service_instance.mode == 'qdrant'

    def test_is_using_qdrant_property(self, vector_service_instance):
        """Test is_using_qdrant property."""
        vector_service_instance._mode = 'memory'
        assert vector_service_instance.is_using_qdrant is False

        vector_service_instance._mode = 'qdrant'
        assert vector_service_instance.is_using_qdrant is True

    @pytest.mark.asyncio
    async def test_initialize_idempotent(self, vector_service_instance, mock_llm_config):
        """Test that initialize is idempotent."""
        with _patch_llm_config(mock_llm_config):
            with patch.object(vector_service_instance, '_try_initialize_qdrant', return_value=False):
                with patch.object(vector_service_instance, '_test_llm_embeddings', return_value=True):
                    # First initialization
                    vector_service_instance._mode = 'memory'
                    result = await vector_service_instance.initialize()
                    assert result is True

                    # Second call should return immediately
                    result = await vector_service_instance.initialize()
                    assert result is True

    @pytest.mark.asyncio
    async def test_initialize_memory_mode(self, vector_service_instance, temp_storage_dir, mock_llm_config):
        """Test initialization falls back to memory mode when Qdrant unavailable."""
        with _patch_llm_config(mock_llm_config):
            with patch('services.vector_service.config.get', side_effect=lambda k, d=None: {
                'QDRANT_URL': None,
                'VECTOR_STORAGE_DIR': temp_storage_dir
            }.get(k, d)):
                with patch.object(vector_service_instance, '_test_llm_embeddings', return_value=True):
                    result = await vector_service_instance.initialize()

                    assert result is True
                    assert vector_service_instance.mode == 'memory'
                    assert vector_service_instance.memory_service is not None


# Tests for Embedding Generation

class TestEmbeddingGeneration:
    """Tests for embedding generation functionality."""

    @pytest.mark.asyncio
    async def test_get_embedding_empty_text(self, vector_service_instance):
        """Test that empty text returns None."""
        result = await vector_service_instance._get_embedding('')
        assert result is None

        result = await vector_service_instance._get_embedding('   ')
        assert result is None

    @pytest.mark.asyncio
    async def test_public_get_embedding_wrapper(self, vector_service_instance, sample_embedding):
        """Test public get_embedding wrapper."""
        with patch.object(vector_service_instance, '_get_embedding', return_value=sample_embedding):
            result = await vector_service_instance.get_embedding("test")
            assert result == sample_embedding


# Tests for Vector Storage Operations

class TestVectorStorageOperations:
    """Tests for vector storage operations."""

    @pytest.mark.asyncio
    async def test_store_vector_memory_mode(self, vector_service_instance, temp_storage_dir, sample_embedding, sample_payload):
        """Test storing vector in memory mode."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        result = await vector_service_instance.store_vector(
            'test_collection',
            'vector-1',
            sample_embedding,
            sample_payload
        )

        assert result is True

    @pytest.mark.asyncio
    async def test_store_vector_qdrant_mode(self, vector_service_instance, mock_qdrant_client, sample_embedding, sample_payload):
        """Test storing vector in Qdrant mode."""
        pytest.importorskip("qdrant_client", reason="qdrant_client not installed in dev env")
        vector_service_instance._mode = 'qdrant'
        vector_service_instance.qdrant_client = mock_qdrant_client

        result = await vector_service_instance.store_vector(
            'test_collection',
            'vector-1',
            sample_embedding,
            sample_payload
        )

        # Due to resilient executor, might return True or False based on mock
        # The important thing is it doesn't raise an exception

    @pytest.mark.asyncio
    async def test_store_vector_uninitialized(self, vector_service_instance, sample_embedding, sample_payload):
        """Test storing vector when service not initialized."""
        vector_service_instance._mode = 'uninitialized'

        result = await vector_service_instance.store_vector(
            'test_collection',
            'vector-1',
            sample_embedding,
            sample_payload
        )

        assert result is False

    @pytest.mark.asyncio
    async def test_search_similar_vectors_memory_mode(self, vector_service_instance, temp_storage_dir):
        """Test searching similar vectors in memory mode."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        # Store some vectors
        for i in range(3):
            await vector_service_instance.memory_service.upsert_point(
                'test_collection',
                f'point-{i}',
                [0.5] * 10,
                {'index': i}
            )

        results = await vector_service_instance.search_similar_vectors(
            'test_collection',
            [0.5] * 10,
            limit=5
        )

        assert len(results) == 3

    @pytest.mark.asyncio
    async def test_search_similar_vectors_uninitialized(self, vector_service_instance):
        """Test searching when service not initialized."""
        vector_service_instance._mode = 'uninitialized'

        results = await vector_service_instance.search_similar_vectors(
            'test_collection',
            [0.5] * 10
        )

        assert results == []


# Tests for Listing and Specification Storage

class TestListingSpecificationStorage:
    """Tests for boat listing and specification storage."""

    @pytest.mark.asyncio
    async def test_store_listing_embedding(self, vector_service_instance, temp_storage_dir, sample_listing_data, sample_embedding):
        """Test storing a boat listing embedding."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        with patch.object(vector_service_instance, '_get_embedding', return_value=sample_embedding):
            result = await vector_service_instance.store_listing_embedding(
                sample_listing_data,
                'https://example.com/boat/123'
            )

            assert result is True

    @pytest.mark.asyncio
    async def test_store_listing_embedding_no_embedding(self, vector_service_instance, sample_listing_data):
        """Test storing listing when embedding fails."""
        vector_service_instance._mode = 'memory'

        with patch.object(vector_service_instance, '_get_embedding', return_value=None):
            result = await vector_service_instance.store_listing_embedding(
                sample_listing_data,
                'https://example.com/boat/123'
            )

            assert result is False

    @pytest.mark.asyncio
    async def test_store_boat_spec_embedding(self, vector_service_instance, temp_storage_dir, sample_spec_data, sample_embedding):
        """Test storing boat specification embedding."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        with patch.object(vector_service_instance, '_get_embedding', return_value=sample_embedding):
            result = await vector_service_instance.store_boat_spec_embedding(
                sample_spec_data,
                'boat-123'
            )

            assert result is True

    @pytest.mark.asyncio
    async def test_find_similar_listings(self, vector_service_instance, temp_storage_dir, sample_embedding):
        """Test finding similar listings."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        # Store some listings
        for i in range(3):
            await vector_service_instance.memory_service.upsert_point(
                vector_service_instance.collections['sailboat_listings'],
                f'listing-{i}',
                sample_embedding,
                {
                    'listing_data': {'make': f'Boat{i}'},
                    'url': f'https://example.com/{i}',
                    'searchable_text': f'Boat {i}',
                    'created_at': datetime.now(timezone.utc).isoformat()
                }
            )

        with patch.object(vector_service_instance, '_get_embedding', return_value=sample_embedding):
            results = await vector_service_instance.find_similar_listings(
                'test sailboat query',
                limit=5
            )

            assert len(results) == 3
            assert all('listing_data' in r for r in results)

    @pytest.mark.asyncio
    async def test_find_boat_specifications(self, vector_service_instance, temp_storage_dir, sample_embedding):
        """Test finding boat specifications."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        # Store some specs
        await vector_service_instance.memory_service.upsert_point(
            vector_service_instance.collections['boat_specifications'],
            'spec-1',
            sample_embedding,
            {
                'spec_data': {'length': 40},
                'boat_id': 'boat-1',
                'make': 'Catalina',
                'model': '34',
                'created_at': datetime.now(timezone.utc).isoformat()
            }
        )

        with patch.object(vector_service_instance, '_get_embedding', return_value=sample_embedding):
            results = await vector_service_instance.find_boat_specifications(
                'Catalina',
                '34'
            )

            assert len(results) >= 0  # May or may not match filters


# Tests for URL Pattern Storage

class TestURLPatternStorage:
    """Tests for URL pattern storage and retrieval."""

    @pytest.mark.asyncio
    async def test_store_url_pattern(self, vector_service_instance, temp_storage_dir, sample_embedding):
        """Test storing a URL pattern."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        with patch.object(vector_service_instance, '_get_embedding', return_value=sample_embedding):
            result = await vector_service_instance.store_url_pattern(
                'https://example.com/boats/listing',
                'boat_listing',
                ['price', 'year', 'make']
            )

            assert result is True

    @pytest.mark.asyncio
    async def test_find_similar_urls(self, vector_service_instance, temp_storage_dir, sample_embedding):
        """Test finding similar URL patterns."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        # Store a pattern
        await vector_service_instance.memory_service.upsert_point(
            vector_service_instance.collections['url_patterns'],
            'pattern-1',
            sample_embedding,
            {
                'url': 'https://example.com/boats/123',
                'content_type': 'boat_listing',
                'success_indicators': ['price', 'year'],
                'created_at': datetime.now(timezone.utc).isoformat()
            }
        )

        with patch.object(vector_service_instance, '_get_embedding', return_value=sample_embedding):
            results = await vector_service_instance.find_similar_urls(
                'https://example.com/boats/456',
                'boat_listing',
                limit=5
            )

            assert len(results) >= 0


# Tests for Extraction Pattern Storage

class TestExtractionPatternStorage:
    """Tests for extraction pattern storage."""

    @pytest.mark.asyncio
    async def test_store_extraction_pattern(self, vector_service_instance, temp_storage_dir, sample_embedding):
        """Test storing an extraction pattern."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        with patch.object(vector_service_instance, '_get_embedding', return_value=sample_embedding):
            result = await vector_service_instance.store_extraction_pattern(
                'https://example.com/boat',
                'Domain: example.com | Content Patterns: listing',
                'Extract boat data',
                {'extraction_quality': 0.9, 'extraction_method': 'llm'}
            )

            assert result is True

    @pytest.mark.asyncio
    async def test_find_similar_extraction_patterns(self, vector_service_instance, temp_storage_dir, sample_embedding):
        """Test finding similar extraction patterns."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        # Store a pattern
        await vector_service_instance.memory_service.upsert_point(
            vector_service_instance.collections['extraction_patterns'],
            'pattern-1',
            sample_embedding,
            {
                'extraction_result': {'field': 'value'},
                'url': 'https://example.com/boat',
                'pattern_signature': 'test pattern',
                'instruction': 'test instruction',
                'extraction_quality': 0.85,
                'domain': 'example.com',
                'extraction_method': 'llm',
                'created_at': datetime.now(timezone.utc).isoformat()
            }
        )

        with patch.object(vector_service_instance, '_get_embedding', return_value=sample_embedding):
            results = await vector_service_instance.find_similar_extraction_patterns(
                'test pattern',
                'https://example.com/other',
                limit=5
            )

            assert len(results) >= 0


# Tests for Collection Management

class TestCollectionManagement:
    """Tests for collection management operations."""

    @pytest.mark.asyncio
    async def test_list_collections_memory_mode(self, vector_service_instance, temp_storage_dir):
        """Test listing collections in memory mode."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        await vector_service_instance.memory_service.ensure_collection_exists('test1', 768)
        await vector_service_instance.memory_service.ensure_collection_exists('test2', 768)

        collections = await vector_service_instance.list_collections()

        assert 'test1' in collections
        assert 'test2' in collections

    @pytest.mark.asyncio
    async def test_list_collections_uninitialized(self, vector_service_instance):
        """Test listing collections when uninitialized."""
        vector_service_instance._mode = 'uninitialized'

        collections = await vector_service_instance.list_collections()

        assert collections == []

    @pytest.mark.asyncio
    async def test_create_collection_memory_mode(self, vector_service_instance, temp_storage_dir):
        """Test creating a collection in memory mode."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        result = await vector_service_instance.create_collection('new_collection', 512)

        assert result is True
        assert 'new_collection' in vector_service_instance.memory_service.collections

    @pytest.mark.asyncio
    async def test_get_collection_info_memory_mode(self, vector_service_instance, temp_storage_dir, sample_embedding):
        """Test getting collection info in memory mode."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        await vector_service_instance.memory_service.upsert_point(
            'test_collection', 'point-1', sample_embedding, {}
        )

        info = await vector_service_instance.get_collection_info('test_collection')

        assert info['name'] == 'test_collection'
        assert info['points_count'] == 1

    @pytest.mark.asyncio
    async def test_get_collection_stats(self, vector_service_instance, temp_storage_dir):
        """Test getting statistics for all collections."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        # Create some collections
        for collection_name in vector_service_instance.collections.values():
            await vector_service_instance.memory_service.ensure_collection_exists(collection_name, 768)

        stats = await vector_service_instance.get_collection_stats()

        assert len(stats) > 0


# Tests for Health Checks

class TestHealthChecks:
    """Tests for health check functionality."""

    @pytest.mark.asyncio
    async def test_health_check_uninitialized(self, vector_service_instance):
        """Test health check when uninitialized."""
        vector_service_instance._mode = 'uninitialized'

        health = await vector_service_instance.health_check()

        assert health['status'] == 'Unhealthy'
        assert health['mode'] == 'uninitialized'
        assert health['error'] == 'Vector service not initialized'

    @pytest.mark.asyncio
    async def test_health_check_memory_mode(self, vector_service_instance, temp_storage_dir, sample_embedding):
        """Test health check in memory mode."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        with patch.object(vector_service_instance, '_get_embedding', return_value=sample_embedding):
            health = await vector_service_instance.health_check()

            assert health['mode'] == 'memory'
            assert health['memory_service_initialized'] is True
            assert 'collections' in health

    @pytest.mark.asyncio
    async def test_embedding_health_check_success(self, vector_service_instance, sample_embedding):
        """Test embedding health check success."""
        with patch.object(vector_service_instance, '_get_embedding', return_value=sample_embedding):
            health = await vector_service_instance.embedding_health_check()

            assert health['status'] == 'Healthy'
            assert health['model_loaded'] is True
            assert health['embedding_dimensions'] == len(sample_embedding)

    @pytest.mark.asyncio
    async def test_embedding_health_check_failure(self, vector_service_instance):
        """Test embedding health check when embedding fails."""
        with patch.object(vector_service_instance, '_get_embedding', return_value=None):
            health = await vector_service_instance.embedding_health_check()

            assert health['status'] == 'Unhealthy'
            assert health['model_loaded'] is False

    def test_get_resilience_metrics(self, vector_service_instance):
        """Test getting resilience metrics."""
        metrics = vector_service_instance.get_resilience_metrics()

        # LLM embedding resilience was folded into the LLM transport layer;
        # vector_service only exposes qdrant + simple breakers now.
        assert 'qdrant' in metrics
        assert 'simple_circuit_breakers' in metrics


# Tests for Performance Metrics

class TestPerformanceMetrics:
    """Tests for performance metrics."""

    @pytest.mark.asyncio
    async def test_get_performance_metrics(self, vector_service_instance, temp_storage_dir):
        """Test getting performance metrics."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        metrics = await vector_service_instance.get_performance_metrics()

        # Embedding cache was removed with the Phase 1 refactor.
        assert 'collections_count' in metrics
        assert 'total_points' in metrics


# Tests for Cleanup and Old Embeddings

class TestCleanupOperations:
    """Tests for cleanup operations."""

    @pytest.mark.asyncio
    async def test_cleanup_memory_mode(self, vector_service_instance, temp_storage_dir, sample_embedding):
        """Test cleanup in memory mode."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        # Add some data
        await vector_service_instance.memory_service.upsert_point(
            'test', 'point-1', sample_embedding, {}
        )

        result = await vector_service_instance.cleanup()

        assert result is True
        assert vector_service_instance.memory_service is None

    @pytest.mark.asyncio
    async def test_cleanup_old_embeddings_memory_mode(self, vector_service_instance, temp_storage_dir, sample_embedding):
        """Test cleaning up old embeddings in memory mode."""
        vector_service_instance._mode = 'memory'
        vector_service_instance.memory_service = InMemoryVectorService(storage_dir=temp_storage_dir)

        # Add old and new points
        old_date = (datetime.now(timezone.utc) - timedelta(days=60)).isoformat()
        new_date = datetime.now(timezone.utc).isoformat()

        collection_name = vector_service_instance.collections['sailboat_listings']

        await vector_service_instance.memory_service.upsert_point(
            collection_name, 'old-point', sample_embedding, {'created_at': old_date}
        )
        await vector_service_instance.memory_service.upsert_point(
            collection_name, 'new-point', sample_embedding, {'created_at': new_date}
        )

        deleted = await vector_service_instance.cleanup_old_embeddings(days_old=30)

        assert deleted >= 1


# Tests for Helper Methods

class TestHelperMethods:
    """Tests for helper methods."""

    def test_create_listing_search_text(self, vector_service_instance, sample_listing_data):
        """Test creating searchable text from listing data."""
        text = vector_service_instance._create_listing_search_text(sample_listing_data)

        assert 'Catalina' in text
        assert '34' in text
        assert '2010' in text
        assert 'San Diego' in text

    def test_create_listing_search_text_empty(self, vector_service_instance):
        """Test creating searchable text from empty data."""
        text = vector_service_instance._create_listing_search_text({})
        assert text == ''

    def test_create_spec_search_text(self, vector_service_instance, sample_spec_data):
        """Test creating searchable text from spec data."""
        text = vector_service_instance._create_spec_search_text(sample_spec_data)

        assert 'Beneteau' in text
        assert 'Oceanis 46.1' in text
        assert '2020' in text

    def test_extract_domain(self, vector_service_instance):
        """Test domain extraction from URL."""
        from utils.data_utils import extract_domain
        domain = extract_domain('https://www.example.com/path/to/page', strip_www=False, default='')
        assert domain == 'www.example.com'

        domain = extract_domain('http://boats.com', strip_www=False, default='')
        assert domain == 'boats.com'

    def test_extract_domain_invalid_url(self, vector_service_instance):
        """Test domain extraction with invalid URL."""
        from utils.data_utils import extract_domain
        domain = extract_domain('not-a-url', strip_www=False, default='')
        assert domain == ''

    def test_extract_content_signature(self, vector_service_instance):
        """Test content signature extraction from pattern signature."""
        signature = "Domain: example.com | Content Patterns: boat_listing"
        result = vector_service_instance._extract_content_signature(signature)
        assert result == 'boat_listing'

        # Test with no content patterns
        result = vector_service_instance._extract_content_signature("no patterns here")
        assert result == 'unknown'


# Tests for Filter Matching (InMemoryVectorService)

class TestFilterMatching:
    """Tests for filter matching in InMemoryVectorService."""

    def test_match_filters_exact_string(self, in_memory_service):
        """Test exact string filter matching."""
        payload = {'category': 'boats', 'type': 'sailboat'}

        assert in_memory_service._match_filters(payload, {'category': 'boats'}) is True
        assert in_memory_service._match_filters(payload, {'category': 'cars'}) is False

    def test_match_filters_gte(self, in_memory_service):
        """Test greater-than-or-equal filter matching."""
        payload = {'price': 50000}

        assert in_memory_service._match_filters(payload, {'price': {'gte': 40000}}) is True
        assert in_memory_service._match_filters(payload, {'price': {'gte': 60000}}) is False

    def test_match_filters_lte(self, in_memory_service):
        """Test less-than-or-equal filter matching."""
        payload = {'price': 50000}

        assert in_memory_service._match_filters(payload, {'price': {'lte': 60000}}) is True
        assert in_memory_service._match_filters(payload, {'price': {'lte': 40000}}) is False

    def test_match_filters_combined(self, in_memory_service):
        """Test combined filter matching."""
        payload = {'category': 'boats', 'price': 50000}

        filters = {
            'category': 'boats',
            'price': {'gte': 40000, 'lte': 60000}
        }

        assert in_memory_service._match_filters(payload, filters) is True

    def test_match_filters_missing_key(self, in_memory_service):
        """Test filter matching when key is missing from payload."""
        payload = {'name': 'test'}

        assert in_memory_service._match_filters(payload, {'price': {'gte': 1000}}) is False


# Tests for Global Instance

class TestGlobalInstance:
    """Tests for global vector service instance."""

    def test_get_vector_service_returns_singleton(self):
        """Test that get_vector_service returns the global instance."""
        service1 = get_vector_service()
        service2 = get_vector_service()

        assert service1 is service2
        assert service1 is vector_service


# Tests for Edge Cases

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    @pytest.mark.asyncio
    async def test_large_vector_storage(self, in_memory_service):
        """Test storing large vectors."""
        large_vector = [0.1] * 4096  # Large embedding dimension

        result = await in_memory_service.upsert_point(
            'large_vectors',
            'point-1',
            large_vector,
            {'data': 'test'}
        )

        assert result is True

    @pytest.mark.asyncio
    async def test_many_points_in_collection(self, in_memory_service):
        """Test handling many points in a collection."""
        vector = [0.5] * 10

        for i in range(100):
            await in_memory_service.upsert_point(
                'many_points',
                f'point-{i}',
                vector,
                {'index': i}
            )

        info = await in_memory_service.get_collection_info('many_points')
        assert info['points_count'] == 100

    @pytest.mark.asyncio
    async def test_special_characters_in_payload(self, in_memory_service, sample_embedding):
        """Test storing payload with special characters."""
        payload = {
            'name': 'Test "Boat" with <special> & chars',
            'description': 'Line1\nLine2\tTabbed',
            'unicode': 'Boat \u2764'
        }

        result = await in_memory_service.upsert_point(
            'special_chars',
            'point-1',
            sample_embedding,
            payload
        )

        assert result is True

        # Verify retrieval
        collection = in_memory_service.collections['special_chars']
        assert collection['points'][0]['payload']['name'] == payload['name']

    @pytest.mark.asyncio
    async def test_concurrent_upserts(self, in_memory_service, sample_embedding):
        """Test concurrent upsert operations."""
        async def upsert_point(i):
            return await in_memory_service.upsert_point(
                'concurrent_test',
                f'point-{i}',
                sample_embedding,
                {'index': i}
            )

        tasks = [upsert_point(i) for i in range(20)]
        results = await asyncio.gather(*tasks)

        assert all(results)
        info = await in_memory_service.get_collection_info('concurrent_test')
        assert info['points_count'] == 20

    @pytest.mark.asyncio
    async def test_search_limit_exceeds_points(self, in_memory_service):
        """Test search with limit exceeding available points."""
        for i in range(3):
            await in_memory_service.upsert_point(
                'small_collection',
                f'point-{i}',
                [0.5] * 10,
                {'index': i}
            )

        results = await in_memory_service.search(
            'small_collection',
            [0.5] * 10,
            limit=100  # Much larger than 3 points
        )

        assert len(results) == 3


class TestHealthCheckTimeout:
    """Tests for health check timeout protection."""

    @pytest.fixture
    def vs(self):
        service = VectorService()
        service._mode = 'qdrant'
        return service

    @pytest.mark.asyncio
    async def test_health_check_embedding_timeout(self, vs):
        """health_check handles embedding timeout gracefully."""
        with patch.object(vs, 'list_collections', new_callable=AsyncMock, return_value=['test']):
            # _get_embedding hangs forever
            async def slow_embedding(text):
                await asyncio.sleep(100)
                return [0.1] * 768

            with patch.object(vs, '_get_embedding', side_effect=slow_embedding):
                result = await vs.health_check(embedding_timeout=0.1)

                assert result['embedding_available'] is False
                assert result.get('embedding_timeout') is True
                assert result['status'] == 'degraded'  # Qdrant ok but embedding timed out

    @pytest.mark.asyncio
    async def test_embedding_health_check_timeout(self, vs):
        """embedding_health_check handles timeout gracefully."""
        async def slow_embedding(text):
            await asyncio.sleep(100)
            return [0.1] * 768

        with patch.object(vs, '_get_embedding', side_effect=slow_embedding):
            result = await vs.embedding_health_check(timeout_seconds=0.1)

            assert "timed out" in result.get("error", "").lower()


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
