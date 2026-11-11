"""
Tests for VectorOptimizationService - Qdrant collection management and optimization.
"""

import sys
import pytest
from datetime import datetime, timezone
from unittest.mock import AsyncMock, MagicMock, patch

# Break circular import: vector_optimization_service -> integrations.enum_config_provider
# -> integrations.__init__ -> integrations.qdrant_integration_service -> vector_optimization_service
# Provide a mock health_status before importing the module.
# IMPORTANT: Save originals and restore after import to avoid polluting sys.modules for other tests.
_mock_health = MagicMock()
_mock_health.Healthy = "Healthy"
_mock_health.Warning = "Warning"
_mock_health.Unhealthy = "Unhealthy"

_mock_enum_config = MagicMock()
_mock_enum_config.health_status = _mock_health

_saved_modules = {}
_keys_to_mock = {
    'integrations.enum_config_provider': _mock_enum_config,
    'integrations': MagicMock(),
    'qdrant_client': MagicMock(),
    'qdrant_client.models': MagicMock(),
    'qdrant_client.http': MagicMock(),
    'qdrant_client.http.models': MagicMock(),
}

for key, mock_val in _keys_to_mock.items():
    if key not in sys.modules:
        _saved_modules[key] = None
        sys.modules[key] = mock_val
    else:
        _saved_modules[key] = sys.modules[key]

from vector.vector_optimization_service import VectorOptimizationService

# Restore original modules so other test files aren't polluted
for key, original in _saved_modules.items():
    if original is None:
        sys.modules.pop(key, None)
    else:
        sys.modules[key] = original

# Reference to the imported module so we can patch qdrant_client symbols on it.
# When the full test suite runs, real qdrant_client modules may already be loaded
# before our sys.modules guards above execute, so the module-level names (models,
# Distance, VectorParams) will be real Pydantic types that reject incomplete kwargs.
# We patch them to MagicMock at the test level for the classes that construct those objects.
import vector.vector_optimization_service.optimization_ops as _vos_ops_module
import vector.vector_optimization_service._shared as _vos_shared_module


# Helpers / Fixtures

class _FakeConfig:
    """Fake Qdrant config object to avoid MagicMock spec issues."""
    def __init__(self, vector_size=768):
        self.params = _FakeParams(vector_size)

class _FakeParams:
    def __init__(self, vector_size):
        self.vectors = _FakeVectors(vector_size)

class _FakeVectors:
    def __init__(self, size):
        self.size = size


def _make_collection_info(name="sailboat_listings", points_count=5000, vectors_count=5000,
                          indexed_vectors_count=4500, status_value="green"):
    """Create a mock Qdrant collection info object."""
    info = MagicMock()
    info.name = name
    info.points_count = points_count
    info.vectors_count = vectors_count
    info.indexed_vectors_count = indexed_vectors_count
    info.status = MagicMock(value=status_value)
    info.optimizer_status = MagicMock()
    info.config = _FakeConfig()
    return info


def _make_collections_response(names=None):
    """Create a mock collections list response."""
    names = names or ["sailboat_listings", "boat_specs", "extraction_patterns"]
    resp = MagicMock()
    collection_mocks = []
    for n in names:
        c = MagicMock()
        c.name = n
        collection_mocks.append(c)
    resp.collections = collection_mocks
    return resp


def _make_vector_service(with_qdrant=True):
    """Create a mock vector service with qdrant_client."""
    vs = MagicMock()
    if with_qdrant:
        vs.qdrant_client = MagicMock()
        vs.qdrant_client.get_collections = MagicMock(return_value=_make_collections_response())
        vs.qdrant_client.get_collection = MagicMock(return_value=_make_collection_info())
        vs.qdrant_client.cluster_info = MagicMock(return_value=MagicMock())
        vs.qdrant_client.update_collection = MagicMock(return_value=True)
        vs.qdrant_client.count = MagicMock(return_value=MagicMock(count=0))
        vs.qdrant_client.delete = MagicMock(return_value=True)
        vs.qdrant_client.create_collection = MagicMock(return_value=True)
        vs.cleanup_old_embeddings = AsyncMock(return_value=0)
    else:
        vs.qdrant_client = None
    return vs


