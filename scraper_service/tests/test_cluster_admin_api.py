"""Tests for the cluster admin sub-router.

Covers: suggest-label (LLM-mocked), quality (real silhouette), split
(real KMeans), and resync-centroid (vector-service-mocked).
"""

from __future__ import annotations

import os
import sys
from types import SimpleNamespace
from unittest.mock import AsyncMock, MagicMock, patch

import numpy as np
import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from api.semantic.cluster_admin_api import router, _safe_vector_id  # noqa: E402
from api.semantic import _shared as _semantic_shared  # noqa: E402


@pytest.fixture
def client():
    app = FastAPI()
    app.include_router(router, prefix="/api/v1/semantic")
    return TestClient(app)


@pytest.fixture
def fake_vector_service():
    """Vector service that returns deterministic embeddings per text."""

    async def fake_embedding(text: str):
        # Cheap deterministic embedding: hash the text into 16 floats.
        rng = np.random.default_rng(abs(hash(text)) % (2**32))
        return rng.standard_normal(16).tolist()

    async def fake_store(*args, **kwargs):
        return True

    vs = MagicMock()
    vs.get_embedding = AsyncMock(side_effect=fake_embedding)
    vs.store_vector = AsyncMock(side_effect=fake_store)
    return vs


@pytest.fixture(autouse=True)
def stub_semantic_engine(fake_vector_service):
    """Patch the module-level engine so endpoints can resolve a vector
    service without booting the full clustering stack."""
    engine = SimpleNamespace(vector_service=fake_vector_service)
    original = _semantic_shared.semantic_clustering_engine
    _semantic_shared.semantic_clustering_engine = engine
    try:
        yield engine
    finally:
        _semantic_shared.semantic_clustering_engine = original


def _make_members(n, prefix="boat"):
    return [
        {
            "item_id": f"{prefix}-{i}",
            "title": f"{1990 + i} TestMake Model{i % 3}",
            "make": "TestMake",
            "model": f"Model{i % 3}",
            "year": 1990 + i,
            "price": float(50_000 + 1_000 * i),
            "length": float(28 + i % 10),
            "description": f"Test description {i}",
        }
        for i in range(n)
    ]


# ─── suggest-label ──────────────────────────────────────────────────────


def test_suggest_label_returns_three_suggestions(client):
    fake_resp = SimpleNamespace(
        content=(
            '{"suggestions": ['
            '{"label": "Coastal Cruisers", "description": "Mid-range 30-40ft sloops for coastal cruising", '
            '"key_themes": ["coastal", "cruiser", "sloop"], "confidence": 0.85},'
            '{"label": "Weekend Daysailers", "description": "Compact boats for short trips", '
            '"key_themes": ["weekend", "lake"], "confidence": 0.7},'
            '{"label": "Performance Racers", "description": "Lightweight bulb-keel performance hulls", '
            '"key_themes": ["racer", "bulb keel"], "confidence": 0.65}'
            ']}'
        )
    )
    with patch("api.llm.prompt_templates._chat_simple", AsyncMock(return_value=fake_resp)):
        response = client.post(
            "/api/v1/semantic/clusters/suggest-label",
            json={
                "cluster_key": "test-cluster",
                "algorithm": "semantic_hybrid",
                "representative_items": _make_members(5),
            },
        )
    assert response.status_code == 200, response.text
    body = response.json()
    assert body["cluster_key"] == "test-cluster"
    assert len(body["suggestions"]) == 3
    assert body["suggestions"][0]["label"] == "Coastal Cruisers"
    assert 0.0 <= body["suggestions"][0]["confidence"] <= 1.0
    assert isinstance(body["suggestions"][0]["key_themes"], list)


def test_suggest_label_rejects_empty_members(client):
    response = client.post(
        "/api/v1/semantic/clusters/suggest-label",
        json={"cluster_key": "test-cluster", "representative_items": []},
    )
    assert response.status_code == 400


def test_suggest_label_502s_on_empty_llm_response(client):
    fake_resp = SimpleNamespace(content="")
    with patch("api.llm.prompt_templates._chat_simple", AsyncMock(return_value=fake_resp)):
        response = client.post(
            "/api/v1/semantic/clusters/suggest-label",
            json={"cluster_key": "x", "representative_items": _make_members(3)},
        )
    assert response.status_code == 502


