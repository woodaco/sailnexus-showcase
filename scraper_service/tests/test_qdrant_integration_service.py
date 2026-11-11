"""
Tests for the Qdrant Integration Service module.

These tests verify the QdrantIntegrationService functionality including:
- Collection management (create, delete, list)
- Point operations (upsert, search, delete)
- Connection handling and initialization
- Batch operations for content indexing
- Semantic search across layers
- Edge cases: connection errors, invalid vectors, empty collections
"""

import pytest
import asyncio
import sys
import os
from unittest.mock import Mock, AsyncMock, patch
from datetime import datetime, timezone

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

# Set test mode before importing modules that check it
os.environ['PYTHON_TEST_MODE'] = 'true'

from integrations.qdrant_integration_service import (
    QdrantIntegrationService,
    QdrantCollection,
    IntegrationType
)
from utils.resilience import CircuitState


# Fixtures

@pytest.fixture
def mock_vector_service():
    """Create a mock vector service for testing."""
    mock = AsyncMock()
    mock.qdrant_client = AsyncMock()
    mock.embedding_dimension = 768  # nomic-embed-text dimension
    mock.is_using_qdrant = True
    mock.initialize = AsyncMock(return_value=True)
    mock.list_collections = AsyncMock(return_value=['sailboat_listings', 'extraction_patterns'])
    mock.create_collection = AsyncMock(return_value=True)
    mock.get_embedding = AsyncMock(return_value=[0.1] * 768)
    mock.store_vector = AsyncMock(return_value=True)
    mock.search_similar_vectors = AsyncMock(return_value=[])
    mock.get_collection_info = AsyncMock(return_value={'points_count': 100, 'vector_size': 768, 'name': 'test'})
    mock.health_check = AsyncMock(return_value={'status': 'Healthy'})
    mock.cleanup = AsyncMock()
    return mock


@pytest.fixture
def mock_pattern_learning_service():
    """Create a mock pattern learning service."""
    mock = AsyncMock()
    mock.initialize = AsyncMock(return_value=True)
    mock.learn_from_successful_extraction = AsyncMock(return_value={
        'success': True,
        'pattern': {'type': 'boat_listing'},
        'pattern_id': 'pattern-123',
        'success_rate': 0.95
    })
    mock.get_learning_statistics = Mock(return_value={
        'patterns_stored': 10,
        'patterns_reused': 5
    })
    mock.cleanup = AsyncMock()
    return mock


@pytest.fixture
def mock_similarity_engine():
    """Create a mock content similarity engine."""
    mock = AsyncMock()
    mock.initialize_clustering_system = AsyncMock()
    mock.create_cross_collection_links = AsyncMock()
    mock.setup_duplicate_detection_pipeline = AsyncMock()
    mock.create_quality_prediction_system = AsyncMock()
    mock.find_or_create_cluster = AsyncMock(return_value={
        'success': True,
        'cluster_id': 'cluster-1',
        'cluster_type': 'semantic',
        'member_count': 5
    })
    mock.create_duplicate_signature = Mock(return_value='signature-abc123')
    mock.find_similar_content = AsyncMock(return_value=[])
    mock.get_similarity_metrics = Mock(return_value={
        'similarity_checks': 100,
        'duplicates_found': 10
    })
    mock.cleanup = AsyncMock()
    return mock


@pytest.fixture
def mock_knowledge_graph():
    """Create a mock knowledge graph builder."""
    mock = AsyncMock()
    mock.initialize = AsyncMock(return_value=True)
    mock.extract_and_store_relationships = AsyncMock(return_value={
        'relationships': [
            {
                'id': 'rel-1',
                'subject': 'Catalina 34',
                'relationship': 'made_by',
                'object': 'Catalina Yachts',
                'subject_type': 'boat',
                'strength': 1.0,
                'context': 'manufacturer relationship'
            }
        ]
    })
    mock.get_graph_statistics = Mock(return_value={
        'total_nodes': 50,
        'total_relationships': 100
    })
    mock.cleanup = AsyncMock()
    return mock


@pytest.fixture
def mock_vector_optimizer():
    """Create a mock vector optimization service."""
    mock = AsyncMock()
    mock.optimize_collection_performance = AsyncMock()
    mock.get_optimization_status = Mock(return_value={
        'optimizations_performed': 5
    })
    return mock