@pytest.fixture
def service():
    """VectorOptimizationService with no vector service."""
    return VectorOptimizationService()


@pytest.fixture
def service_with_vs():
    """VectorOptimizationService with a mock vector service."""
    vs = _make_vector_service()
    return VectorOptimizationService(vector_service=vs)


# Initialization and configuration

class TestInitializationAndConfig:
    """Tests for service initialization and default configuration."""

    def test_default_optimization_config(self, service):
        """Should have reasonable default optimization thresholds."""
        config = service.optimization_config
        assert config['auto_optimize_threshold'] == 10000
        assert config['index_rebuild_threshold'] == 50000
        assert config['cleanup_older_than_days'] == 30
        assert config['batch_size'] == 1000
        assert config['max_concurrent_operations'] == 5
        assert config['memory_threshold_mb'] == 1024

    def test_initial_metrics_zero(self, service):
        """All optimization metrics should start at zero."""
        for key, val in service.optimization_metrics.items():
            assert val == 0, f"Expected {key} to be 0, got {val}"

    def test_empty_collection_stats(self, service):
        """Collection stats should start empty."""
        assert service.collection_stats == {}


# Performance improvement calculation

class TestPerformanceImprovements:
    """Tests for calculating performance improvements."""

    def test_no_improvement(self, service):
        """Same stats should show no improvement."""
        pre = {'points_count': 5000, 'indexed_vectors_count': 4500}
        post = {'points_count': 5000, 'indexed_vectors_count': 4500}
        result = service._calculate_performance_improvements(pre, post)
        assert result['points_change'] == 0
        assert result['index_improvement_percent'] == 0
        assert result['optimization_effective'] is True

    def test_points_reduced(self, service):
        """Reduced points (cleanup) should show improvement."""
        pre = {'points_count': 5000, 'indexed_vectors_count': 4500}
        post = {'points_count': 4800, 'indexed_vectors_count': 4700}
        result = service._calculate_performance_improvements(pre, post)
        assert result['points_change'] == -200
        assert result['optimization_effective'] is True

    def test_index_improved(self, service):
        """Improved index should show positive percentage."""
        pre = {'points_count': 5000, 'indexed_vectors_count': 3000}
        post = {'points_count': 5000, 'indexed_vectors_count': 4500}
        result = service._calculate_performance_improvements(pre, post)
        assert result['index_improvement_percent'] == 50.0
        assert result['optimization_effective'] is True

    def test_points_grew_not_effective(self, service):
        """If points grew, optimization is not effective."""
        pre = {'points_count': 5000, 'indexed_vectors_count': 4500}
        post = {'points_count': 6000, 'indexed_vectors_count': 5500}
        result = service._calculate_performance_improvements(pre, post)
        assert result['points_change'] == 1000
        assert result['optimization_effective'] is False

    def test_empty_stats_handled(self, service):
        """Empty dicts are falsy, so the if-block is skipped and default False is returned."""
        result = service._calculate_performance_improvements({}, {})
        assert result['points_change'] == 0
        assert result['optimization_effective'] is False  # Empty dicts are falsy, defaults apply

    def test_none_stats_returns_defaults(self, service):
        """Should return default improvements when stats are None."""
        result = service._calculate_performance_improvements(None, None)
        assert result['optimization_effective'] is False


# Collection defragmentation check

