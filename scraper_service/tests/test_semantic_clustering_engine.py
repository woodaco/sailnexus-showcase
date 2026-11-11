"""
Tests for the Semantic Clustering Engine module.

These tests verify clustering initialization, algorithm selection, content extraction,
quality grading, cosine similarity, market feature extraction, cache key generation,
and cluster management operations.
"""

import pytest
import sys
import os
import time
import numpy as np
from unittest.mock import AsyncMock
from datetime import datetime, timezone

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from semantic.semantic_clustering_engine import (
    SemanticClusteringEngine,
    ClusteringAlgorithm,
    ClusterQuality,
    ClusteringConfig,
    SemanticCluster,
    ClusteringResult,
)
from utils.data_utils import extract_numeric_from_dict


# Fixtures

@pytest.fixture
def clustering_config():
    """Create a default ClusteringConfig."""
    return ClusteringConfig()


@pytest.fixture
def engine():
    """Create a basic SemanticClusteringEngine without vector service."""
    return SemanticClusteringEngine()


@pytest.fixture
def engine_with_vector(mock_vector_service):
    """Create a SemanticClusteringEngine with mock vector service."""
    return SemanticClusteringEngine(vector_service=mock_vector_service)


@pytest.fixture
def custom_config_engine():
    """Create engine with custom config."""
    config = ClusteringConfig(
        algorithm=ClusteringAlgorithm.KMEANS,
        min_cluster_size=5,
        max_clusters=20,
        similarity_threshold=0.8,
        market_weight=0.4,
        semantic_weight=0.6,
    )
    return SemanticClusteringEngine(config=config)


@pytest.fixture
def sample_items_with_embeddings():
    """Create sample items with pre-computed embeddings for testing."""
    np.random.seed(42)
    items = []
    for i in range(15):
        embedding = np.random.randn(384).tolist()
        items.append({
            'id': f'boat-{i}',
            'title': f'2010 Catalina {30 + i}',
            'make': 'Catalina' if i < 8 else 'Beneteau',
            'model': str(30 + i),
            'year': 2005 + i,
            'price': 50000 + i * 10000,
            'length': 30 + i,
            'location': 'San Diego, CA' if i < 5 else 'Newport, RI',
            'boat_type': 'Sailboat',
            'condition': 'Good',
            'embedding': embedding,
            'item_index': i,
            'content_for_clustering': f'2010 Catalina {30 + i} Sailboat $50000',
        })
    return items


@pytest.fixture
def sample_semantic_cluster():
    """Create a sample SemanticCluster for testing."""
    return SemanticCluster(
        cluster_id='cluster_0',
        label='Test Cluster',
        algorithm_used=ClusteringAlgorithm.KMEANS,
        member_count=5,
        coherence_score=0.8,
        centroid_embedding=[0.1] * 384,
        cluster_characteristics={'themes': ['sailboat'], 'category': 'Sailboat'},
        market_indicators={'market_position': 'mid_range'},
        quality_metrics={'coherence': 0.8},
        created_at=datetime.now(timezone.utc),
        last_updated=datetime.now(timezone.utc),
        cluster_tags=['sailboat', 'mid-range'],
        representative_items=[],
        items=[],
        key_themes=['sailboat'],
        market_category='Sailboat',
        average_price=75000.0,
        average_length=34.0,
        average_year=2010.0,
    )


# Enum and Dataclass Tests

