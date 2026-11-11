"""Cluster admin operations sub-router.

Endpoints powering the .NET cluster admin UI mutations that were deferred
from the original clustering refactor (Slices 4 quality, 5 suggest-label,
6 split + resync). Mounted by ``semantic_api`` at ``/api/v1/semantic``.

Design rule: every endpoint here is **text-input driven**. We don't
require the .NET side to ship embedding vectors over the wire and we
don't assume a stable vector-id mapping exists in Qdrant for arbitrary
boat ids. Embeddings are computed on demand from the supplied text
content so the contract is self-contained and idempotent.
"""

from __future__ import annotations

import json
import logging
import re
from typing import Any

import numpy as np
from fastapi import APIRouter, HTTPException
from pydantic import BaseModel, Field
from sklearn.cluster import KMeans, AgglomerativeClustering
from sklearn.metrics import silhouette_samples

from extraction.json_repair import parse_llm_json

from . import _shared
from ._shared import logger as _shared_logger

logger = logging.getLogger(__name__)

router = APIRouter()


# ─── Common types ───────────────────────────────────────────────────────


class ClusterMemberInput(BaseModel):
    item_id: str
    title: str | None = None
    make: str | None = None
    model: str | None = None
    year: int | None = None
    price: float | None = None
    length: float | None = None
    description: str | None = None


def _member_text(m: ClusterMemberInput) -> str:
    """Build the embedding-ready text for a member."""
    parts: list[str] = []
    if m.title:
        parts.append(m.title)
    if m.make:
        parts.append(f"Make {m.make}")
    if m.model:
        parts.append(f"Model {m.model}")
    if m.year:
        parts.append(f"Year {m.year}")
    if m.length:
        parts.append(f"Length {m.length}ft")
    if m.price:
        parts.append(f"Price ${m.price:.0f}")
    if m.description:
        parts.append(m.description[:300])
    return " ".join(parts) or m.item_id


async def _embed_members(members: list[ClusterMemberInput]) -> np.ndarray:
    """Embed every member, returning a [N, D] float array.

    Pulls embeddings from the shared vector_service so we honour the
    project's single embedding path (no sidecar embedder).
    """
    if not _shared.semantic_clustering_engine or not _shared.semantic_clustering_engine.vector_service:
        raise HTTPException(
            status_code=503,
            detail="vector service not available — semantic components not initialized",
        )
    vector_service = _shared.semantic_clustering_engine.vector_service
    embeddings: list[list[float]] = []
    for m in members:
        emb = await vector_service.get_embedding(_member_text(m))
        if emb is None:
            raise HTTPException(
                status_code=502,
                detail=f"embedding generation returned None for {m.item_id}",
            )
        embeddings.append(emb)
    arr = np.asarray(embeddings, dtype=np.float32)
    if arr.ndim != 2 or arr.shape[0] != len(members):
        raise HTTPException(
            status_code=500,
            detail=f"embedding shape mismatch: got {arr.shape} for {len(members)} members",
        )
    return arr


# ─── 1. Suggest label ───────────────────────────────────────────────────


class SuggestLabelRequest(BaseModel):
    cluster_key: str
    algorithm: str | None = None
    market_category: str | None = None
    representative_items: list[ClusterMemberInput] = Field(default_factory=list, max_length=20)
    current_label: str | None = None


class LabelSuggestion(BaseModel):
    label: str
    description: str
    key_themes: list[str]
    confidence: float


class SuggestLabelResponse(BaseModel):
    cluster_key: str
    suggestions: list[LabelSuggestion]


_SUGGEST_LABEL_PROMPT = """You are naming a market segment of sailboats for a yacht marketplace
admin. Look at the representative boats below and propose 3 distinct,
human-meaningful labels for this segment.

Constraints:
  - Label: 2-6 words, title case, no quotes, never just a number.
  - Description: ONE sentence (max 200 chars) describing what unites them.
  - Key themes: 3-6 short lowercase phrases (e.g. "blue water", "shoal draft").
  - Confidence: 0.0-1.0 — your honest estimate that this label fits.
  - Do NOT echo the cluster id or use placeholder text like "Cluster N".

Respond with STRICT JSON in this exact shape and nothing else:
{
  "suggestions": [
    {"label": "...", "description": "...", "key_themes": ["...", "..."], "confidence": 0.0},
    {"label": "...", "description": "...", "key_themes": ["...", "..."], "confidence": 0.0},
    {"label": "...", "description": "...", "key_themes": ["...", "..."], "confidence": 0.0}
  ]
}

Representative boats:
"""