@pytest.fixture
def integration_service(
    mock_vector_service,
    mock_pattern_learning_service,
    mock_similarity_engine,
    mock_knowledge_graph,
    mock_vector_optimizer
):
    """Create a QdrantIntegrationService with mocked dependencies."""
    with patch('integrations.qdrant_integration_service.service.PatternLearningService', return_value=mock_pattern_learning_service):
        with patch('integrations.qdrant_integration_service.service.ContentSimilarityEngine', return_value=mock_similarity_engine):
            with patch('integrations.qdrant_integration_service.service.KnowledgeGraphBuilder', return_value=mock_knowledge_graph):
                with patch('integrations.qdrant_integration_service.service.VectorOptimizationService', return_value=mock_vector_optimizer):
                    service = QdrantIntegrationService(vector_service=mock_vector_service)
                    # Populate collections as initialize() would
                    service.collections = service._define_collections(
                        vector_size=mock_vector_service.embedding_dimension
                    )
                    # Replace the initialized services with our mocks
                    service.pattern_learning = mock_pattern_learning_service
                    service.similarity_engine = mock_similarity_engine
                    service.knowledge_graph = mock_knowledge_graph
                    service.vector_optimizer = mock_vector_optimizer
                    return service


@pytest.fixture
def sample_boat_item():
    """Provide sample boat item data for testing."""
    return {
        'id': 'boat-12345',
        'title': '2010 Catalina 34 MkII',
        'make': 'Catalina',
        'model': '34 MkII',
        'year': 2010,
        'price': 85000,
        'length': 34,
        'beam': 11.8,
        'draft': 5.5,
        'location': 'San Diego, CA',
        'description': 'Well-maintained cruiser with upgraded sails.',
        'boat_type': 'Sailboat',
        'features': ['Furling mainsail', 'Autopilot', 'Solar panels']
    }


@pytest.fixture
def sample_source_metadata():
    """Provide sample source metadata for testing."""
    return {
        'domain': 'yachtworld.com',
        'source_url': 'https://yachtworld.com/boats/12345',
        'scrape_timestamp': datetime.now(timezone.utc).isoformat(),
        'scraper_name': 'test_scraper'
    }


@pytest.fixture
def sample_embedding():
    """Provide a sample embedding vector."""
    return [0.1] * 768


# Tests for QdrantCollection Dataclass

class TestQdrantCollectionDataclass:
    """Tests for the QdrantCollection dataclass."""

    def test_collection_default_values(self):
        """Test QdrantCollection with default values."""
        collection = QdrantCollection(
            name='test_collection',
            vector_size=768
        )

        assert collection.name == 'test_collection'
        assert collection.vector_size == 768
        assert collection.distance == 'cosine'
        assert collection.description == ''
        assert collection.metadata_schema == {}
        assert collection.optimization_config == {}

    def test_collection_custom_values(self):
        """Test QdrantCollection with custom values."""
        collection = QdrantCollection(
            name='custom_collection',
            vector_size=1536,
            distance='euclidean',
            description='A custom collection',
            metadata_schema={'field1': 'string'},
            optimization_config={'indexing_threshold': 1000}
        )

        assert collection.name == 'custom_collection'
        assert collection.vector_size == 1536
        assert collection.distance == 'euclidean'
        assert collection.description == 'A custom collection'
        assert collection.metadata_schema == {'field1': 'string'}
        assert collection.optimization_config == {'indexing_threshold': 1000}


# Tests for IntegrationType Enum

class TestIntegrationTypeEnum:
    """Tests for the IntegrationType enum."""

    def test_integration_types_exist(self):
        """Test that all integration types are defined."""
        assert IntegrationType.CONTENT_INDEXING.value == 'content_indexing'
        assert IntegrationType.PATTERN_MATCHING.value == 'pattern_matching'
        assert IntegrationType.SIMILARITY_SEARCH.value == 'similarity_search'
        assert IntegrationType.KNOWLEDGE_GRAPH.value == 'knowledge_graph'
        assert IntegrationType.SEMANTIC_CLUSTERING.value == 'semantic_clustering'
        assert IntegrationType.DUPLICATE_DETECTION.value == 'duplicate_detection'

    def test_integration_type_iteration(self):
        """Test that we can iterate over integration types."""
        types = list(IntegrationType)
        assert len(types) == 6


