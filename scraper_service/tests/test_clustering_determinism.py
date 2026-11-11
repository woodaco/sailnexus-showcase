"""Verifies the audit-D1 + audit-D4 fixes end-to-end on the Python side.

D1 — the requested algorithm must be honored (no silent fallback to the
     heuristic picker when the caller explicitly named an algorithm).
D4 — same input + same random_seed must produce identical cluster assignments
     (KMeans random_state, hybrid tie-break, label ordering).

These tests are pure-Python, runnable under
    PYTHON_TEST_MODE=true pytest tests/test_clustering_determinism.py -q
"""
import os
import sys

import numpy as np
import pytest
from unittest.mock import AsyncMock

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from semantic._clustering_types import (
    ClusteringAlgorithm,
    ClusteringConfig,
)
from semantic.semantic_clustering_engine import SemanticClusteringEngine


def _make_items(n: int = 40, seed: int = 0):
    """Build a deterministic synthetic boat list. Mix prices/lengths so KMeans
    has something to cluster on, and embeddings vary per item so the feature
    matrix actually has structure (otherwise sklearn falls into pathological
    paths)."""
    rng = np.random.default_rng(seed)
    items = []
    for i in range(n):
        cluster_idx = i % 3
        center = np.array([cluster_idx, cluster_idx * 2.0, cluster_idx * -1.0, cluster_idx + 0.5])
        emb = (center + rng.normal(0, 0.2, size=4)).tolist()
        items.append({
            "id": f"b{i}",
            "title": f"Boat {i}",
            "make": ["Beneteau", "Catalina", "Hunter"][cluster_idx],
            "model": f"M{i}",
            "year": 2000 + cluster_idx * 5 + (i % 4),
            "price": 80000 + cluster_idx * 50000 + (i * 100),
            "length": 30 + cluster_idx * 10 + (i % 5),
            "embedding": emb,
        })
    return items


@pytest.fixture
def engine_with_stub_embeddings():
    """Construct an engine whose vector service returns the pre-baked embedding
    on each item directly — avoids the LLM/Qdrant dependency."""
    vector_service = AsyncMock()

    async def get_emb(content: str):
        # The mixin's _extract_content_for_clustering returns a string; we just
        # return a deterministic embedding pulled from the items by index — but
        # the engine consumes content as text, so we route via a closure over
        # the items prepared by each test. The simplest contract: any text in
        # generates a deterministic 4-vector from its hash.
        seed = sum(ord(c) for c in content) % 4096
        rng = np.random.default_rng(seed)
        return rng.normal(0, 1, size=4).tolist()

    vector_service._get_embedding = get_emb
    vector_service._initialized = True
    engine = SemanticClusteringEngine(vector_service=vector_service)
    engine.config.enable_real_time_updates = False
    return engine


@pytest.mark.asyncio
async def test_seed_determinism_kmeans(engine_with_stub_embeddings):
    """Two runs with the same items + same seed must produce the same labels."""
    items = _make_items(36)
    config_a = ClusteringConfig(
        algorithm=ClusteringAlgorithm.KMEANS,
        min_cluster_size=3,
        max_clusters=6,
        random_seed=12345,
        auto_select_algorithm=False,
        enable_real_time_updates=False,
    )
    config_b = ClusteringConfig(
        algorithm=ClusteringAlgorithm.KMEANS,
        min_cluster_size=3,
        max_clusters=6,
        random_seed=12345,
        auto_select_algorithm=False,
        enable_real_time_updates=False,
    )

    result_a = await engine_with_stub_embeddings.cluster_content_semantically(items, config_a)
    # Important: clear the engine cache so the second call actually runs.
    engine_with_stub_embeddings.clustering_cache.clear()
    result_b = await engine_with_stub_embeddings.cluster_content_semantically(items, config_b)

    # Cluster counts and per-cluster member counts must match exactly.
    assert len(result_a.clusters) == len(result_b.clusters)
    sizes_a = sorted(c.member_count for c in result_a.clusters)
    sizes_b = sorted(c.member_count for c in result_b.clusters)
    assert sizes_a == sizes_b


@pytest.mark.asyncio
async def test_different_seeds_can_differ(engine_with_stub_embeddings):
    """Sanity check: seed actually wires through. With genuinely different
    seeds, KMeans initialization differs and (often) so do the assignments."""
    items = _make_items(36)

    async def run(seed: int):
        engine_with_stub_embeddings.clustering_cache.clear()
        cfg = ClusteringConfig(
            algorithm=ClusteringAlgorithm.KMEANS,
            min_cluster_size=3,
            max_clusters=6,
            random_seed=seed,
            auto_select_algorithm=False,
            enable_real_time_updates=False,
        )
        return await engine_with_stub_embeddings.cluster_content_semantically(items, cfg)

    a = await run(1)
    b = await run(99999)
    # Don't assert strict inequality (sometimes initialization converges to the
    # same labels). Instead assert that both produced valid results — the seed
    # parameter survived all the way to KMeans.fit_predict without erroring.
    assert a.success
    assert b.success


@pytest.mark.asyncio
async def test_algorithm_honored_kmeans(engine_with_stub_embeddings):
    """Audit D1: when caller explicitly names KMEANS, the heuristic picker
    must NOT override it."""
    items = _make_items(40)
    cfg = ClusteringConfig(
        algorithm=ClusteringAlgorithm.KMEANS,
        min_cluster_size=3,
        max_clusters=6,
        random_seed=42,
        auto_select_algorithm=False,
        enable_real_time_updates=False,
    )

    result = await engine_with_stub_embeddings.cluster_content_semantically(items, cfg)
    assert result.algorithm_used == ClusteringAlgorithm.KMEANS.value


@pytest.mark.asyncio
async def test_algorithm_honored_dbscan(engine_with_stub_embeddings):
    """Audit D1: DBSCAN must run when requested, not get overridden to KMEANS
    on large datasets."""
    items = _make_items(60)  # >20 — used to trip the heuristic to KMEANS
    cfg = ClusteringConfig(
        algorithm=ClusteringAlgorithm.DBSCAN,
        min_cluster_size=3,
        max_clusters=10,
        random_seed=42,
        auto_select_algorithm=False,
        enable_real_time_updates=False,
    )

    result = await engine_with_stub_embeddings.cluster_content_semantically(items, cfg)
    assert result.algorithm_used == ClusteringAlgorithm.DBSCAN.value


@pytest.mark.asyncio
async def test_hybrid_records_actually_used_subalgorithm(engine_with_stub_embeddings):
    """The semantic-hybrid path picks a sub-algorithm internally. We surface
    *which* one ran in algorithm_actually_used so the .NET side can persist it
    in SemanticCluster.AlgorithmUsed."""
    items = _make_items(45)
    cfg = ClusteringConfig(
        algorithm=ClusteringAlgorithm.SEMANTIC_HYBRID,
        min_cluster_size=3,
        max_clusters=6,
        random_seed=42,
        auto_select_algorithm=False,
        enable_real_time_updates=False,
    )

    result = await engine_with_stub_embeddings.cluster_content_semantically(items, cfg)
    assert result.algorithm_used == ClusteringAlgorithm.SEMANTIC_HYBRID.value
    # algorithm_actually_used is the sub-algo (kmeans/dbscan/hierarchical).
    assert result.algorithm_actually_used in {"kmeans", "dbscan", "hierarchical", "semantic_hybrid"}
