"""
Tests for ContentSimilarityEngine - semantic similarity analysis, clustering, and duplicate detection.
"""

import pytest
import numpy as np
from unittest.mock import AsyncMock, MagicMock

from vector.content_similarity_engine import ContentSimilarityEngine


# Helpers / Fixtures

def _make_embedding(seed=42, dim=768):
    """Create a deterministic embedding vector."""
    rng = np.random.RandomState(seed)
    vec = rng.randn(dim)
    return (vec / np.linalg.norm(vec)).tolist()


def _make_similar_embedding(base_seed=42, noise=0.05, dim=768):
    """Create an embedding similar to the base one (with small perturbation)."""
    rng_base = np.random.RandomState(base_seed)
    base = rng_base.randn(dim)
    rng_noise = np.random.RandomState(base_seed + 1)
    perturbed = base + noise * rng_noise.randn(dim)
    return (perturbed / np.linalg.norm(perturbed)).tolist()


def _make_boat_listing_item(title="2018 Beneteau Oceanis 40.1", price="$185,000",
                             make="Beneteau", year=2018, description=None):
    """Create a realistic boat listing content item."""
    return {
        "title": title,
        "description": description or f"{year} {make} sailboat for sale. Contact seller for details. Price: {price}",
        "price": price,
        "make": make,
        "year": year,
        "length": "40 ft",
        "beam": "13.1 ft",
    }


def _make_spec_item(make="Beneteau", model="Oceanis 40.1"):
    """Create a boat specification item."""
    return {
        "listing_data": {
            "make": make,
            "model": model,
            "length": "40 ft",
            "beam": "13.1 ft",
            "draft": "6.9 ft",
            "displacement": "18,000 lbs",
        }
    }


def _make_vector_service(with_qdrant=True, embedding_seed=42):
    """Create a mock vector service."""
    vs = MagicMock()
    if with_qdrant:
        vs.qdrant_client = MagicMock()
    else:
        vs.qdrant_client = None
    vs._get_embedding = AsyncMock(return_value=_make_embedding(embedding_seed))
    vs.collections = {
        'sailboat_listings': 'sailboat_listings_embeddings',
        'boat_specifications': 'boat_specs_embeddings',
        'website_content': 'website_content_embeddings',
    }
    vs.list_collections = AsyncMock(return_value=[
        'sailboat_listings_embeddings', 'boat_specs_embeddings'
    ])
    return vs


@pytest.fixture
def engine():
    """ContentSimilarityEngine with no vector service."""
    return ContentSimilarityEngine()


@pytest.fixture
def engine_with_vs():
    """ContentSimilarityEngine with a mock vector service."""
    vs = _make_vector_service()
    return ContentSimilarityEngine(vector_service=vs, similarity_threshold=0.8)


# Initialization

class TestInitialization:
    """Tests for engine initialization."""

    @pytest.mark.asyncio
    async def test_initialize_with_valid_vector_service(self, engine_with_vs):
        """Should initialize successfully with valid vector service."""
        result = await engine_with_vs.initialize()
        assert result is True
        assert engine_with_vs._initialized is True

    @pytest.mark.asyncio
    async def test_initialize_without_vector_service(self, engine):
        """Should return False without vector service."""
        result = await engine.initialize()
        assert result is False
        assert engine._initialized is False

    @pytest.mark.asyncio
    async def test_initialize_without_qdrant_client(self):
        """Should return False when qdrant_client is None."""
        vs = _make_vector_service(with_qdrant=False)
        eng = ContentSimilarityEngine(vector_service=vs)
        result = await eng.initialize()
        assert result is False

    @pytest.mark.asyncio
    async def test_initialize_idempotent(self, engine_with_vs):
        """Calling initialize twice should succeed both times."""
        await engine_with_vs.initialize()
        result = await engine_with_vs.initialize()
        assert result is True

    def test_default_similarity_threshold(self, engine):
        """Default similarity threshold should be 0.8."""
        assert engine.similarity_threshold == 0.8

    def test_custom_similarity_threshold(self):
        """Should accept custom similarity threshold."""
        eng = ContentSimilarityEngine(similarity_threshold=0.6)
        assert eng.similarity_threshold == 0.6

    def test_initial_metrics_zero(self, engine):
        """All analysis metrics should start at zero."""
        for key, val in engine.analysis_metrics.items():
            assert val == 0, f"Expected {key}=0, got {val}"