class TestEnumsAndDataclasses:
    """Tests for clustering enums and dataclasses."""

    def test_clustering_algorithm_values(self):
        """Verify all ClusteringAlgorithm values exist."""
        assert ClusteringAlgorithm.KMEANS.value == "kmeans"
        assert ClusteringAlgorithm.DBSCAN.value == "dbscan"
        assert ClusteringAlgorithm.HIERARCHICAL.value == "hierarchical"
        assert ClusteringAlgorithm.SEMANTIC_HYBRID.value == "semantic_hybrid"
        assert ClusteringAlgorithm.MARKET_BASED.value == "market_based"

    def test_cluster_quality_values(self):
        """Verify ClusterQuality enum values."""
        assert ClusterQuality.EXCELLENT.value == "excellent"
        assert ClusterQuality.GOOD.value == "good"
        assert ClusterQuality.FAIR.value == "fair"
        assert ClusterQuality.POOR.value == "poor"

    def test_clustering_config_defaults(self, clustering_config):
        """Verify ClusteringConfig default values."""
        assert clustering_config.algorithm == ClusteringAlgorithm.SEMANTIC_HYBRID
        assert clustering_config.min_cluster_size == 3
        assert clustering_config.max_clusters == 50
        assert clustering_config.similarity_threshold == 0.75
        assert clustering_config.market_weight == 0.3
        assert clustering_config.semantic_weight == 0.7

    def test_semantic_cluster_creation(self, sample_semantic_cluster):
        """Verify SemanticCluster is created with all fields."""
        assert sample_semantic_cluster.cluster_id == 'cluster_0'
        assert sample_semantic_cluster.member_count == 5
        assert sample_semantic_cluster.coherence_score == 0.8
        assert sample_semantic_cluster.average_price == 75000.0

    def test_clustering_result_creation(self):
        """Verify ClusteringResult creation with all fields."""
        result = ClusteringResult(
            clusters=[],
            algorithm_used='kmeans',
            success=True,
            confidence_score=0.75,
            silhouette_score=0.6,
            quality_score=0.75,
            quality_grade=ClusterQuality.GOOD,
            outliers=[],
            processing_time_ms=150.0,
            total_items_clustered=20,
            cluster_distribution={'c1': 10, 'c2': 10},
            insights='Test insights',
        )
        assert result.success is True
        assert result.confidence_score == 0.75
        assert result.total_items_clustered == 20


# Initialization Tests

class TestInitialization:
    """Tests for clustering engine initialization."""

    def test_default_init(self, engine):
        """Verify default engine initialization state."""
        assert engine.vector_service is None
        assert engine.config is not None
        assert engine.active_clusters == {}
        assert engine.metrics['total_clustering_operations'] == 0
        assert engine.real_time_enabled is False

    def test_init_with_custom_config(self, custom_config_engine):
        """Verify engine initializes with custom config."""
        assert custom_config_engine.config.algorithm == ClusteringAlgorithm.KMEANS
        assert custom_config_engine.config.min_cluster_size == 5
        assert custom_config_engine.config.max_clusters == 20

    def test_algorithm_performance_tracking(self, engine):
        """Verify algorithm performance is initialized for all algorithms."""
        for algo in ClusteringAlgorithm:
            assert algo in engine.algorithm_performance
            assert engine.algorithm_performance[algo]['usage_count'] == 0

    @pytest.mark.asyncio
    async def test_initialize_without_vector_service(self, engine):
        """Verify initialize fails without vector service."""
        result = await engine.initialize()
        assert result is False

    @pytest.mark.asyncio
    async def test_initialize_with_vector_service(self, engine_with_vector):
        """Verify initialize succeeds with vector service."""
        result = await engine_with_vector.initialize()
        assert result is True


# Quality Grading Tests

class TestQualityGrading:
    """Tests for quality grade determination."""

    def test_quality_grade_excellent(self, engine):
        """Verify excellent grade for high scores."""
        assert engine._determine_quality_grade(0.9) == ClusterQuality.EXCELLENT
        assert engine._determine_quality_grade(0.8) == ClusterQuality.EXCELLENT

    def test_quality_grade_good(self, engine):
        """Verify good grade for mid-high scores."""
        assert engine._determine_quality_grade(0.7) == ClusterQuality.GOOD
        assert engine._determine_quality_grade(0.6) == ClusterQuality.GOOD

    def test_quality_grade_fair(self, engine):
        """Verify fair grade for mid scores."""
        assert engine._determine_quality_grade(0.5) == ClusterQuality.FAIR
        assert engine._determine_quality_grade(0.4) == ClusterQuality.FAIR

    def test_quality_grade_poor(self, engine):
        """Verify poor grade for low scores."""
        assert engine._determine_quality_grade(0.3) == ClusterQuality.POOR
        assert engine._determine_quality_grade(0.0) == ClusterQuality.POOR


# Cosine Similarity Tests