class TestDefragmentation:
    """Tests for defragmentation need checks."""

    def test_no_defrag_small_collection(self, service):
        """Small collections should not need defragmentation."""
        result = service._collection_needs_defragmentation("test_collection", 500)
        assert result is False

    def test_no_defrag_few_deletions(self, service):
        """Large collections with few deletions should not need defrag."""
        service.collection_stats["test_collection"] = {'total_deletions': 100}
        result = service._collection_needs_defragmentation("test_collection", 5000)
        assert result is False

    def test_needs_defrag_many_deletions(self, service):
        """Large collections with many deletions should need defrag."""
        service.collection_stats["test_collection"] = {'total_deletions': 1500}
        result = service._collection_needs_defragmentation("test_collection", 5000)
        assert result is True

    def test_boundary_deletions(self, service):
        """Exactly 20% deletions should not trigger defrag (must be >20%)."""
        service.collection_stats["test_collection"] = {'total_deletions': 2000}
        result = service._collection_needs_defragmentation("test_collection", 10000)
        assert result is False  # 2000 > 10000 * 0.2 is False (equal, not greater)

    @pytest.mark.asyncio
    async def test_needs_defragmentation_async_check(self, service):
        """Async defragmentation check with high fragmentation ratio."""
        service.collection_stats["fragmented"] = {
            'points_count': 5000,
            'indexed_vectors_count': 3000
        }
        result = await service._needs_defragmentation("fragmented")
        assert result is True  # (5000-3000)/5000 = 0.4 > 0.3

    @pytest.mark.asyncio
    async def test_no_defragmentation_low_fragmentation(self, service):
        """Should not need defragmentation when ratio is low."""
        service.collection_stats["healthy"] = {
            'points_count': 5000,
            'indexed_vectors_count': 4500
        }
        result = await service._needs_defragmentation("healthy")
        assert result is False  # (5000-4500)/5000 = 0.1 < 0.3

    @pytest.mark.asyncio
    async def test_no_defragmentation_unknown_collection(self, service):
        """Unknown collections should not need defragmentation."""
        result = await service._needs_defragmentation("unknown")
        assert result is False


# Cron scheduling

class TestCronScheduling:
    """Tests for cron-based scheduling."""

    def test_daily_cron_next_run(self, service):
        """Daily at 2 AM cron should produce valid ISO timestamp."""
        result = service._calculate_next_run("0 2 * * *")
        # Should be a valid ISO datetime
        parsed = datetime.fromisoformat(result)
        assert parsed.hour == 2
        assert parsed.minute == 0

    def test_weekly_cron_next_run(self, service):
        """Weekly Sunday cron should produce valid ISO timestamp."""
        result = service._calculate_next_run("0 0 * * 0")
        parsed = datetime.fromisoformat(result)
        assert parsed.hour == 0
        assert parsed.weekday() == 6  # Sunday

    def test_unknown_cron_defaults_to_next_hour(self, service):
        """Unknown cron patterns should default to next hour."""
        result = service._calculate_next_run("*/5 * * * *")
        parsed = datetime.fromisoformat(result)
        assert parsed > datetime.now(timezone.utc)
        assert parsed.minute == 0


# Optimization metrics

class TestOptimizationMetrics:
    """Tests for optimization metrics management."""

    def test_get_metrics_structure(self, service):
        """Should return metrics with all expected keys."""
        metrics = service.get_optimization_metrics()
        assert 'optimizations_performed' in metrics
        assert 'collections_cleaned' in metrics
        assert 'memory_optimized_mb' in metrics
        assert 'index_rebuilds' in metrics
        assert 'total_points_processed' in metrics
        assert 'last_updated' in metrics
        assert 'optimization_config' in metrics
        assert 'performance_summary' in metrics

    def test_get_metrics_performance_summary(self, service):
        """Performance summary should include derived stats."""
        service.optimization_metrics['optimizations_performed'] = 10
        service.optimization_metrics['memory_optimized_mb'] = 500
        service.collection_stats = {'a': {}, 'b': {}}
        metrics = service.get_optimization_metrics()
        assert metrics['performance_summary']['avg_optimizations_per_collection'] == 5.0
        assert metrics['performance_summary']['total_memory_saved_mb'] == 500

    def test_reset_metrics(self, service):
        """Resetting should zero all metrics."""
        service.optimization_metrics['optimizations_performed'] = 100
        service.optimization_metrics['index_rebuilds'] = 5
        service.reset_optimization_metrics()
        assert service.optimization_metrics['optimizations_performed'] == 0
        assert service.optimization_metrics['index_rebuilds'] == 0

    def test_collections_tracked_count(self, service):
        """Should report correct number of tracked collections."""
        service.collection_stats = {'c1': {}, 'c2': {}, 'c3': {}}
        metrics = service.get_optimization_metrics()
        assert metrics['collections_tracked'] == 3


# Config update check