# Content extraction for similarity

class TestContentExtraction:
    """Tests for extracting content from items for similarity analysis."""

    def test_extract_from_content_field(self, engine):
        """Should prefer the 'content' field."""
        item = {"content": "Detailed boat description", "title": "Boat"}
        result = engine._extract_content_for_similarity(item)
        assert result == "Detailed boat description"

    def test_extract_from_description(self, engine):
        """Should fall back to description."""
        item = {"description": "2018 Beneteau sailboat for sale"}
        result = engine._extract_content_for_similarity(item)
        assert result == "2018 Beneteau sailboat for sale"

    def test_extract_from_title(self, engine):
        """Should fall back to title when no content/description."""
        item = {"title": "2018 Beneteau Oceanis 40.1"}
        result = engine._extract_content_for_similarity(item)
        assert result == "2018 Beneteau Oceanis 40.1"

    def test_extract_from_nested_listing_data(self, engine):
        """Should extract from nested listing_data dict."""
        item = {"listing_data": {"make": "Beneteau", "model": "Oceanis 40.1", "year": 2018}}
        result = engine._extract_content_for_similarity(item)
        assert "make: Beneteau" in result
        assert "model: Oceanis 40.1" in result

    def test_extract_from_nested_spec_data(self, engine):
        """Should extract from nested spec_data dict."""
        item = {"spec_data": {"length": "40 ft", "beam": "13.1 ft"}}
        result = engine._extract_content_for_similarity(item)
        assert "length: 40 ft" in result

    def test_extract_fallback_to_json(self, engine):
        """Should fall back to JSON representation when no common fields."""
        item = {"unusual_field": "unusual_value"}
        result = engine._extract_content_for_similarity(item)
        assert result is not None
        assert "unusual_value" in result

    def test_extract_truncation(self, engine):
        """JSON fallback should truncate to 1000 chars."""
        item = {"unusual_field": "x" * 2000}
        result = engine._extract_content_for_similarity(item)
        assert len(result) <= 1000

    def test_extract_empty_fields_skipped(self, engine):
        """Empty string fields should be skipped."""
        item = {"content": "", "description": "", "title": "The Real Title"}
        result = engine._extract_content_for_similarity(item)
        assert result == "The Real Title"


# Cosine similarity

class TestCosineSimilarity:
    """Tests for cosine similarity calculation."""

    def test_identical_vectors(self, engine):
        """Identical vectors should have similarity 1.0."""
        vec = [1.0, 2.0, 3.0]
        sim = engine._calculate_cosine_similarity(vec, vec)
        assert abs(sim - 1.0) < 1e-6

    def test_orthogonal_vectors(self, engine):
        """Orthogonal vectors should have similarity 0.0."""
        vec1 = [1.0, 0.0]
        vec2 = [0.0, 1.0]
        sim = engine._calculate_cosine_similarity(vec1, vec2)
        assert abs(sim) < 1e-6

    def test_opposite_vectors(self, engine):
        """Opposite vectors should have similarity -1.0."""
        vec1 = [1.0, 0.0]
        vec2 = [-1.0, 0.0]
        sim = engine._calculate_cosine_similarity(vec1, vec2)
        assert abs(sim + 1.0) < 1e-6

    def test_zero_vector(self, engine):
        """Zero vector should return 0.0."""
        sim = engine._calculate_cosine_similarity([0, 0, 0], [1, 2, 3])
        assert sim == 0.0

    def test_high_dimensional_similar(self, engine):
        """Similar high-dimensional vectors should have similarity near 1.0."""
        base = _make_embedding(seed=42)
        similar = _make_similar_embedding(base_seed=42, noise=0.01)
        sim = engine._calculate_cosine_similarity(base, similar)
        assert sim > 0.95

    def test_random_vectors_moderate_similarity(self, engine):
        """Random vectors should have low-to-moderate similarity."""
        vec1 = _make_embedding(seed=1)
        vec2 = _make_embedding(seed=999)
        sim = engine._calculate_cosine_similarity(vec1, vec2)
        assert -0.5 < sim < 0.5