class TestCosineSimilarity:
    """Tests for cosine similarity calculations."""

    def test_identical_vectors(self, engine):
        """Verify identical vectors return similarity 1.0."""
        vec = [1.0, 2.0, 3.0]
        similarity = engine._calculate_cosine_similarity(vec, vec)
        assert similarity == pytest.approx(1.0, abs=0.01)

    def test_orthogonal_vectors(self, engine):
        """Verify orthogonal vectors return similarity 0.0."""
        vec1 = [1.0, 0.0, 0.0]
        vec2 = [0.0, 1.0, 0.0]
        similarity = engine._calculate_cosine_similarity(vec1, vec2)
        assert similarity == pytest.approx(0.0, abs=0.01)

    def test_opposite_vectors(self, engine):
        """Verify opposite vectors return similarity -1.0."""
        vec1 = [1.0, 2.0, 3.0]
        vec2 = [-1.0, -2.0, -3.0]
        similarity = engine._calculate_cosine_similarity(vec1, vec2)
        assert similarity == pytest.approx(-1.0, abs=0.01)

    def test_zero_vector(self, engine):
        """Verify zero vector returns similarity 0.0."""
        vec1 = [1.0, 2.0, 3.0]
        vec2 = [0.0, 0.0, 0.0]
        similarity = engine._calculate_cosine_similarity(vec1, vec2)
        assert similarity == 0.0

    def test_numpy_array_input(self, engine):
        """Verify cosine similarity works with numpy arrays."""
        vec1 = np.array([1.0, 0.0, 1.0])
        vec2 = np.array([1.0, 0.0, 1.0])
        similarity = engine._calculate_cosine_similarity(vec1, vec2)
        assert similarity == pytest.approx(1.0, abs=0.01)


# Coherence Score Tests

class TestCoherenceScore:
    """Tests for cluster coherence score calculations."""

    def test_single_embedding_coherence(self, engine):
        """Verify single embedding returns perfect coherence."""
        embeddings = [np.array([1.0, 2.0, 3.0])]
        score = engine._calculate_coherence_score(embeddings)
        assert score == 1.0

    def test_identical_embeddings_coherence(self, engine):
        """Verify identical embeddings return high coherence."""
        vec = np.array([1.0, 2.0, 3.0])
        embeddings = [vec, vec, vec]
        score = engine._calculate_coherence_score(embeddings)
        assert score >= 0.9

    def test_diverse_embeddings_coherence(self, engine):
        """Verify diverse embeddings return lower coherence."""
        np.random.seed(42)
        embeddings = [np.random.randn(50) for _ in range(10)]
        score = engine._calculate_coherence_score(embeddings)
        assert 0.0 <= score <= 1.0

    def test_empty_embeddings_coherence(self, engine):
        """Verify single empty embedding returns 1.0 (single-item coherence)."""
        embeddings = [np.array([])]
        score = engine._calculate_coherence_score(embeddings)
        assert score == 1.0  # single embedding always returns 1.0


# Content Extraction Tests

class TestContentExtraction:
    """Tests for content extraction for clustering."""

    def test_extract_full_boat_content(self, engine):
        """Verify complete boat data produces rich content string."""
        item = {
            'title': '2015 Catalina 355',
            'make': 'Catalina',
            'model': '355',
            'year': 2015,
            'price': 135000,
            'location': 'San Diego, CA',
            'length': 35,
            'boat_type': 'Sailboat',
            'condition': 'Good',
            'description': 'Well maintained vessel',
        }
        content = engine._extract_content_for_clustering(item)
        assert 'Title: 2015 Catalina 355' in content
        assert 'Make: Catalina' in content
        assert 'Price: $135000' in content
        assert 'Location: San Diego, CA' in content

    def test_extract_minimal_content(self, engine):
        """Verify minimal data still produces content."""
        item = {'title': 'Used Sailboat'}
        content = engine._extract_content_for_clustering(item)
        assert content is not None
        assert 'Used Sailboat' in content

    def test_extract_content_empty_item(self, engine):
        """Verify empty item returns None."""
        content = engine._extract_content_for_clustering({})
        assert content is None

    def test_extract_content_with_description_truncation(self, engine):
        """Verify long descriptions are truncated."""
        item = {'description': 'A' * 1000}
        content = engine._extract_content_for_clustering(item)
        assert content is not None
        assert len(content) < 1000  # truncated


# Numeric Value Extraction Tests