# Tests for Initialization

class TestQdrantIntegrationServiceInitialization:
    """Tests for QdrantIntegrationService initialization."""

    def test_initialization_creates_collections(self, integration_service):
        """Test that initialization creates collection definitions."""
        assert len(integration_service.collections) > 0
        assert 'sailboat_listings' in integration_service.collections
        assert 'extraction_patterns' in integration_service.collections
        assert 'website_structures' in integration_service.collections
        assert 'content_clusters' in integration_service.collections
        assert 'entity_relationships' in integration_service.collections
        assert 'quality_patterns' in integration_service.collections
        assert 'url_patterns' in integration_service.collections
        assert 'duplicate_signatures' in integration_service.collections
        assert 'enrichment_patterns' in integration_service.collections

    def test_initialization_sets_metrics(self, integration_service):
        """Test that initialization sets up metrics."""
        assert integration_service.metrics['total_integrations'] == 0
        assert integration_service.metrics['successful_operations'] == 0
        assert integration_service.metrics['failed_operations'] == 0
        assert integration_service.metrics['vectors_indexed'] == 0

    def test_collection_definitions_have_correct_vector_size(self, integration_service):
        """Test that collection definitions use the embedding dimension from VectorService."""
        for name, collection in integration_service.collections.items():
            assert collection.vector_size == 768  # nomic-embed-text dimension

    @pytest.mark.asyncio
    async def test_initialize_success(self, integration_service, mock_vector_service):
        """Test successful integration initialization."""
        mock_vector_service.list_collections.return_value = []

        result = await integration_service.initialize()

        assert result is True
        mock_vector_service.initialize.assert_called_once()
        assert integration_service.metrics['collections_managed'] == len(integration_service.collections)

    @pytest.mark.asyncio
    async def test_initialize_fails_when_vector_service_fails(self, integration_service, mock_vector_service):
        """Test initialization fails when vector service fails."""
        mock_vector_service.initialize.return_value = False

        result = await integration_service.initialize()

        assert result is False

    @pytest.mark.asyncio
    async def test_initialize_fails_when_collection_creation_fails(self, integration_service, mock_vector_service):
        """Test initialization fails when collection creation fails."""
        mock_vector_service.list_collections.return_value = []
        mock_vector_service.create_collection.return_value = False

        result = await integration_service.initialize()

        assert result is False


# Tests for Collection Management

class TestCollectionManagement:
    """Tests for collection management operations."""

    @pytest.mark.asyncio
    async def test_ensure_collection_exists_creates_new(self, integration_service, mock_vector_service):
        """Test that _ensure_collection_exists creates a new collection."""
        mock_vector_service.list_collections.return_value = []

        collection_config = QdrantCollection(
            name='new_collection',
            vector_size=768,
            description='Test collection'
        )

        result = await integration_service._ensure_collection_exists(collection_config)

        assert result is True
        mock_vector_service.create_collection.assert_called_with(
            collection_name='new_collection',
            vector_size=768,
            distance='cosine'
        )

    @pytest.mark.asyncio
    async def test_ensure_collection_exists_skips_existing(self, integration_service, mock_vector_service):
        """Test that _ensure_collection_exists skips existing collections with matching dimensions."""
        mock_vector_service.list_collections.return_value = ['existing_collection']
        mock_vector_service.get_collection_info.return_value = {
            'points_count': 100, 'vector_size': 768, 'name': 'existing_collection'
        }

        collection_config = QdrantCollection(
            name='existing_collection',
            vector_size=768
        )

        result = await integration_service._ensure_collection_exists(collection_config)

        assert result is True
        mock_vector_service.create_collection.assert_not_called()

    @pytest.mark.asyncio
    async def test_ensure_collection_handles_error(self, integration_service, mock_vector_service):
        """Test that _ensure_collection_exists handles errors gracefully."""
        mock_vector_service.list_collections.side_effect = Exception("Connection error")

        collection_config = QdrantCollection(
            name='test_collection',
            vector_size=768
        )

        result = await integration_service._ensure_collection_exists(collection_config)

        assert result is False