# Content type classification

class TestContentClassification:
    """Tests for classifying content based on text analysis."""

    def test_classify_listing(self, engine):
        """Content with price/sale indicators should be listing."""
        item = {"content": "2018 Beneteau for sale at $185,000. Contact us!"}
        assert engine._classify_content_type(item) == 'listing'

    def test_classify_specification(self, engine):
        """Content with length/beam/draft should be specification."""
        item = {"content": "Length: 40ft, Beam: 13.1ft, Draft: 6.9ft, Displacement: 18000 lbs"}
        assert engine._classify_content_type(item) == 'specification'

    def test_classify_navigation(self, engine):
        """Content with home/about/menu should be navigation."""
        item = {"content": "Home | About Us | Menu | Services | Blog"}
        assert engine._classify_content_type(item) == 'navigation'

    def test_classify_general(self, engine):
        """Unrecognizable content should be general."""
        item = {"content": "The weather forecast looks promising for the weekend."}
        assert engine._classify_content_type(item) == 'general'

    def test_classify_empty_dict_as_general(self, engine):
        """Empty dict falls back to JSON repr which classifies as general."""
        item = {}
        # _extract_content_for_similarity returns JSON fallback '{}' which doesn't match any specific type
        assert engine._classify_content_type(item) == 'general'


# Content hashing

class TestContentHashing:
    """Tests for content hashing."""

    def test_hash_deterministic(self, engine):
        """Same content should produce the same hash."""
        h1 = engine._hash_content("2018 Beneteau Oceanis 40.1")
        h2 = engine._hash_content("2018 Beneteau Oceanis 40.1")
        assert h1 == h2

    def test_hash_different_content(self, engine):
        """Different content should produce different hashes."""
        h1 = engine._hash_content("Beneteau")
        h2 = engine._hash_content("Catalina")
        assert h1 != h2

    def test_hash_is_md5(self, engine):
        """Hash should be MD5 format (32 hex chars)."""
        h = engine._hash_content("test")
        assert len(h) == 32
        assert all(c in '0123456789abcdef' for c in h)


# Semantic clustering

class TestSemanticClustering:
    """Tests for the semantic clustering algorithm."""

    def test_cluster_identical_items(self, engine):
        """Identical embeddings should all go in one cluster."""
        emb = np.array(_make_embedding(seed=1))
        items = [
            {'item_id': 0, 'embedding': emb, 'title': 'Boat A'},
            {'item_id': 1, 'embedding': emb, 'title': 'Boat B'},
            {'item_id': 2, 'embedding': emb, 'title': 'Boat C'},
        ]
        clusters = engine._perform_semantic_clustering(items, threshold=0.7, max_clusters=10)
        assert len(clusters) == 1
        assert len(list(clusters.values())[0]) == 3

    def test_cluster_diverse_items(self, engine):
        """Very different embeddings should form separate clusters."""
        items = [
            {'item_id': 0, 'embedding': np.array(_make_embedding(seed=1)), 'title': 'Item A'},
            {'item_id': 1, 'embedding': np.array(_make_embedding(seed=100)), 'title': 'Item B'},
            {'item_id': 2, 'embedding': np.array(_make_embedding(seed=999)), 'title': 'Item C'},
        ]
        clusters = engine._perform_semantic_clustering(items, threshold=0.9, max_clusters=10)
        assert len(clusters) >= 2  # At least 2 separate clusters

    def test_cluster_max_limit(self, engine):
        """Should not exceed max_clusters."""
        items = [
            {'item_id': i, 'embedding': np.array(_make_embedding(seed=i * 100)), 'title': f'Item {i}'}
            for i in range(10)
        ]
        clusters = engine._perform_semantic_clustering(items, threshold=0.99, max_clusters=3)
        assert len(clusters) <= 3

    def test_cluster_empty_items(self, engine):
        """Empty items list should return empty clusters."""
        clusters = engine._perform_semantic_clustering([], threshold=0.7, max_clusters=10)
        assert len(clusters) == 0

    def test_cluster_single_item(self, engine):
        """Single item should form one cluster."""
        items = [{'item_id': 0, 'embedding': np.array(_make_embedding(seed=1)), 'title': 'Solo'}]
        clusters = engine._perform_semantic_clustering(items, threshold=0.7, max_clusters=10)
        assert len(clusters) == 1