def _format_members_for_prompt(members: list[ClusterMemberInput], limit: int = 12) -> str:
    lines = []
    for i, m in enumerate(members[:limit], start=1):
        parts: list[str] = []
        if m.year:
            parts.append(str(m.year))
        if m.make:
            parts.append(m.make)
        if m.model:
            parts.append(m.model)
        if m.length:
            parts.append(f"{m.length:.0f}ft")
        if m.price:
            parts.append(f"${m.price:,.0f}")
        lines.append(f"  {i}. {' '.join(parts) if parts else (m.title or m.item_id)}")
    return "\n".join(lines)


@router.post("/clusters/suggest-label", response_model=SuggestLabelResponse)
async def suggest_label(request: SuggestLabelRequest) -> SuggestLabelResponse:
    """Generate 3 LLM-backed label suggestions for a cluster.

    Pure read; never writes to clustering or admin state. The .NET side
    surfaces these as picker options on the relabel form; admin picks
    one (or writes their own).
    """
    if not request.representative_items:
        raise HTTPException(status_code=400, detail="representative_items must be non-empty")

    # Lazy import to keep API module lightweight when LLM is disabled.
    from api.llm.prompt_templates import _chat_simple

    prompt_body = _SUGGEST_LABEL_PROMPT + _format_members_for_prompt(request.representative_items)
    if request.algorithm:
        prompt_body += f"\n\nClustering algorithm: {request.algorithm}"
    if request.market_category:
        prompt_body += f"\nMarket category hint: {request.market_category}"

    try:
        resp = await _chat_simple(
            prompt=prompt_body,
            max_tokens=512,
            temperature=0.4,
            model=None,  # let the router pick the default
            operation_type="cluster_suggest_label",
        )
    except Exception as exc:
        logger.error("LLM suggest-label call failed: %s", exc, exc_info=True)
        raise HTTPException(status_code=502, detail=f"LLM call failed: {exc}") from exc

    text = (resp.content or "").strip()
    if not text:
        raise HTTPException(
            status_code=502,
            detail="LLM returned empty response (likely max_tokens exhausted by reasoning tags)",
        )

    repair = parse_llm_json(text)
    parsed = repair.data if getattr(repair, "success", False) else None
    if not isinstance(parsed, dict) or "suggestions" not in parsed:
        logger.warning(
            "suggest-label LLM returned non-dict / missing suggestions: %r (parser=%s)",
            text[:200],
            getattr(repair, "method_used", "?"),
        )
        raise HTTPException(
            status_code=502,
            detail="LLM response did not contain a 'suggestions' array",
        )

    suggestions: list[LabelSuggestion] = []
    for raw in parsed.get("suggestions") or []:
        if not isinstance(raw, dict):
            continue
        try:
            label = str(raw.get("label", "")).strip()
            desc = str(raw.get("description", "")).strip()
            themes_raw = raw.get("key_themes") or []
            themes = [str(t).strip().lower() for t in themes_raw if str(t).strip()][:6]
            confidence = float(raw.get("confidence", 0.5))
            if not label:
                continue
            suggestions.append(LabelSuggestion(
                label=label[:200],
                description=desc[:300],
                key_themes=themes,
                confidence=max(0.0, min(1.0, confidence)),
            ))
        except (TypeError, ValueError) as parse_exc:
            logger.debug("Skipping malformed suggestion %r: %s", raw, parse_exc)

    if not suggestions:
        raise HTTPException(
            status_code=502,
            detail="LLM returned no parseable suggestions",
        )

    return SuggestLabelResponse(cluster_key=request.cluster_key, suggestions=suggestions[:3])


# ─── 2. Quality (true per-item silhouette) ──────────────────────────────


class ClusterQualityRequest(BaseModel):
    cluster_key: str
    members: list[ClusterMemberInput] = Field(default_factory=list, max_length=5000)
    # Optional second-cluster sample so silhouette_samples has nearest-other
    # distances; if omitted we fall back to per-item distance from centroid.
    other_members: list[ClusterMemberInput] = Field(default_factory=list, max_length=5000)


class ItemSilhouette(BaseModel):
    item_id: str
    silhouette: float
    distance_from_centroid: float


class ClusterQualityResponse(BaseModel):
    cluster_key: str
    member_count: int
    mean_silhouette: float | None
    items: list[ItemSilhouette]