def test_suggest_label_502s_on_malformed_json(client):
    fake_resp = SimpleNamespace(content="this is not JSON")
    with patch("api.llm.prompt_templates._chat_simple", AsyncMock(return_value=fake_resp)):
        response = client.post(
            "/api/v1/semantic/clusters/suggest-label",
            json={"cluster_key": "x", "representative_items": _make_members(3)},
        )
    assert response.status_code == 502


# ─── quality ────────────────────────────────────────────────────────────


def test_quality_with_other_members_returns_silhouette(client):
    response = client.post(
        "/api/v1/semantic/clusters/quality",
        json={
            "cluster_key": "test-cluster",
            "members": _make_members(5, "a"),
            "other_members": _make_members(5, "b"),
        },
    )
    assert response.status_code == 200, response.text
    body = response.json()
    assert body["cluster_key"] == "test-cluster"
    assert body["member_count"] == 5
    assert body["mean_silhouette"] is not None
    assert len(body["items"]) == 5
    for item in body["items"]:
        assert -1.0 <= item["silhouette"] <= 1.0
        assert item["distance_from_centroid"] >= 0.0


def test_quality_without_other_members_returns_distances_only(client):
    response = client.post(
        "/api/v1/semantic/clusters/quality",
        json={"cluster_key": "test-cluster", "members": _make_members(3)},
    )
    assert response.status_code == 200, response.text
    body = response.json()
    assert body["mean_silhouette"] is None
    assert len(body["items"]) == 3
    for item in body["items"]:
        assert item["silhouette"] == 0.0


def test_quality_rejects_empty_members(client):
    response = client.post(
        "/api/v1/semantic/clusters/quality",
        json={"cluster_key": "x", "members": []},
    )
    assert response.status_code == 400


# ─── split ──────────────────────────────────────────────────────────────


def test_split_kmeans_returns_assignments(client):
    response = client.post(
        "/api/v1/semantic/clusters/split",
        json={
            "cluster_key": "test-cluster",
            "members": _make_members(10),
            "algorithm": "kmeans",
            "k": 3,
            "random_seed": 42,
        },
    )
    assert response.status_code == 200, response.text
    body = response.json()
    assert body["algorithm_used"] == "kmeans"
    assert body["k"] == 3
    assert len(body["assignments"]) == 10
    sub_indexes = {a["sub_index"] for a in body["assignments"]}
    assert sub_indexes.issubset({0, 1, 2})
    assert len(body["centroid_summaries"]) == 3
    for summary in body["centroid_summaries"]:
        assert "size" in summary
        assert "sample_titles" in summary


def test_split_hierarchical_returns_assignments(client):
    response = client.post(
        "/api/v1/semantic/clusters/split",
        json={
            "cluster_key": "test-cluster",
            "members": _make_members(8),
            "algorithm": "hierarchical",
            "k": 2,
        },
    )
    assert response.status_code == 200, response.text
    assert response.json()["k"] == 2


def test_split_rejects_unknown_algorithm(client):
    response = client.post(
        "/api/v1/semantic/clusters/split",
        json={
            "cluster_key": "x",
            "members": _make_members(5),
            "algorithm": "dbscan",
            "k": 2,
        },
    )
    assert response.status_code == 400


def test_split_rejects_k_larger_than_member_count(client):
    response = client.post(
        "/api/v1/semantic/clusters/split",
        json={"cluster_key": "x", "members": _make_members(3), "algorithm": "kmeans", "k": 5},
    )
    assert response.status_code == 400


# ─── resync-centroid ────────────────────────────────────────────────────


def test_resync_centroid_upserts_centroid_and_members(client, fake_vector_service):
    response = client.post(
        "/api/v1/semantic/clusters/resync-centroid",
        json={
            "cluster_key": "test-cluster",
            "members": _make_members(5),
            "collection": "content_clusters",
        },
    )
    assert response.status_code == 200, response.text
    body = response.json()
    assert body["centroid_upserted"] is True
    assert body["members_indexed"] == 5
    assert body["members_failed"] == 0
    assert body["centroid_dimension"] > 0
    # Verify the centroid + every member were upserted (5 members + 1 centroid).
    assert fake_vector_service.store_vector.await_count == 6


def test_safe_vector_id_is_deterministic_uuid():
    a = _safe_vector_id("cruisers-blue-water")
    b = _safe_vector_id("cruisers-blue-water")
    c = _safe_vector_id("racers-bulb-keel")
    assert a == b
    assert a != c
    # Verify it parses as a UUID
    import uuid
    uuid.UUID(a)