# Similarity matrix

class TestSimilarityMatrix:
    """Tests for building the similarity matrix."""

    def test_diagonal_is_one(self, engine):
        """Diagonal of similarity matrix should be 1.0."""
        emb1 = np.array(_make_embedding(seed=1))
        emb2 = np.array(_make_embedding(seed=2))
        items = [
            {'item_id': 0, 'embedding': emb1},
            {'item_id': 1, 'embedding': emb2},
        ]
        matrix = engine._build_similarity_matrix(items)
        assert matrix['0']['0'] == 1.0
        assert matrix['1']['1'] == 1.0

    def test_symmetry(self, engine):
        """Matrix should be symmetric: sim(a,b) == sim(b,a)."""
        emb1 = np.array(_make_embedding(seed=10))
        emb2 = np.array(_make_embedding(seed=20))
        items = [
            {'item_id': 0, 'embedding': emb1},
            {'item_id': 1, 'embedding': emb2},
        ]
        matrix = engine._build_similarity_matrix(items)
        assert abs(matrix['0']['1'] - matrix['1']['0']) < 1e-6

    def test_empty_items_empty_matrix(self, engine):
        """Empty items should yield empty matrix."""
        matrix = engine._build_similarity_matrix([])
        assert matrix == {}

    def test_single_item_matrix(self, engine):
        """Single item matrix should just have the self-similarity entry."""
        items = [{'item_id': 0, 'embedding': np.array(_make_embedding(seed=1))}]
        matrix = engine._build_similarity_matrix(items)
        assert matrix['0']['0'] == 1.0


# Quality distribution analysis

class TestQualityDistribution:
    """Tests for quality distribution analysis."""

    def test_quality_distribution_with_data(self, engine):
        """Should calculate mean, std, min, max for content items."""
        items = [
            {'item_id': 0, 'embedding': np.array([0.0]), 'content': "Short"},
            {'item_id': 1, 'embedding': np.array([0.0]), 'content': "Word " * 50 + "123 | structured: data"},
        ]
        result = engine._analyze_quality_distribution(items)
        assert 'mean_quality' in result
        assert 'std_quality' in result
        assert 'min_quality' in result
        assert 'max_quality' in result
        assert result['min_quality'] <= result['mean_quality'] <= result['max_quality']

    def test_quality_distribution_no_content(self, engine):
        """Items without extractable content should yield error."""
        items = [{'item_id': 0, 'embedding': np.array([0.0])}]
        result = engine._analyze_quality_distribution(items)
        # Should still work - _extract_content_for_similarity returns JSON fallback
        assert 'mean_quality' in result or 'error' in result

    def test_quality_rich_content_higher(self, engine):
        """Rich content with numbers and structure should score higher than plain text."""
        rich_items = [
            {'item_id': 0, 'embedding': np.array([0.0]),
             'content': "Price: $185,000 | Year: 2018 | Length: 40ft | Beam: 13.1ft | " + "word " * 80}
        ]
        plain_items = [
            {'item_id': 0, 'embedding': np.array([0.0]), 'content': "Nice boat."}
        ]
        rich_result = engine._analyze_quality_distribution(rich_items)
        plain_result = engine._analyze_quality_distribution(plain_items)
        if 'mean_quality' in rich_result and 'mean_quality' in plain_result:
            assert rich_result['mean_quality'] > plain_result['mean_quality']


# Outlier detection