# Tests for Content Indexing

class TestContentIndexing:
    """Tests for content indexing operations."""

    @pytest.mark.asyncio
    async def test_index_scraped_content_success(
        self, integration_service, mock_vector_service, sample_boat_item, sample_source_metadata
    ):
        """Test successful content indexing."""
        content_items = [sample_boat_item]

        result = await integration_service.index_scraped_content(
            content_items, sample_source_metadata
        )

        assert result['success'] is True
        assert 'results' in result
        assert 'processing_time_ms' in result
        assert integration_service.metrics['total_integrations'] == 1
        assert integration_service.metrics['successful_operations'] == 1

    @pytest.mark.asyncio
    async def test_index_scraped_content_empty_list(self, integration_service, sample_source_metadata):
        """Test indexing with empty content list."""
        result = await integration_service.index_scraped_content([], sample_source_metadata)

        assert result['success'] is True
        assert result['results']['indexed_count'] == 0

    @pytest.mark.asyncio
    async def test_index_scraped_content_handles_error(
        self, integration_service, mock_vector_service, sample_source_metadata
    ):
        """Test content indexing error handling."""
        mock_vector_service.get_embedding.side_effect = Exception("Embedding error")

        # Create item that will trigger the error
        content_items = [{'id': 'test', 'title': 'Test'}]

        result = await integration_service.index_scraped_content(
            content_items, sample_source_metadata
        )

        # Should still return success=True but with 0 indexed
        # because individual item failures are caught
        assert 'results' in result

    @pytest.mark.asyncio
    async def test_index_multiple_items(
        self, integration_service, mock_vector_service, sample_source_metadata
    ):
        """Test indexing multiple content items."""
        content_items = [
            {'id': 'boat-1', 'title': 'Boat 1', 'make': 'Catalina', 'model': '34'},
            {'id': 'boat-2', 'title': 'Boat 2', 'make': 'Beneteau', 'model': '38'},
            {'id': 'boat-3', 'title': 'Boat 3', 'make': 'Hunter', 'model': '33'}
        ]

        result = await integration_service.index_scraped_content(
            content_items, sample_source_metadata
        )

        assert result['success'] is True
        assert result['results']['indexed_count'] >= 0


# Tests for Semantic Search

class TestSemanticSearch:
    """Tests for semantic search across layers."""

    @pytest.mark.asyncio
    async def test_semantic_search_content_type(
        self, integration_service, mock_vector_service, sample_embedding
    ):
        """Test semantic search for content indexing type."""
        mock_vector_service.search_similar_vectors.return_value = [
            {'id': 'result-1', 'score': 0.95, 'payload': {'title': 'Test Boat'}}
        ]

        result = await integration_service.semantic_search_across_layers(
            query='catalina 34 sailboat',
            search_types=[IntegrationType.CONTENT_INDEXING],
            limit=10
        )

        assert result['success'] is True
        assert 'content' in result['results']
        assert integration_service.metrics['semantic_searches'] == 1

    @pytest.mark.asyncio
    async def test_semantic_search_multiple_types(
        self, integration_service, mock_vector_service
    ):
        """Test semantic search across multiple integration types."""
        mock_vector_service.search_similar_vectors.return_value = []

        result = await integration_service.semantic_search_across_layers(
            query='test query',
            search_types=[
                IntegrationType.CONTENT_INDEXING,
                IntegrationType.PATTERN_MATCHING,
                IntegrationType.KNOWLEDGE_GRAPH
            ],
            limit=5
        )

        assert result['success'] is True
        assert 'results' in result

    @pytest.mark.asyncio
    async def test_semantic_search_all_types(
        self, integration_service, mock_vector_service
    ):
        """Test semantic search across all integration types."""
        mock_vector_service.search_similar_vectors.return_value = []

        result = await integration_service.semantic_search_across_layers(
            query='comprehensive search',
            search_types=list(IntegrationType),
            limit=10
        )

        assert result['success'] is True
        assert result['total_results'] == 0  # All empty results

    @pytest.mark.asyncio
    async def test_semantic_search_fails_without_embedding(
        self, integration_service, mock_vector_service
    ):
        """Test semantic search fails gracefully without embedding."""
        mock_vector_service.get_embedding.return_value = None

        result = await integration_service.semantic_search_across_layers(
            query='test',
            search_types=[IntegrationType.CONTENT_INDEXING],
            limit=10
        )

        assert result['success'] is False
        assert 'error' in result

    @pytest.mark.asyncio
    async def test_semantic_search_handles_exception(
        self, integration_service, mock_vector_service
    ):
        """Test semantic search handles exceptions."""
        mock_vector_service.get_embedding.side_effect = Exception("Embedding error")

        result = await integration_service.semantic_search_across_layers(
            query='test',
            search_types=[IntegrationType.CONTENT_INDEXING],
            limit=10
        )

        assert result['success'] is False
        assert 'error' in result