@router.post("/clusters/quality", response_model=ClusterQualityResponse)
async def cluster_quality(request: ClusterQualityRequest) -> ClusterQualityResponse:
    """Compute true per-item silhouette + distance for a single cluster.

    Replaces the .NET-side similarity-derived approximation. The
    silhouette computation needs at least one other cluster to compare
    against; when `other_members` is empty we fall back to surfacing
    only distance-from-centroid (silhouette undefined).
    """
    if not request.members:
        raise HTTPException(status_code=400, detail="members must be non-empty")

    cluster_embeddings = await _embed_members(request.members)
    centroid = cluster_embeddings.mean(axis=0)
    distances = np.linalg.norm(cluster_embeddings - centroid, axis=1)

    items: list[ItemSilhouette] = []
    mean_silhouette: float | None = None

    if request.other_members and len(request.members) >= 2:
        other_embeddings = await _embed_members(request.other_members)
        all_embeddings = np.vstack([cluster_embeddings, other_embeddings])
        labels = np.array([0] * len(cluster_embeddings) + [1] * len(other_embeddings))
        try:
            scores = silhouette_samples(all_embeddings, labels)
            cluster_scores = scores[: len(cluster_embeddings)]
            mean_silhouette = float(cluster_scores.mean())
            for member, score, dist in zip(request.members, cluster_scores, distances):
                items.append(ItemSilhouette(
                    item_id=member.item_id,
                    silhouette=float(score),
                    distance_from_centroid=float(dist),
                ))
        except ValueError as exc:
            logger.warning("silhouette_samples failed: %s", exc)
            for member, dist in zip(request.members, distances):
                items.append(ItemSilhouette(
                    item_id=member.item_id,
                    silhouette=0.0,
                    distance_from_centroid=float(dist),
                ))
    else:
        # No other cluster supplied — surface 0.0 silhouette but real distance.
        for member, dist in zip(request.members, distances):
            items.append(ItemSilhouette(
                item_id=member.item_id,
                silhouette=0.0,
                distance_from_centroid=float(dist),
            ))

    return ClusterQualityResponse(
        cluster_key=request.cluster_key,
        member_count=len(items),
        mean_silhouette=mean_silhouette,
        items=items,
    )


# ─── 3. Split ───────────────────────────────────────────────────────────


class ClusterSplitRequest(BaseModel):
    cluster_key: str
    members: list[ClusterMemberInput] = Field(..., min_length=2, max_length=5000)
    algorithm: str = "kmeans"
    k: int = Field(default=2, ge=2, le=12)
    random_seed: int = 42


class SubclusterAssignment(BaseModel):
    sub_index: int
    item_id: str
    similarity_to_centroid: float


class ClusterSplitResponse(BaseModel):
    cluster_key: str
    algorithm_used: str
    k: int
    assignments: list[SubclusterAssignment]
    centroid_summaries: list[dict[str, Any]]


_SPLIT_ALGORITHMS = {"kmeans", "hierarchical"}