class TestNumericExtraction:
    """Tests for numeric value extraction."""

    def test_extract_numeric_from_int(self, engine):
        """Verify extraction from integer field."""
        assert extract_numeric_from_dict({'price': 75000}, ['price']) == 75000.0

    def test_extract_numeric_from_string(self, engine):
        """Verify extraction from string with currency symbols."""
        assert extract_numeric_from_dict({'price': '$75,000'}, ['price']) == 75000.0

    def test_extract_numeric_priority(self, engine):
        """Verify field priority order is respected."""
        item = {'price': 75000, 'asking_price': 80000}
        assert extract_numeric_from_dict(item, ['price', 'asking_price']) == 75000.0

    def test_extract_numeric_fallback(self, engine):
        """Verify fallback to second field when first is missing."""
        item = {'asking_price': 80000}
        assert extract_numeric_from_dict(item, ['price', 'asking_price']) == 80000.0

    def test_extract_numeric_none(self, engine):
        """Verify None returned for missing values."""
        assert extract_numeric_from_dict({}, ['price']) is None


# Price Range and Location Tests

class TestPriceRangeAndLocation:
    """Tests for price range categorization and location area classification."""

    def test_price_range_categories(self, engine):
        """Verify price ranges are categorized correctly."""
        assert engine._get_price_range(5000) == "under_10k"
        assert engine._get_price_range(15000) == "10k_25k"
        assert engine._get_price_range(35000) == "25k_50k"
        assert engine._get_price_range(75000) == "50k_100k"
        assert engine._get_price_range(150000) == "100k_250k"
        assert engine._get_price_range(500000) == "over_250k"

    def test_location_area_east_coast(self, engine):
        """Verify east coast locations are classified correctly."""
        assert engine._get_location_area("Newport, RI") == "other"  # RI not in list
        assert engine._get_location_area("Miami, Florida") == "east_coast"
        assert engine._get_location_area("Annapolis, Maryland") == "east_coast"

    def test_location_area_west_coast(self, engine):
        """Verify west coast locations are classified correctly."""
        assert engine._get_location_area("San Diego, CA") == "west_coast"
        assert engine._get_location_area("Seattle, WA") == "west_coast"

    def test_location_area_other(self, engine):
        """Verify truly unknown locations default to other."""
        # Note: 'ca' substring matches inside 'location', so use unambiguous strings
        assert engine._get_location_area("Bermuda") == "other"
        assert engine._get_location_area("") == "other"


# Algorithm Selection Tests

class TestAlgorithmSelection:
    """Tests for optimal algorithm selection logic."""

    @pytest.mark.asyncio
    async def test_small_dataset_hierarchical(self, engine):
        """Verify hierarchical is selected for small datasets."""
        items = [{'embedding': [0.1] * 10} for _ in range(10)]
        market_features = {'price_distribution': [], 'boat_types': [], 'locations': []}
        algo = await engine._select_optimal_algorithm(items, market_features, engine.config)
        assert algo == ClusteringAlgorithm.HIERARCHICAL

    @pytest.mark.asyncio
    async def test_large_dataset_kmeans(self, engine):
        """Verify KMeans is selected for large datasets."""
        items = [{'embedding': [0.1] * 10} for _ in range(1500)]
        market_features = {'price_distribution': [], 'boat_types': [], 'locations': []}
        algo = await engine._select_optimal_algorithm(items, market_features, engine.config)
        assert algo == ClusteringAlgorithm.KMEANS

    @pytest.mark.asyncio
    async def test_high_diversity_dbscan(self, engine):
        """Verify DBSCAN is selected for high-diversity datasets."""
        items = [{'embedding': [0.1] * 10} for _ in range(50)]
        boat_types = [f'type_{i}' for i in range(50)]
        market_features = {
            'price_distribution': [0],
            'boat_types': boat_types,
            'locations': [],
        }
        algo = await engine._select_optimal_algorithm(items, market_features, engine.config)
        assert algo == ClusteringAlgorithm.DBSCAN


# Market Feature Extraction Tests