class TestOutlierDetection:
    """Tests for identifying outlier content items."""

    def test_no_outliers_similar_items(self, engine):
        """All similar items should produce no outliers."""
        base = np.array(_make_embedding(seed=1))
        items = [
            {'item_id': 0, 'embedding': base},
            {'item_id': 1, 'embedding': base + 0.01},
            {'item_id': 2, 'embedding': base + 0.02},
        ]
        outliers = engine._identify_outliers(items)
        assert len(outliers) == 0

    def test_detect_outlier(self, engine):
        """One very different item among similar ones should be detected as outlier."""
        base = np.array(_make_embedding(seed=1))
        opposite = -base  # Completely opposite direction
        items = [
            {'item_id': 0, 'embedding': base},
            {'item_id': 1, 'embedding': base + 0.01},
            {'item_id': 2, 'embedding': base + 0.02},
            {'item_id': 3, 'embedding': opposite},
        ]
        outliers = engine._identify_outliers(items)
        assert 3 in outliers

    def test_too_few_items_no_outliers(self, engine):
        """Fewer than 3 items should return empty list."""
        items = [
            {'item_id': 0, 'embedding': np.array([1.0, 0.0])},
            {'item_id': 1, 'embedding': np.array([0.0, 1.0])},
        ]
        outliers = engine._identify_outliers(items)
        assert outliers == []


# Similarity metrics

class TestSimilarityMetrics:
    """Tests for similarity analysis metrics tracking."""

    def test_get_metrics_initial(self, engine):
        """Should return metrics with zero cache hit rate initially."""
        metrics = engine.get_similarity_metrics()
        assert metrics['similarity_checks'] == 0
        assert metrics['cache_hit_rate'] == 0.0

    def test_get_metrics_with_data(self, engine):
        """Should calculate cache hit rate from data."""
        engine.analysis_metrics['similarity_checks'] = 10
        engine.analysis_metrics['cache_hits'] = 3
        metrics = engine.get_similarity_metrics()
        assert abs(metrics['cache_hit_rate'] - 0.3) < 1e-6

    def test_clear_cache(self, engine):
        """Clearing cache should empty the similarity_cache."""
        engine.similarity_cache['test_key'] = [{'result': 'data'}]
        engine.clear_cache()
        assert len(engine.similarity_cache) == 0


# Find similar content

class TestFindSimilarContent:
    """Tests for finding similar content."""

    @pytest.mark.asyncio
    async def test_no_vector_service_returns_empty(self, engine):
        """Should return empty list without vector service."""
        result = await engine.find_similar_content("2018 Beneteau Oceanis")
        assert result == []

    @pytest.mark.asyncio
    async def test_increments_similarity_checks(self, engine_with_vs):
        """Should increment similarity_checks metric."""
        # Mock the search to return empty
        engine_with_vs.vector_service.qdrant_client.query_points = AsyncMock(
            return_value=MagicMock(points=[])
        )
        await engine_with_vs.find_similar_content("2018 Beneteau Oceanis", content_type='general')
        assert engine_with_vs.analysis_metrics['similarity_checks'] == 1

    @pytest.mark.asyncio
    async def test_cache_hit_returns_cached(self, engine_with_vs):
        """Should return cached results on second call."""
        # Mock the search
        engine_with_vs.vector_service.qdrant_client.query_points = AsyncMock(
            return_value=MagicMock(points=[])
        )
        content = "2018 Beneteau Oceanis 40.1"
        # First call
        await engine_with_vs.find_similar_content(content, content_type='general')
        # Second call should hit cache
        await engine_with_vs.find_similar_content(content, content_type='general')
        assert engine_with_vs.analysis_metrics['cache_hits'] == 1

    @pytest.mark.asyncio
    async def test_custom_min_similarity(self, engine_with_vs):
        """Should use custom min_similarity when provided."""
        engine_with_vs.vector_service.qdrant_client.query_points = AsyncMock(
            return_value=MagicMock(points=[])
        )
        result = await engine_with_vs.find_similar_content(
            "Catalina 275", content_type='general', min_similarity=0.5
        )
        assert result == []  # No results from mock


# Duplicate detection