@router.post("/clusters/split", response_model=ClusterSplitResponse)
async def split_cluster(request: ClusterSplitRequest) -> ClusterSplitResponse:
    """Partition a cluster's members into K sub-clusters.

    Returns the assignment per item plus a centroid summary per sub-cluster.
    .NET caller is responsible for creating the actual SemanticCluster +
    SemanticClusterItem rows from the response.
    """
    algorithm = (request.algorithm or "kmeans").strip().lower()
    if algorithm not in _SPLIT_ALGORITHMS:
        raise HTTPException(
            status_code=400,
            detail=f"algorithm must be one of {sorted(_SPLIT_ALGORITHMS)}",
        )
    if request.k >= len(request.members):
        raise HTTPException(
            status_code=400,
            detail=f"k={request.k} must be < member count {len(request.members)}",
        )

    embeddings = await _embed_members(request.members)

    if algorithm == "kmeans":
        model = KMeans(n_clusters=request.k, n_init=10, random_state=request.random_seed)
        labels = model.fit_predict(embeddings)
        centroids = model.cluster_centers_
    else:  # hierarchical
        model = AgglomerativeClustering(n_clusters=request.k)
        labels = model.fit_predict(embeddings)
        # Compute centroids manually for hierarchical.
        centroids = np.zeros((request.k, embeddings.shape[1]), dtype=np.float32)
        for k_idx in range(request.k):
            mask = labels == k_idx
            if mask.any():
                centroids[k_idx] = embeddings[mask].mean(axis=0)

    assignments: list[SubclusterAssignment] = []
    for member, label, emb in zip(request.members, labels, embeddings):
        centroid = centroids[int(label)]
        # Cosine similarity in [-1, 1] mapped to [0, 1] so the .NET side
        # can persist it on SemanticClusterItem.SimilarityScore directly.
        denom = float(np.linalg.norm(emb) * np.linalg.norm(centroid))
        cos = float(np.dot(emb, centroid) / denom) if denom > 0 else 0.0
        sim = (cos + 1.0) / 2.0
        assignments.append(SubclusterAssignment(
            sub_index=int(label),
            item_id=member.item_id,
            similarity_to_centroid=sim,
        ))

    centroid_summaries: list[dict[str, Any]] = []
    for k_idx in range(request.k):
        members_in = [m for m, lab in zip(request.members, labels) if int(lab) == k_idx]
        prices = [m.price for m in members_in if m.price]
        lengths = [m.length for m in members_in if m.length]
        years = [m.year for m in members_in if m.year]
        centroid_summaries.append({
            "sub_index": k_idx,
            "size": len(members_in),
            "median_price": float(np.median(prices)) if prices else None,
            "median_length": float(np.median(lengths)) if lengths else None,
            "median_year": int(np.median(years)) if years else None,
            "sample_titles": [m.title or m.item_id for m in members_in[:3]],
        })

    return ClusterSplitResponse(
        cluster_key=request.cluster_key,
        algorithm_used=algorithm,
        k=request.k,
        assignments=assignments,
        centroid_summaries=centroid_summaries,
    )


# ─── 4. Centroid recompute + Qdrant resync ──────────────────────────────


class ResyncCentroidRequest(BaseModel):
    cluster_key: str
    members: list[ClusterMemberInput] = Field(..., min_length=1, max_length=5000)
    collection: str = "content_clusters"


class ResyncCentroidResponse(BaseModel):
    cluster_key: str
    centroid_upserted: bool
    members_indexed: int
    members_failed: int
    centroid_dimension: int


def _safe_vector_id(cluster_key: str) -> str:
    """Qdrant accepts UUIDs and 64-bit integers as point ids. Hash the
    cluster_key into a deterministic UUID so the same key always maps to
    the same Qdrant point — critical for idempotent resyncs.
    """
    import hashlib
    import uuid

    digest = hashlib.sha1(cluster_key.encode("utf-8")).hexdigest()
    return str(uuid.UUID(digest[:32]))


@router.post("/clusters/resync-centroid", response_model=ResyncCentroidResponse)
async def resync_centroid(request: ResyncCentroidRequest) -> ResyncCentroidResponse:
    """Recompute a cluster's centroid from its members and upsert it to
    Qdrant alongside the member vectors.

    Used after merge / split / move-items / mark-outlier to keep the
    vector store in sync with the SQL truth.
    """
    if not _shared.semantic_clustering_engine or not _shared.semantic_clustering_engine.vector_service:
        raise HTTPException(status_code=503, detail="vector service not available")

    embeddings = await _embed_members(request.members)
    centroid = embeddings.mean(axis=0)

    vector_service = _shared.semantic_clustering_engine.vector_service
    centroid_id = _safe_vector_id(request.cluster_key)
    centroid_payload = {
        "kind": "cluster_centroid",
        "cluster_key": request.cluster_key,
        "member_count": len(request.members),
    }

    centroid_ok = await vector_service.store_vector(
        collection_name=request.collection,
        vector_id=centroid_id,
        vector=centroid.tolist(),
        payload=centroid_payload,
    )

    members_indexed = 0
    members_failed = 0
    for member, emb in zip(request.members, embeddings):
        member_vid = _safe_vector_id(f"{request.cluster_key}::{member.item_id}")
        ok = await vector_service.store_vector(
            collection_name=request.collection,
            vector_id=member_vid,
            vector=emb.tolist(),
            payload={
                "kind": "cluster_member",
                "cluster_key": request.cluster_key,
                "item_id": member.item_id,
                "title": member.title or "",
            },
        )
        if ok:
            members_indexed += 1
        else:
            members_failed += 1

    return ResyncCentroidResponse(
        cluster_key=request.cluster_key,
        centroid_upserted=bool(centroid_ok),
        members_indexed=members_indexed,
        members_failed=members_failed,
        centroid_dimension=int(embeddings.shape[1]),
    )