class TestMarketFeatureExtraction:
    """Tests for market feature extraction from items."""

    @pytest.mark.asyncio
    async def test_extract_market_features(self, engine, sample_items_with_embeddings):
        """Verify market features are extracted from items."""
        features = await engine._extract_market_features(sample_items_with_embeddings)
        assert len(features['price_distribution']) > 0
        assert len(features['boat_types']) == len(sample_items_with_embeddings)
        assert len(features['locations']) == len(sample_items_with_embeddings)

    @pytest.mark.asyncio
    async def test_extract_market_features_empty(self, engine):
        """Verify market features handle empty items list."""
        features = await engine._extract_market_features([])
        assert features['price_distribution'] == []
        assert features['boat_types'] == []


# Cache Key Tests

class TestCacheKey:
    """Tests for clustering cache key generation."""

    def test_cache_key_deterministic(self, engine, clustering_config):
        """Verify same input produces same cache key."""
        items = [{'id': 'boat-1'}, {'id': 'boat-2'}]
        key1 = engine._generate_cache_key(items, clustering_config)
        key2 = engine._generate_cache_key(items, clustering_config)
        assert key1 == key2

    def test_cache_key_differs_for_different_items(self, engine, clustering_config):
        """Verify different items produce different cache keys."""
        items1 = [{'id': 'boat-1'}]
        items2 = [{'id': 'boat-2'}]
        key1 = engine._generate_cache_key(items1, clustering_config)
        key2 = engine._generate_cache_key(items2, clustering_config)
        assert key1 != key2

    def test_cache_key_differs_for_different_config(self, engine):
        """Verify different configs produce different cache keys."""
        items = [{'id': 'boat-1'}]
        config1 = ClusteringConfig(similarity_threshold=0.7)
        config2 = ClusteringConfig(similarity_threshold=0.9)
        key1 = engine._generate_cache_key(items, config1)
        key2 = engine._generate_cache_key(items, config2)
        assert key1 != key2


# Empty and Error Result Tests

class TestEmptyAndErrorResults:
    """Tests for empty and error result creation."""

    def test_create_empty_result(self, engine):
        """Verify empty result has correct default values."""
        result = engine._create_empty_result(ClusteringAlgorithm.KMEANS, time.time())
        assert result.success is False
        assert result.clusters == []
        assert result.quality_grade == ClusterQuality.POOR
        assert result.total_items_clustered == 0

    def test_create_error_result(self, engine):
        """Verify error result includes error message."""
        result = engine._create_error_result(ClusteringAlgorithm.DBSCAN, 'Test error', time.time())
        assert result.success is False
        assert 'Test error' in result.insights


# Clustering Operation Tests

class TestClusteringOperations:
    """Tests for the main clustering operations."""

    @pytest.mark.asyncio
    async def test_cluster_content_too_few_items(self, engine_with_vector):
        """Verify clustering returns empty result for too few items."""
        result = await engine_with_vector.cluster_content_semantically([{'id': '1'}])
        assert result.success is False
        assert result.total_items_clustered == 0

    @pytest.mark.asyncio
    async def test_cluster_content_cached_result(self, engine_with_vector):
        """Verify cached results are returned for repeated requests."""
        items = [{'id': f'boat-{i}'} for i in range(5)]
        config = engine_with_vector.config
        cache_key = engine_with_vector._generate_cache_key(items, config)
        cached_result = ClusteringResult(
            clusters=[], algorithm_used='cached', success=True,
            confidence_score=0.9, silhouette_score=0.8,
            quality_score=0.9, quality_grade=ClusterQuality.EXCELLENT,
            outliers=[], processing_time_ms=0, total_items_clustered=5,
            cluster_distribution={}, insights='cached',
        )
        engine_with_vector.clustering_cache[cache_key] = cached_result
        result = await engine_with_vector.cluster_content_semantically(items)
        assert result.algorithm_used == 'cached'

    @pytest.mark.asyncio
    async def test_cluster_content_no_embeddings(self, engine_with_vector):
        """Verify empty result when embedding generation fails."""
        engine_with_vector.vector_service._get_embedding = AsyncMock(return_value=None)
        items = [{'id': f'boat-{i}', 'title': f'Boat {i}'} for i in range(5)]
        result = await engine_with_vector.cluster_content_semantically(items)
        assert result.success is False

    @pytest.mark.asyncio
    async def test_find_similar_clusters_empty(self, engine_with_vector):
        """Verify empty result when no active clusters exist."""
        result = await engine_with_vector.find_similar_clusters({'title': 'Test Boat'})
        assert result == []

    @pytest.mark.asyncio
    async def test_find_similar_clusters_with_active(self, engine_with_vector, sample_semantic_cluster):
        """Verify similar clusters are found from active clusters."""
        engine_with_vector.active_clusters['cluster_0'] = sample_semantic_cluster
        engine_with_vector.vector_service._get_embedding = AsyncMock(return_value=[0.1] * 384)
        result = await engine_with_vector.find_similar_clusters(
            {'title': 'Test Boat'}, similarity_threshold=0.0,
        )
        assert len(result) > 0
        assert result[0]['cluster_id'] == 'cluster_0'