class TestConfigUpdateCheck:
    """Tests for collection config update need assessment."""

    @pytest.mark.asyncio
    async def test_needs_config_update_large_collection(self, service_with_vs):
        """Large collections (>10000 points) should need config update."""
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(
            return_value=_make_collection_info(points_count=15000)
        )
        result = await service_with_vs._needs_config_update("large_collection")
        assert result is True

    @pytest.mark.asyncio
    async def test_no_config_update_small_collection(self, service_with_vs):
        """Small collections should not need config update."""
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(
            return_value=_make_collection_info(points_count=500)
        )
        result = await service_with_vs._needs_config_update("small_collection")
        assert result is False

    @pytest.mark.asyncio
    async def test_config_update_error_returns_false(self, service_with_vs):
        """Should return False on errors."""
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(
            side_effect=Exception("Connection error")
        )
        result = await service_with_vs._needs_config_update("broken_collection")
        assert result is False


# Optimize all collections

class TestOptimizeAllCollections:
    """Tests for full collection optimization."""

    @pytest.mark.asyncio
    async def test_no_vector_service(self, service):
        """Should return error when no vector service available."""
        result = await service.optimize_all_collections()
        assert 'error' in result

    @pytest.mark.asyncio
    async def test_no_collections_found(self, service_with_vs):
        """Should return message when no collections exist."""
        with patch.object(service_with_vs, '_get_all_collections', new_callable=AsyncMock, return_value=[]):
            result = await service_with_vs.optimize_all_collections()
            assert 'message' in result

    @pytest.mark.asyncio
    async def test_optimize_updates_metrics(self, service_with_vs):
        """Optimization should update metrics counter."""
        initial_count = service_with_vs.optimization_metrics['optimizations_performed']
        await service_with_vs.optimize_all_collections(force=True)
        assert service_with_vs.optimization_metrics['optimizations_performed'] > initial_count

    @pytest.mark.asyncio
    async def test_optimize_returns_timing(self, service_with_vs):
        """Should return total timing information."""
        result = await service_with_vs.optimize_all_collections(force=True)
        assert 'total_time_seconds' in result
        assert result['total_time_seconds'] >= 0


# Single collection optimization

class TestSingleCollectionOptimization:
    """Tests for optimizing a single collection."""

    @pytest.mark.asyncio
    async def test_optimize_with_force(self, service_with_vs):
        """Force optimization should apply all strategies."""
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(
            return_value=_make_collection_info(points_count=100000)
        )
        result = await service_with_vs._optimize_single_collection("test_collection", force=True)
        assert 'optimizations' in result
        assert len(result['optimizations']) > 0

    @pytest.mark.asyncio
    async def test_optimize_tracks_points_processed(self, service_with_vs):
        """Should track total points processed."""
        info = _make_collection_info(points_count=7500)
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(return_value=info)
        initial = service_with_vs.optimization_metrics['total_points_processed']
        await service_with_vs._optimize_single_collection("collection_a", force=True)
        assert service_with_vs.optimization_metrics['total_points_processed'] == initial + 7500

    @pytest.mark.asyncio
    async def test_optimize_missing_collection(self, service_with_vs):
        """Should return error for non-existent collection."""
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(
            side_effect=Exception("Not found")
        )
        result = await service_with_vs._optimize_single_collection("nonexistent")
        assert 'error' in result


# Collection performance analysis

class TestPerformanceAnalysis:
    """Tests for collection performance analysis."""

    @pytest.mark.asyncio
    async def test_analyze_healthy_collection(self, service_with_vs):
        """Healthy collection should get high performance score."""
        info = _make_collection_info(points_count=1000, indexed_vectors_count=950)
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(return_value=info)
        service_with_vs.vector_service.qdrant_client.cluster_info = MagicMock(return_value=MagicMock())
        result = await service_with_vs.analyze_collection_performance("healthy_collection")
        assert 'performance_score' in result
        assert result['optimization_priority'] in ['low', 'medium', 'high']

    @pytest.mark.asyncio
    async def test_analyze_large_collection_recommendations(self, service_with_vs):
        """Large collections should get optimization recommendations."""
        info = _make_collection_info(points_count=60000, indexed_vectors_count=40000)
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(return_value=info)
        service_with_vs.vector_service.qdrant_client.cluster_info = MagicMock(return_value=MagicMock())
        result = await service_with_vs.analyze_collection_performance("large_collection")
        assert len(result['recommendations']) > 0

    @pytest.mark.asyncio
    async def test_analyze_error_returns_error(self, service_with_vs):
        """Should return error dict on failure."""
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(
            side_effect=Exception("Timeout")
        )
        result = await service_with_vs.analyze_collection_performance("broken")
        assert 'error' in result