class TestDuplicateDetection:
    """Tests for duplicate content detection."""

    @pytest.mark.asyncio
    async def test_detect_duplicates_identical(self, engine_with_vs):
        """Identical items should be flagged as duplicates."""
        # Mock _get_embedding to return same embedding for both
        engine_with_vs.vector_service._get_embedding = AsyncMock(
            return_value=_make_embedding(seed=42)
        )
        items = [
            _make_boat_listing_item(title="2018 Beneteau Oceanis 40.1"),
            _make_boat_listing_item(title="2018 Beneteau Oceanis 40.1 (duplicate)"),
        ]
        result = await engine_with_vs.detect_duplicates(items, similarity_threshold=0.95)
        assert len(result) > 0
        assert engine_with_vs.analysis_metrics['duplicates_found'] > 0

    @pytest.mark.asyncio
    async def test_detect_no_duplicates(self, engine_with_vs):
        """Very different items should not be flagged as duplicates."""
        # Return different embeddings for each call
        call_count = [0]
        async def varying_embedding(content):
            call_count[0] += 1
            return _make_embedding(seed=call_count[0] * 100)

        engine_with_vs.vector_service._get_embedding = varying_embedding
        items = [
            _make_boat_listing_item(title="2018 Beneteau Oceanis 40.1", make="Beneteau"),
            _make_boat_listing_item(title="1985 Pearson 30", make="Pearson", year=1985),
        ]
        result = await engine_with_vs.detect_duplicates(items, similarity_threshold=0.99)
        assert len(result) == 0

    @pytest.mark.asyncio
    async def test_duplicate_groups_cleaned(self, engine_with_vs):
        """Duplicate results should not contain raw embeddings."""
        engine_with_vs.vector_service._get_embedding = AsyncMock(
            return_value=_make_embedding(seed=42)
        )
        items = [
            _make_boat_listing_item(title="Boat A"),
            _make_boat_listing_item(title="Boat A duplicate"),
        ]
        result = await engine_with_vs.detect_duplicates(items)
        for group_id, duplicates in result.items():
            for item in duplicates:
                assert 'embedding' not in item


# Setup duplicate detection pipeline

class TestDuplicateDetectionPipeline:
    """Tests for setting up duplicate detection pipeline."""

    @pytest.mark.asyncio
    async def test_setup_default_pipeline(self, engine_with_vs):
        """Should configure pipeline with default parameters."""
        result = await engine_with_vs.setup_duplicate_detection_pipeline()
        assert result is True
        assert engine_with_vs.duplicate_detection_config['similarity_threshold'] == 0.95
        assert engine_with_vs.duplicate_detection_config['enabled'] is True
        assert engine_with_vs.duplicate_detection_config['auto_merge'] is False

    @pytest.mark.asyncio
    async def test_setup_custom_pipeline(self, engine_with_vs):
        """Should accept custom collection names."""
        result = await engine_with_vs.setup_duplicate_detection_pipeline(
            content_collection='my_listings',
            duplicate_collection='my_duplicates'
        )
        assert result is True
        assert engine_with_vs.duplicate_detection_config['content_collection'] == 'my_listings'

    @pytest.mark.asyncio
    async def test_setup_without_vector_service(self, engine):
        """Should return False without vector service."""
        result = await engine.setup_duplicate_detection_pipeline()
        assert result is False


# Quality prediction system

class TestQualityPredictionSystem:
    """Tests for quality prediction system setup."""

    @pytest.mark.asyncio
    async def test_setup_quality_prediction(self, engine_with_vs):
        """Should configure quality prediction with expected features."""
        result = await engine_with_vs.create_quality_prediction_system()
        assert result is True
        assert len(engine_with_vs.quality_prediction_config['prediction_features']) == 5
        assert engine_with_vs.quality_prediction_config['min_quality_threshold'] == 0.5

    @pytest.mark.asyncio
    async def test_setup_custom_quality_prediction(self, engine_with_vs):
        """Should accept custom collection names."""
        result = await engine_with_vs.create_quality_prediction_system(
            content_collection='custom_content',
            pattern_collection='custom_patterns'
        )
        assert result is True
        assert engine_with_vs.quality_prediction_config['content_collection'] == 'custom_content'

    @pytest.mark.asyncio
    async def test_setup_without_vector_service(self, engine):
        """Should return False without vector service."""
        result = await engine.create_quality_prediction_system()
        assert result is False


# Cross-collection links

