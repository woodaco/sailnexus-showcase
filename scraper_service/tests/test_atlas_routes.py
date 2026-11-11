"""Tests for atlas routes — embed, delete, stats, and bosun RAG ask."""

import pytest
from unittest.mock import AsyncMock, MagicMock, patch
from fastapi.testclient import TestClient
from fastapi import FastAPI

from api.atlas_routes import router


@pytest.fixture
def app():
    test_app = FastAPI()
    test_app.include_router(router)
    return test_app


@pytest.fixture
def client(app):
    return TestClient(app)


# ── Embed entries ──────────────────────────────────────────────────

@patch("api.atlas_routes._get_vector_service")
def test_embed_atlas_entries_success(mock_vs, client):
    vs = MagicMock()
    vs.is_initialized = True
    vs.batch_store_atlas_embeddings = AsyncMock(return_value={
        "total": 2,
        "success_count": 2,
        "fail_count": 0,
        "errors": [],
    })
    mock_vs.return_value = vs

    resp = client.post("/api/v1/semantic/embed-atlas-entries", json={
        "entries": [
            {"entry_id": 1, "title": "Bowline", "summary": "A useful knot"},
            {"entry_id": 2, "title": "Clove Hitch", "summary": "Securing line"},
        ],
        "chunk_size": 2,
    })

    assert resp.status_code == 200
    data = resp.json()
    assert data["success"] is True
    assert data["data"]["success_count"] == 2


@patch("api.atlas_routes._get_vector_service")
def test_embed_atlas_entries_service_unavailable(mock_vs, client):
    mock_vs.return_value = None

    resp = client.post("/api/v1/semantic/embed-atlas-entries", json={
        "entries": [{"entry_id": 1, "title": "Test"}],
    })

    assert resp.status_code == 503


# ── Delete entry ───────────────────────────────────────────────────

@patch("api.atlas_routes._get_vector_service")
def test_delete_atlas_entry_success(mock_vs, client):
    vs = MagicMock()
    vs.is_initialized = True
    vs.delete_atlas_entry_embedding = AsyncMock(return_value=True)
    mock_vs.return_value = vs

    resp = client.delete("/api/v1/semantic/embed-atlas-entries/42")

    assert resp.status_code == 200
    assert resp.json()["data"]["deleted"] is True


# ── Index stats ────────────────────────────────────────────────────

@patch("api.atlas_routes._get_vector_service")
def test_atlas_index_stats_success(mock_vs, client):
    vs = MagicMock()
    vs.is_initialized = True
    vs.collections = {"atlas_codex": "atlas_codex_embeddings"}
    vs.embedding_model = "nomic-embed-text"
    vs.embedding_dimension = 768
    vs.get_collection_info = AsyncMock(return_value={
        "points_count": 120,
        "vector_size": 768,
        "distance": "Cosine",
        "status": "green",
    })
    mock_vs.return_value = vs

    resp = client.get("/api/v1/semantic/atlas-index-stats")

    assert resp.status_code == 200
    data = resp.json()
    assert data["success"] is True
    assert data["data"]["point_count"] == 120


@patch("api.atlas_routes._get_vector_service")
def test_atlas_index_stats_uninitialized(mock_vs, client):
    mock_vs.return_value = None

    resp = client.get("/api/v1/semantic/atlas-index-stats")

    assert resp.status_code == 200
    assert resp.json()["data"]["status"] == "uninitialized"


# ── Bosun ask ──────────────────────────────────────────────────────

def _make_llm_cfg_mock():
    """Shared LLM config mock matching the real schema fields used by bosun_ask."""
    llm = MagicMock()
    llm.context_window_size = 32768
    llm.model_name = "test-model"
    return llm


def _make_transport_mock(content: str = "", error: str | None = None):
    """Build a transport whose chat() returns a ChatResponse-shaped mock."""
    resp = MagicMock()
    resp.content = content
    resp.error = error
    transport = MagicMock()
    transport.chat = AsyncMock(return_value=resp)
    return transport


@patch("api.atlas_routes._get_vector_service")
def test_bosun_ask_full_rag(mock_vs, client):
    vs = MagicMock()
    vs.is_initialized = True
    vs.find_similar_atlas_entries = AsyncMock(return_value=[
        {
            "entry_id": 10,
            "slug": "bowline-knot",
            "title": "Bowline Knot",
            "subtitle": "",
            "summary": "The king of knots.",
            "body": "Loop, rabbit, tree...",
            "pillar_slug": "seamanship",
            "topic_slug": "knots",
            "difficulty": 1,
            "similarity_score": 0.92,
        }
    ])
    mock_vs.return_value = vs

    transport = _make_transport_mock(
        content="The bowline is a versatile knot used to create a fixed loop.",
    )
    cfg = MagicMock()
    cfg.llm = _make_llm_cfg_mock()

    with patch("transport.get_transport", return_value=transport), \
         patch("api.atlas_routes.get_config", return_value=cfg):
        resp = client.post("/api/v1/semantic/bosun/ask", json={
            "question": "What is a bowline?",
        })

    assert resp.status_code == 200
    data = resp.json()
    assert data["success"] is True
    assert "bowline" in data["data"]["answer"].lower()
    assert len(data["data"]["citations"]) == 1
    assert data["data"]["citations"][0]["slug"] == "bowline-knot"


@patch("api.atlas_routes._get_vector_service")
def test_bosun_ask_llm_fails_returns_citations(mock_vs, client):
    vs = MagicMock()
    vs.is_initialized = True
    vs.find_similar_atlas_entries = AsyncMock(return_value=[
        {
            "entry_id": 5,
            "slug": "colregs",
            "title": "COLREGS",
            "summary": "Rules of the road at sea.",
            "body": "",
            "similarity_score": 0.85,
        }
    ])
    mock_vs.return_value = vs

    transport = MagicMock()
    transport.chat = AsyncMock(side_effect=Exception("LLM timeout"))
    cfg = MagicMock()
    cfg.llm = _make_llm_cfg_mock()

    with patch("transport.get_transport", return_value=transport), \
         patch("api.atlas_routes.get_config", return_value=cfg):
        resp = client.post("/api/v1/semantic/bosun/ask", json={
            "question": "How do COLREGS work?",
        })

    assert resp.status_code == 200
    data = resp.json()
    assert "COLREGS" in data["data"]["answer"]
    assert len(data["data"]["citations"]) == 1


def test_bosun_ask_empty_question(client):
    resp = client.post("/api/v1/semantic/bosun/ask", json={
        "question": "",
    })
    assert resp.status_code == 422  # Pydantic validation error


@patch("api.atlas_routes._get_vector_service")
def test_bosun_ask_no_vector_no_llm(mock_vs, client):
    mock_vs.return_value = None

    transport = MagicMock()
    transport.chat = AsyncMock(side_effect=Exception("LLM not available"))
    cfg = MagicMock()
    cfg.llm = _make_llm_cfg_mock()

    with patch("transport.get_transport", return_value=transport), \
         patch("api.atlas_routes.get_config", return_value=cfg):
        resp = client.post("/api/v1/semantic/bosun/ask", json={
            "question": "What is tacking?",
        })

    assert resp.status_code == 503