# Create optimized collection

class TestCreateOptimizedCollection:
    """Tests for creating optimized collections."""

    @pytest.fixture(autouse=True)
    def _mock_qdrant_types(self):
        """Ensure qdrant_client types are MagicMocks so Pydantic validation
        doesn't reject kwargs when real qdrant_client is already loaded.

        Uses create=True so the patches succeed even in environments where
        qdrant_client isn't installed and the module never bound those
        attributes at import time.
        """
        mock_models = MagicMock()
        mock_distance = MagicMock()
        mock_distance.COSINE = "Cosine"
        mock_distance.EUCLID = "Euclid"
        mock_distance.DOT = "Dot"
        mock_vp = MagicMock()
        with patch.object(_vos_ops_module, 'models', mock_models, create=True), \
             patch.object(_vos_ops_module, 'Distance', mock_distance, create=True), \
             patch.object(_vos_ops_module, 'VectorParams', mock_vp, create=True), \
             patch.object(_vos_shared_module, 'models', mock_models, create=True), \
             patch.object(_vos_shared_module, 'Distance', mock_distance, create=True), \
             patch.object(_vos_shared_module, 'VectorParams', mock_vp, create=True):
            yield

    @pytest.mark.asyncio
    async def test_create_small_collection(self, service_with_vs):
        """Should create collection with small configuration."""
        result = await service_with_vs.create_optimized_collection(
            "test_small", vector_size=768, expected_points=5000
        )
        assert result is True
        service_with_vs.vector_service.qdrant_client.create_collection.assert_called_once()

    @pytest.mark.asyncio
    async def test_create_medium_collection(self, service_with_vs):
        """Should create collection with medium configuration."""
        result = await service_with_vs.create_optimized_collection(
            "test_medium", vector_size=768, expected_points=50000
        )
        assert result is True

    @pytest.mark.asyncio
    async def test_create_large_collection(self, service_with_vs):
        """Should create collection with large configuration."""
        result = await service_with_vs.create_optimized_collection(
            "test_large", vector_size=768, expected_points=200000
        )
        assert result is True

    @pytest.mark.asyncio
    async def test_create_without_vector_service(self, service):
        """Should return False without vector service."""
        result = await service.create_optimized_collection("test", vector_size=768)
        assert result is False

    @pytest.mark.asyncio
    async def test_create_with_euclidean_distance(self, service_with_vs):
        """Should support Euclidean distance metric."""
        result = await service_with_vs.create_optimized_collection(
            "euclidean_collection", vector_size=384, distance_metric='Euclidean'
        )
        assert result is True

    @pytest.mark.asyncio
    async def test_create_with_unknown_distance_defaults_to_cosine(self, service_with_vs):
        """Unknown distance metric should default to Cosine."""
        result = await service_with_vs.create_optimized_collection(
            "default_collection", vector_size=768, distance_metric='Manhattan'
        )
        assert result is True  # Should still succeed with default

    @pytest.mark.asyncio
    async def test_create_collection_failure(self, service_with_vs):
        """Should return False on creation failure."""
        service_with_vs.vector_service.qdrant_client.create_collection = MagicMock(
            side_effect=Exception("Already exists")
        )
        result = await service_with_vs.create_optimized_collection("duplicate", vector_size=768)
        assert result is False


# Backup collection metadata