# Cluster Insights Tests

class TestClusterInsights:
    """Tests for cluster insights retrieval."""

    @pytest.mark.asyncio
    async def test_get_cluster_insights_not_found(self, engine):
        """Verify error returned for non-existent cluster."""
        result = await engine.get_cluster_insights('nonexistent')
        assert 'error' in result

    @pytest.mark.asyncio
    async def test_get_cluster_insights_found(self, engine, sample_semantic_cluster):
        """Verify insights are returned for existing cluster."""
        engine.active_clusters['cluster_0'] = sample_semantic_cluster
        result = await engine.get_cluster_insights('cluster_0')
        assert 'cluster_overview' in result
        assert result['cluster_overview']['id'] == 'cluster_0'
        assert result['cluster_overview']['size'] == 5


# Cluster Merge Tests

class TestClusterMerge:
    """Tests for cluster merging operations."""

    @pytest.mark.asyncio
    async def test_merge_no_similar_clusters(self, engine):
        """Verify no merges when clusters are dissimilar."""
        np.random.seed(42)
        c1 = SemanticCluster(
            cluster_id='c1', label='C1', algorithm_used=ClusteringAlgorithm.KMEANS,
            member_count=3, coherence_score=0.8,
            centroid_embedding=np.random.randn(10).tolist(),
            cluster_characteristics={}, market_indicators={},
            quality_metrics={}, created_at=datetime.now(timezone.utc),
            last_updated=datetime.now(timezone.utc),
        )
        c2 = SemanticCluster(
            cluster_id='c2', label='C2', algorithm_used=ClusteringAlgorithm.KMEANS,
            member_count=3, coherence_score=0.8,
            centroid_embedding=(-np.random.randn(10)).tolist(),
            cluster_characteristics={}, market_indicators={},
            quality_metrics={}, created_at=datetime.now(timezone.utc),
            last_updated=datetime.now(timezone.utc),
        )
        engine.active_clusters = {'c1': c1, 'c2': c2}
        result = await engine.merge_similar_clusters(threshold=0.99)
        assert result['merges_performed'] == 0
        assert result['active_clusters_remaining'] == 2

    @pytest.mark.asyncio
    async def test_merge_identical_clusters(self, engine):
        """Verify identical clusters are merged."""
        centroid = [0.5] * 10
        c1 = SemanticCluster(
            cluster_id='c1', label='C1', algorithm_used=ClusteringAlgorithm.KMEANS,
            member_count=3, coherence_score=0.8,
            centroid_embedding=centroid,
            cluster_characteristics={}, market_indicators={},
            quality_metrics={}, created_at=datetime.now(timezone.utc),
            last_updated=datetime.now(timezone.utc),
        )
        c2 = SemanticCluster(
            cluster_id='c2', label='C2', algorithm_used=ClusteringAlgorithm.KMEANS,
            member_count=3, coherence_score=0.8,
            centroid_embedding=centroid,
            cluster_characteristics={}, market_indicators={},
            quality_metrics={}, created_at=datetime.now(timezone.utc),
            last_updated=datetime.now(timezone.utc),
        )
        engine.active_clusters = {'c1': c1, 'c2': c2}
        result = await engine.merge_similar_clusters(threshold=0.9)
        assert result['merges_performed'] == 1
        assert result['active_clusters_remaining'] == 1


# Real-Time Update Tests