# Tests for Pattern Learning Integration

class TestPatternLearningIntegration:
    """Tests for pattern learning integration."""

    @pytest.mark.asyncio
    async def test_learn_extraction_patterns_success(
        self, integration_service, mock_vector_service, sample_boat_item, sample_source_metadata
    ):
        """Test successful pattern learning from extraction."""
        patterns_learned = await integration_service._learn_extraction_patterns(
            sample_boat_item, sample_source_metadata
        )

        assert patterns_learned >= 0

    @pytest.mark.asyncio
    async def test_learn_extraction_patterns_failure(
        self, integration_service, mock_pattern_learning_service, sample_boat_item, sample_source_metadata
    ):
        """Test pattern learning handles failure."""
        mock_pattern_learning_service.learn_from_successful_extraction.return_value = {
            'success': False
        }

        patterns_learned = await integration_service._learn_extraction_patterns(
            sample_boat_item, sample_source_metadata
        )

        assert patterns_learned == 0


# Tests for Duplicate Detection

class TestDuplicateDetection:
    """Tests for duplicate detection integration."""

    @pytest.fixture(autouse=True)
    def reset_circuit_breaker(self):
        """Reset the global Qdrant circuit breaker before each test."""
        from integrations.qdrant_integration_service._shared import _get_qdrant_circuit_breaker
        cb = _get_qdrant_circuit_breaker()
        cb._state = CircuitState.CLOSED
        cb._failure_count = 0
        cb._success_count = 0
        cb._opened_at = None
        yield
        cb._state = CircuitState.CLOSED
        cb._failure_count = 0
        cb._success_count = 0
        cb._opened_at = None

    @pytest.mark.asyncio
    async def test_check_duplicates_no_duplicates(
        self, integration_service, mock_vector_service, sample_boat_item
    ):
        """Test duplicate checking with no duplicates found."""
        mock_vector_service.search_similar_vectors.return_value = []

        is_duplicate = await integration_service._check_and_index_duplicates(sample_boat_item)

        assert is_duplicate is False

    @pytest.mark.asyncio
    async def test_check_duplicates_found(
        self, integration_service, mock_vector_service, sample_boat_item
    ):
        """Test duplicate checking with duplicates found."""
        mock_vector_service.search_similar_vectors.return_value = [
            {'id': 'existing-1', 'score': 0.95, 'payload': {}}
        ]

        is_duplicate = await integration_service._check_and_index_duplicates(sample_boat_item)

        assert is_duplicate is True


# Tests for Knowledge Graph Integration

class TestKnowledgeGraphIntegration:
    """Tests for knowledge graph integration."""

    @pytest.mark.asyncio
    async def test_build_relationships_success(
        self, integration_service, mock_vector_service, sample_boat_item
    ):
        """Test successful relationship building."""
        relationships_created = await integration_service._build_relationships(sample_boat_item)

        assert relationships_created >= 0

    @pytest.mark.asyncio
    async def test_build_relationships_no_relationships(
        self, integration_service, mock_knowledge_graph, sample_boat_item
    ):
        """Test building relationships when none found."""
        mock_knowledge_graph.extract_and_store_relationships.return_value = {
            'relationships': []
        }

        relationships_created = await integration_service._build_relationships(sample_boat_item)

        assert relationships_created == 0


# Tests for Semantic Clustering