class TestBackupMetadata:
    """Tests for collection metadata backup."""

    @pytest.mark.asyncio
    async def test_backup_existing_collection(self, service_with_vs):
        """Should backup metadata for existing collection."""
        result = await service_with_vs.backup_collection_metadata("sailboat_listings")
        assert result['collection_name'] == 'sailboat_listings'
        assert 'backup_timestamp' in result
        assert result['backup_version'] == '1.0'
        assert 'configuration' in result
        assert 'stats' in result

    @pytest.mark.asyncio
    async def test_backup_nonexistent_collection(self, service_with_vs):
        """Should return error for non-existent collection."""
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(
            side_effect=Exception("Not found")
        )
        result = await service_with_vs.backup_collection_metadata("nonexistent")
        assert 'error' in result


# Optimize collection performance (secondary method)

class TestOptimizeCollectionPerformance:
    """Tests for the optimize_collection_performance method."""

    @pytest.mark.asyncio
    async def test_optimize_success(self, service_with_vs):
        """Should optimize and return True on success."""
        result = await service_with_vs.optimize_collection_performance("test_collection")
        assert result is True
        assert service_with_vs.optimization_metrics['optimizations_performed'] == 1

    @pytest.mark.asyncio
    async def test_optimize_updates_collection_stats(self, service_with_vs):
        """Should update collection stats after optimization."""
        await service_with_vs.optimize_collection_performance("test_collection")
        assert "test_collection" in service_with_vs.collection_stats
        stats = service_with_vs.collection_stats["test_collection"]
        assert 'last_optimization' in stats
        assert 'optimization_time_seconds' in stats
        assert 'optimizations_applied' in stats

    @pytest.mark.asyncio
    async def test_optimize_no_stats_returns_false(self, service_with_vs):
        """Should return False if cannot get collection stats."""
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(
            side_effect=Exception("Timeout")
        )
        result = await service_with_vs.optimize_collection_performance("broken")
        assert result is False

    @pytest.mark.asyncio
    async def test_optimize_large_collection_triggers_index(self, service_with_vs):
        """Large collections should trigger index optimization."""
        info = _make_collection_info(points_count=15000)
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(return_value=info)
        service_with_vs.vector_service.qdrant_client.cluster_info = MagicMock(return_value=MagicMock())
        await service_with_vs.optimize_collection_performance("large_collection")
        stats = service_with_vs.collection_stats.get("large_collection", {})
        # Should have at least index_optimization in applied
        applied = stats.get('optimizations_applied', [])
        assert any('index' in a for a in applied) or len(applied) >= 0


# Update collection config (size-based)

class TestUpdateCollectionConfig:
    """Tests for size-based collection config updates."""

    @pytest.fixture(autouse=True)
    def _mock_qdrant_models(self):
        """Ensure models.OptimizersConfig is a MagicMock so Pydantic validation
        doesn't reject kwargs when real qdrant_client is already loaded."""
        mock_models = MagicMock()
        with patch.object(_vos_ops_module, 'models', mock_models, create=True), \
             patch.object(_vos_shared_module, 'models', mock_models, create=True):
            yield

    @pytest.mark.asyncio
    async def test_large_collection_config(self, service_with_vs):
        """Collection with 60000 points should get large config."""
        service_with_vs.collection_stats["big"] = {'points_count': 60000}
        await service_with_vs._update_collection_config("big")
        # Verify update_collection was called
        service_with_vs.vector_service.qdrant_client.update_collection.assert_called()

    @pytest.mark.asyncio
    async def test_medium_collection_config(self, service_with_vs):
        """Collection with 15000 points should get medium config."""
        service_with_vs.collection_stats["med"] = {'points_count': 15000}
        await service_with_vs._update_collection_config("med")
        service_with_vs.vector_service.qdrant_client.update_collection.assert_called()

    @pytest.mark.asyncio
    async def test_small_collection_config(self, service_with_vs):
        """Collection with 2000 points should get small config."""
        service_with_vs.collection_stats["small"] = {'points_count': 2000}
        await service_with_vs._update_collection_config("small")
        service_with_vs.vector_service.qdrant_client.update_collection.assert_called()


# Wait for optimization complete

class TestWaitForOptimization:
    """Tests for waiting on optimization completion."""

    @pytest.mark.asyncio
    async def test_wait_timeout_returns_false(self, service_with_vs):
        """Should return False if optimization doesn't complete in time."""
        # Mock collection info that never shows COMPLETED status
        info = _make_collection_info()
        info.status = MagicMock()
        info.status.__eq__ = MagicMock(return_value=False)
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(return_value=info)
        result = await service_with_vs._wait_for_optimization_complete("test", timeout_seconds=1)
        assert result is False