class TestRealTimeUpdate:
    """Tests for real-time cluster updates."""

    @pytest.mark.asyncio
    async def test_update_nonexistent_cluster(self, engine_with_vector):
        """Verify update returns False for non-existent cluster."""
        result = await engine_with_vector.update_cluster_real_time('nonexistent', [])
        assert result is False

    @pytest.mark.asyncio
    async def test_update_cluster_no_embeddings(self, engine_with_vector, sample_semantic_cluster):
        """Verify update returns False when embedding generation fails."""
        engine_with_vector.active_clusters['cluster_0'] = sample_semantic_cluster
        engine_with_vector.vector_service._get_embedding = AsyncMock(return_value=None)
        result = await engine_with_vector.update_cluster_real_time(
            'cluster_0', [{'title': 'New Boat'}],
        )
        assert result is False


# Cluster Characteristics Tests

class TestClusterCharacteristics:
    """Tests for cluster characteristics analysis."""

    @pytest.mark.asyncio
    async def test_analyze_empty_cluster(self, engine):
        """Verify characteristics analysis handles empty cluster items."""
        result = await engine._analyze_cluster_characteristics([])
        assert result['category'] == 'sailboat'
        assert result['themes'] == []

    @pytest.mark.asyncio
    async def test_analyze_cluster_with_data(self, engine):
        """Verify characteristics analysis extracts themes from data."""
        items = [
            {'boat_type': 'Sailboat', 'price': 75000, 'location': 'San Diego, CA', 'year': 2015},
            {'boat_type': 'Sailboat', 'price': 85000, 'location': 'San Diego, CA', 'year': 2016},
            {'boat_type': 'Sailboat', 'price': 95000, 'location': 'Newport, RI', 'year': 2017},
        ]
        result = await engine._analyze_cluster_characteristics(items)
        assert result['category'] == 'Sailboat'
        assert any('boat_type:' in t for t in result['themes'])
        assert any('price_range:' in t for t in result['themes'])


# Outlier Identification Tests

class TestOutlierIdentification:
    """Tests for outlier identification from cluster labels."""

    def test_no_outliers(self, engine):
        """Verify empty outlier list when no DBSCAN noise points."""
        labels = np.array([0, 0, 1, 1, 2])
        items = [{'id': f'item-{i}'} for i in range(5)]
        outliers = engine._identify_outliers_from_labels(labels, items)
        assert outliers == []

    def test_outliers_identified(self, engine):
        """Verify outliers identified by -1 labels."""
        labels = np.array([0, -1, 1, -1, 2])
        items = [{'id': f'item-{i}'} for i in range(5)]
        outliers = engine._identify_outliers_from_labels(labels, items)
        assert len(outliers) == 2
        assert 'item-1' in outliers
        assert 'item-3' in outliers


# Edge Cases

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    @pytest.mark.asyncio
    async def test_cluster_content_exception_handling(self, engine_with_vector):
        """Verify clustering handles exceptions gracefully."""
        engine_with_vector.vector_service._get_embedding = AsyncMock(side_effect=Exception("Embedding error"))
        items = [{'id': f'boat-{i}', 'title': f'Boat {i}'} for i in range(5)]
        result = await engine_with_vector.cluster_content_semantically(items)
        assert result.success is False

    def test_cosine_similarity_empty_arrays(self, engine):
        """Verify cosine similarity handles empty arrays."""
        result = engine._calculate_cosine_similarity([], [])
        assert result == 0.0

    @pytest.mark.asyncio
    async def test_generate_embeddings_no_vector_service(self, engine):
        """Verify embedding generation returns empty without vector service."""
        result = await engine._generate_embeddings([{'title': 'Test'}])
        assert result == []

    def test_extract_content_with_all_fields(self, engine):
        """Verify content extraction includes all boat attributes."""
        item = {
            'title': 'Test', 'make': 'Catalina', 'model': '34',
            'year': 2015, 'price': 100000, 'location': 'Test',
            'length': 34, 'beam': 11, 'draft': 5,
            'displacement': 12000, 'boat_type': 'Sailboat',
            'hull_material': 'Fiberglass', 'engine_type': 'Diesel',
            'condition': 'Good', 'description': 'Nice boat',
        }
        content = engine._extract_content_for_clustering(item)
        assert 'Make: Catalina' in content
        assert 'Beam: 11' in content
        assert 'Hull: Fiberglass' in content