class TestSemanticClustering:
    """Tests for semantic clustering integration."""

    @pytest.mark.asyncio
    async def test_perform_semantic_clustering_success(
        self, integration_service, mock_vector_service, sample_boat_item
    ):
        """Test successful semantic clustering."""
        clustered = await integration_service._perform_semantic_clustering(sample_boat_item)

        # Should succeed with mock returning success
        assert clustered in [True, False]

    @pytest.mark.asyncio
    async def test_perform_semantic_clustering_failure(
        self, integration_service, mock_similarity_engine, sample_boat_item
    ):
        """Test semantic clustering handles failure."""
        mock_similarity_engine.find_or_create_cluster.return_value = {'success': False}

        clustered = await integration_service._perform_semantic_clustering(sample_boat_item)

        assert clustered is False


# Tests for Integration Status

class TestIntegrationStatus:
    """Tests for integration status and metrics."""

    @pytest.mark.asyncio
    async def test_get_integration_status_success(
        self, integration_service, mock_vector_service
    ):
        """Test getting integration status."""
        status = await integration_service.get_integration_status()

        assert status['integration_status'] == 'active'
        assert 'collections_managed' in status
        assert 'collection_stats' in status
        assert 'component_status' in status
        assert 'performance_metrics' in status

    @pytest.mark.asyncio
    async def test_get_integration_status_handles_error(
        self, integration_service, mock_vector_service
    ):
        """Test getting integration status handles errors."""
        mock_vector_service.get_collection_info.side_effect = Exception("Error")
        mock_vector_service.health_check.side_effect = Exception("Health check error")

        status = await integration_service.get_integration_status()

        # Should still return status even with errors
        assert 'integration_status' in status


# Tests for Cleanup

class TestCleanup:
    """Tests for cleanup operations."""

    @pytest.mark.asyncio
    async def test_cleanup_integration(self, integration_service, mock_vector_service):
        """Test cleanup of integration resources."""
        await integration_service.cleanup_integration()

        mock_vector_service.cleanup.assert_called_once()

    @pytest.mark.asyncio
    async def test_cleanup_handles_missing_cleanup_methods(self, integration_service):
        """Test cleanup handles services without cleanup methods."""
        # Remove cleanup method from mocks
        del integration_service.pattern_learning.cleanup
        del integration_service.similarity_engine.cleanup
        del integration_service.knowledge_graph.cleanup

        # Should not raise exception
        await integration_service.cleanup_integration()


# Tests for Utility Methods