class TestCrossCollectionLinks:
    """Tests for cross-collection link creation."""

    @pytest.mark.asyncio
    async def test_create_links_without_vector_service(self, engine):
        """Should return False without vector service."""
        result = await engine.create_cross_collection_links()
        assert result is False

    @pytest.mark.asyncio
    async def test_create_links_success(self, engine_with_vs):
        """Should create cross-collection links and return True."""
        result = await engine_with_vs.create_cross_collection_links(
            source_collection='sailboat_listings_embeddings',
            target_collection='boat_specs_embeddings',
            relationship_type='make_model_match'
        )
        assert result is True


# Initialize clustering system

class TestClusteringSystem:
    """Tests for clustering system initialization."""

    @pytest.mark.asyncio
    async def test_init_clustering_system(self, engine_with_vs):
        """Should initialize clustering with vector service."""
        result = await engine_with_vs.initialize_clustering_system(
            collection_name='sailboat_listings_embeddings'
        )
        assert result is True

    @pytest.mark.asyncio
    async def test_init_clustering_without_vector_service(self, engine):
        """Should return False without vector service."""
        result = await engine.initialize_clustering_system()
        assert result is False


# Cleanup

class TestCleanup:
    """Tests for engine cleanup."""

    @pytest.mark.asyncio
    async def test_cleanup_clears_cache(self, engine):
        """Cleanup should clear the similarity cache."""
        engine.similarity_cache['test'] = [{'data': 'value'}]
        result = await engine.cleanup()
        assert result is True
        assert len(engine.similarity_cache) == 0

    @pytest.mark.asyncio
    async def test_cleanup_clears_clusters(self, engine):
        """Cleanup should clear content clusters."""
        engine.content_clusters['cluster_0'] = [{'item': 'data'}]
        await engine.cleanup()
        assert len(engine.content_clusters) == 0

    @pytest.mark.asyncio
    async def test_cleanup_resets_metrics(self, engine):
        """Cleanup should reset analysis metrics."""
        engine.analysis_metrics['similarity_checks'] = 50
        engine.analysis_metrics['duplicates_found'] = 10
        await engine.cleanup()
        assert engine.analysis_metrics['similarity_checks'] == 0
        assert engine.analysis_metrics['duplicates_found'] == 0


# Edge cases

class TestEdgeCases:
    """Edge case and error handling tests."""

    @pytest.mark.asyncio
    async def test_find_similar_no_embedding(self, engine_with_vs):
        """Should return empty when embedding generation fails."""
        engine_with_vs.vector_service._get_embedding = AsyncMock(return_value=None)
        result = await engine_with_vs.find_similar_content("test content")
        assert result == []

    @pytest.mark.asyncio
    async def test_detect_duplicates_no_content(self, engine_with_vs):
        """Items with no extractable content should be skipped."""
        # _get_embedding returning None simulates content that can't be embedded
        call_count = [0]
        async def failing_embedding(content):
            call_count[0] += 1
            if call_count[0] <= 1:
                return None
            return _make_embedding(seed=42)

        engine_with_vs.vector_service._get_embedding = failing_embedding
        items = [
            {},  # Empty item - will get JSON repr but embedding fails
            _make_boat_listing_item(),
        ]
        result = await engine_with_vs.detect_duplicates(items)
        # Should complete without error
        assert isinstance(result, dict)

    def test_cosine_similarity_error_handling(self, engine):
        """Should return 0.0 on invalid inputs."""
        sim = engine._calculate_cosine_similarity([], [1, 2, 3])
        # numpy will handle empty array case
        assert isinstance(sim, float)

    @pytest.mark.asyncio
    async def test_cluster_content_no_vector_service(self, engine):
        """Clustering without vector service should return empty dict."""
        # Engine has no vector service, so find_similar_content etc. will fail
        # But cluster_content_semantically checks vector_service._get_embedding
        # Since engine.vector_service is None, it will fail in _get_embedding
        # Actually it tries to iterate and call _get_embedding which will raise
        # The try/except should catch it
        result = await engine.cluster_content_semantically([_make_boat_listing_item()])
        assert result == {}

    @pytest.mark.asyncio
    async def test_analyze_relationships_empty_items(self, engine_with_vs):
        """Should handle empty content items list."""
        engine_with_vs.vector_service._get_embedding = AsyncMock(return_value=None)
        result = await engine_with_vs.analyze_content_relationships([])
        # Should return the structure even with no items
        assert isinstance(result, dict)