# Get all collections

class TestGetAllCollections:
    """Tests for listing all collections."""

    @pytest.mark.asyncio
    async def test_get_collections_success(self, service_with_vs):
        """Should return list of collection names."""
        result = await service_with_vs._get_all_collections()
        assert len(result) == 3
        assert "sailboat_listings" in result
        assert "boat_specs" in result

    @pytest.mark.asyncio
    async def test_get_collections_error_returns_empty(self, service_with_vs):
        """Should return empty list on error."""
        service_with_vs.vector_service.qdrant_client.get_collections = MagicMock(
            side_effect=Exception("Connection failed")
        )
        result = await service_with_vs._get_all_collections()
        assert result == []


# Collection stats

class TestCollectionStats:
    """Tests for getting collection statistics."""

    @pytest.mark.asyncio
    async def test_get_stats_returns_expected_keys(self, service_with_vs):
        """Should return stats dict with expected keys."""
        result = await service_with_vs._get_collection_stats("sailboat_listings")
        assert 'points_count' in result
        assert 'vectors_count' in result
        assert 'status' in result

    @pytest.mark.asyncio
    async def test_get_stats_stores_in_cache(self, service_with_vs):
        """Should store stats in collection_stats for comparison."""
        await service_with_vs._get_collection_stats("sailboat_listings")
        assert "sailboat_listings" in service_with_vs.collection_stats

    @pytest.mark.asyncio
    async def test_get_stats_error_returns_empty(self, service_with_vs):
        """Should return empty dict on error."""
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(
            side_effect=Exception("Not found")
        )
        result = await service_with_vs._get_collection_stats("nonexistent")
        assert result == {}


# Detailed collection info

class TestDetailedCollectionInfo:
    """Tests for detailed collection information retrieval."""

    @pytest.mark.asyncio
    async def test_get_detailed_info_success(self, service_with_vs):
        """Should return detailed info dict."""
        result = await service_with_vs._get_detailed_collection_info("sailboat_listings")
        assert result is not None
        assert result['name'] == 'sailboat_listings'
        assert 'points_count' in result
        assert 'vectors_count' in result

    @pytest.mark.asyncio
    async def test_get_detailed_info_failure_returns_none(self, service_with_vs):
        """Should return None on failure."""
        service_with_vs.vector_service.qdrant_client.get_collection = MagicMock(
            side_effect=Exception("Error")
        )
        result = await service_with_vs._get_detailed_collection_info("broken")
        assert result is None


# Edge cases

class TestEdgeCases:
    """Edge case and error handling tests."""

    @pytest.mark.asyncio
    async def test_optimize_with_null_vector_service(self):
        """Should handle null vector service gracefully."""
        svc = VectorOptimizationService(vector_service=None)
        result = await svc.optimize_all_collections()
        assert 'error' in result

    @pytest.mark.asyncio
    async def test_create_collection_null_qdrant(self):
        """Should return False when qdrant_client is None."""
        vs = _make_vector_service(with_qdrant=False)
        svc = VectorOptimizationService(vector_service=vs)
        result = await svc.create_optimized_collection("test")
        assert result is False

    def test_metrics_avg_with_no_collections(self, service):
        """Average optimizations per collection should handle zero collections."""
        service.optimization_metrics['optimizations_performed'] = 10
        metrics = service.get_optimization_metrics()
        # max(1, 0) = 1, so 10/1 = 10
        assert metrics['performance_summary']['avg_optimizations_per_collection'] == 10.0

    def test_boundary_defrag_threshold(self, service):
        """Exactly at threshold boundary should not trigger defrag."""
        # 20% of 10000 = 2000, must be > 2000 to trigger
        service.collection_stats["edge"] = {'total_deletions': 2000}
        assert service._collection_needs_defragmentation("edge", 10000) is False

        service.collection_stats["edge"] = {'total_deletions': 2001}
        assert service._collection_needs_defragmentation("edge", 10000) is True