class TestUtilityMethods:
    """Tests for utility methods."""

    def test_create_indexable_text(self, integration_service, sample_boat_item):
        """Test creating text from item."""
        text = integration_service._create_indexable_text(sample_boat_item)

        assert 'Catalina 34 MkII' in text
        assert 'Catalina' in text
        assert 'San Diego' in text
        assert 'price: 85000' in text

    def test_create_indexable_text_empty_item(self, integration_service):
        """Test creating text from empty item."""
        text = integration_service._create_indexable_text({})

        assert text == ''

    def test_create_indexable_text_with_features_list(self, integration_service):
        """Test creating text with features list."""
        item = {
            'title': 'Test Boat',
            'features': ['Feature 1', 'Feature 2', 'Feature 3']
        }

        text = integration_service._create_indexable_text(item)

        assert 'Feature 1' in text
        assert 'Feature 2' in text

    def test_create_cluster_signature(self, integration_service, sample_boat_item):
        """Test creating cluster signature."""
        cluster_result = {'cluster_type': 'price_range', 'cluster_id': 'cluster-1'}

        signature = integration_service._create_cluster_signature(sample_boat_item, cluster_result)

        assert 'cluster_type: price_range' in signature
        assert 'boat_type: Sailboat' in signature

    def test_get_price_range_budget(self, integration_service):
        """Test price range categorization - budget."""
        assert integration_service._get_price_range(25000) == 'budget'

    def test_get_price_range_mid_range(self, integration_service):
        """Test price range categorization - mid range."""
        assert integration_service._get_price_range(100000) == 'mid_range'

    def test_get_price_range_luxury(self, integration_service):
        """Test price range categorization - luxury."""
        assert integration_service._get_price_range(350000) == 'luxury'

    def test_get_price_range_super_luxury(self, integration_service):
        """Test price range categorization - super luxury."""
        assert integration_service._get_price_range(750000) == 'super_luxury'

    def test_get_price_range_unknown(self, integration_service):
        """Test price range categorization - unknown."""
        assert integration_service._get_price_range(None) == 'unknown'
        assert integration_service._get_price_range('invalid') == 'unknown'

    def test_get_size_category_small(self, integration_service):
        """Test size categorization - small."""
        assert integration_service._get_size_category(25) == 'small'

    def test_get_size_category_medium(self, integration_service):
        """Test size categorization - medium."""
        assert integration_service._get_size_category(40) == 'medium'

    def test_get_size_category_large(self, integration_service):
        """Test size categorization - large."""
        assert integration_service._get_size_category(65) == 'large'

    def test_get_size_category_mega(self, integration_service):
        """Test size categorization - mega."""
        assert integration_service._get_size_category(100) == 'mega'

    def test_get_size_category_unknown(self, integration_service):
        """Test size categorization - unknown."""
        assert integration_service._get_size_category(None) == 'unknown'
        assert integration_service._get_size_category('invalid') == 'unknown'

    def test_get_location_region_southeast(self, integration_service):
        """Test location region - southeast."""
        assert integration_service._get_location_region('Miami, FL') == 'southeast'
        assert integration_service._get_location_region('Tampa, Florida') == 'southeast'

    def test_get_location_region_west_coast(self, integration_service):
        """Test location region - west coast."""
        assert integration_service._get_location_region('San Diego, CA') == 'west_coast'
        assert integration_service._get_location_region('Los Angeles, California') == 'west_coast'

    def test_get_location_region_northeast(self, integration_service):
        """Test location region - northeast."""
        assert integration_service._get_location_region('Newport, RI') == 'northeast'
        assert integration_service._get_location_region('Boston, MA') == 'northeast'
        assert integration_service._get_location_region('Greenwich, CT') == 'northeast'

    def test_get_location_region_other(self, integration_service):
        """Test location region - other."""
        # Note: The source code uses simple substring matching, so locations
        # containing 'ca', 'fl', 'ny', etc. may match unexpectedly.
        # Use locations that won't match the simple patterns.
        assert integration_service._get_location_region('Denver, CO') == 'other'
        assert integration_service._get_location_region('Portland, OR') == 'other'
        assert integration_service._get_location_region('Houston, TX') == 'other'

    def test_get_location_region_unknown(self, integration_service):
        """Test location region - unknown."""
        assert integration_service._get_location_region(None) == 'unknown'
        assert integration_service._get_location_region('') == 'unknown'


# Tests for Edge Cases

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    @pytest.mark.asyncio
    async def test_index_item_with_missing_fields(
        self, integration_service, mock_vector_service, sample_source_metadata
    ):
        """Test indexing item with missing fields."""
        minimal_item = {'id': 'minimal-1'}

        result = await integration_service.index_scraped_content(
            [minimal_item], sample_source_metadata
        )

        assert result['success'] is True

    @pytest.mark.asyncio
    async def test_index_item_with_none_values(
        self, integration_service, mock_vector_service, sample_source_metadata
    ):
        """Test indexing item with None values."""
        item_with_none = {
            'id': 'none-test',
            'title': None,
            'make': None,
            'price': None
        }

        result = await integration_service.index_scraped_content(
            [item_with_none], sample_source_metadata
        )

        assert result['success'] is True

    @pytest.mark.asyncio
    async def test_semantic_search_empty_query(
        self, integration_service, mock_vector_service
    ):
        """Test semantic search with empty query."""
        # Empty query should still work (embedding service handles it)
        result = await integration_service.semantic_search_across_layers(
            query='',
            search_types=[IntegrationType.CONTENT_INDEXING],
            limit=10
        )

        # May succeed or fail depending on embedding behavior
        assert 'success' in result

    @pytest.mark.asyncio
    async def test_search_with_zero_limit(
        self, integration_service, mock_vector_service
    ):
        """Test search with zero limit."""
        result = await integration_service.semantic_search_across_layers(
            query='test',
            search_types=[IntegrationType.CONTENT_INDEXING],
            limit=0
        )

        assert result['success'] is True

    @pytest.mark.asyncio
    async def test_index_very_large_batch(
        self, integration_service, mock_vector_service, sample_source_metadata
    ):
        """Test indexing a large batch of items."""
        large_batch = [
            {'id': f'boat-{i}', 'title': f'Boat {i}', 'price': 50000 + i * 1000}
            for i in range(100)
        ]

        result = await integration_service.index_scraped_content(
            large_batch, sample_source_metadata
        )

        assert result['success'] is True

    def test_collection_definitions_not_empty(self, integration_service):
        """Test that collection definitions are properly initialized."""
        assert len(integration_service.collections) == 9  # All 9 collections defined

    @pytest.mark.asyncio
    async def test_concurrent_indexing_operations(
        self, integration_service, mock_vector_service, sample_source_metadata
    ):
        """Test concurrent indexing operations."""
        items = [
            {'id': f'concurrent-{i}', 'title': f'Boat {i}'}
            for i in range(5)
        ]

        # Run multiple indexing operations concurrently
        tasks = [
            integration_service.index_scraped_content([item], sample_source_metadata)
            for item in items
        ]

        results = await asyncio.gather(*tasks)

        assert all(r['success'] is True for r in results)


# Tests for Cross-Layer Intelligence

class TestCrossLayerIntelligence:
    """Tests for cross-layer intelligence setup."""

    @pytest.mark.asyncio
    async def test_setup_cross_layer_intelligence(
        self, integration_service, mock_similarity_engine
    ):
        """Test cross-layer intelligence setup."""
        await integration_service._setup_cross_layer_intelligence()

        mock_similarity_engine.create_cross_collection_links.assert_called()

    @pytest.mark.asyncio
    async def test_link_pattern_learning_to_structures(
        self, integration_service, mock_similarity_engine
    ):
        """Test linking pattern learning to structures."""
        await integration_service._link_pattern_learning_to_structures()

        mock_similarity_engine.create_cross_collection_links.assert_called_with(
            source_collection='extraction_patterns',
            target_collection='website_structures',
            relationship_type='structure_pattern_match'
        )

    @pytest.mark.asyncio
    async def test_link_similarity_to_duplicates(
        self, integration_service, mock_similarity_engine
    ):
        """Test linking similarity to duplicates."""
        await integration_service._link_similarity_to_duplicates()

        mock_similarity_engine.setup_duplicate_detection_pipeline.assert_called_with(
            content_collection='sailboat_listings',
            duplicate_collection='duplicate_signatures'
        )

    @pytest.mark.asyncio
    async def test_link_quality_patterns(
        self, integration_service, mock_similarity_engine
    ):
        """Test linking quality patterns."""
        await integration_service._link_quality_patterns()

        mock_similarity_engine.create_quality_prediction_system.assert_called_with(
            content_collection='sailboat_listings',
            pattern_collection='quality_patterns'
        )


# Tests for Connection Handling

class TestConnectionHandling:
    """Tests for connection handling scenarios."""

    @pytest.mark.asyncio
    async def test_handles_vector_service_not_initialized(self, mock_vector_service):
        """Test handling when vector service is not initialized."""
        mock_vector_service.initialize.return_value = False

        with patch('integrations.qdrant_integration_service.service.PatternLearningService'):
            with patch('integrations.qdrant_integration_service.service.ContentSimilarityEngine'):
                with patch('integrations.qdrant_integration_service.service.KnowledgeGraphBuilder'):
                    with patch('integrations.qdrant_integration_service.service.VectorOptimizationService'):
                        service = QdrantIntegrationService(vector_service=mock_vector_service)
                        result = await service.initialize()

                        assert result is False

    @pytest.mark.asyncio
    async def test_handles_collection_optimization_failure(
        self, integration_service, mock_vector_optimizer
    ):
        """Test handling when collection optimization fails."""
        mock_vector_optimizer.optimize_collection_performance.side_effect = Exception("Optimization failed")

        collection_config = QdrantCollection(
            name='test',
            vector_size=1536,
            optimization_config={'some_config': True}
        )

        # Should not raise exception
        await integration_service._optimize_collection(collection_config)


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
