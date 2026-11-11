"""
Atlas Codex API Routes — Embedding, Indexing, and Bosun RAG Q&A

Provides endpoints for:
- Batch embedding atlas codex entries into Qdrant
- Deleting entries from the vector index
- Index health/stats
- "Ask the Bosun" RAG endpoint (retrieve + LLM generate)
"""

import logging
from datetime import datetime, timezone
from typing import Dict, List, Any

from fastapi import APIRouter, HTTPException
from pydantic import BaseModel, Field

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from config import get_config

router = APIRouter(prefix="/api/v1/semantic", tags=["Atlas"])


# Request / Response Models

class EmbedAtlasEntriesRequest(BaseModel):
    """Batch embed atlas codex entries into the vector database."""
    entries: List[Dict[str, Any]] = Field(max_length=200, description="List of codex entry dicts to embed (cap 200)")
    chunk_size: int = Field(default=5, ge=1, le=20)


class BosunAskRequest(BaseModel):
    """Ask the Bosun a sailing question."""
    question: str = Field(min_length=1, max_length=2000, description="The user's question")
    max_citations: int = Field(default=5, ge=1, le=10)


# Helpers

async def _get_vector_service():
    """Get the initialized vector service instance.

    If the vector service exists but isn't initialized yet (boot-time init
    skipped because Qdrant wasn't reachable, or main process lifecycle
    hasn't reached vector init), trigger a one-shot initialize here so
    the first atlas-indexing call doesn't 503. ``initialize()`` is
    idempotent and internally falls back to in-memory mode if Qdrant is
    still unreachable, so this is safe to call repeatedly.
    """
    from services.vector_service import get_vector_service
    vs = get_vector_service()
    if vs and vs.is_initialized:
        return vs
    if vs:
        try:
            ok = await vs.initialize()
            if ok and vs.is_initialized:
                logger.info(
                    "Vector service lazy-initialized on first atlas request (mode=%s)",
                    vs.mode,
                )
                return vs
        except Exception as exc:
            logger.warning("Vector service lazy-init failed: %s", exc)
    # Last-ditch: try via semantic service
    try:
        from api.semantic_routes import semantic_service
        if semantic_service and hasattr(semantic_service, 'vector_service') and semantic_service.vector_service:
            return semantic_service.vector_service
    except Exception as exc:
        logger.debug("semantic-service vector_service fallback failed: %s", exc)
    return None


# Embedding Endpoints

@router.post("/embed-atlas-entries")
async def embed_atlas_entries(request: EmbedAtlasEntriesRequest) -> Dict[str, Any]:
    """
    Batch embed atlas codex entries into the vector database.
    Called by .NET AtlasIndexingService after codex entry publish/update.
    """
    try:
        vector_service = await _get_vector_service()
        if not vector_service:
            raise HTTPException(status_code=503, detail="Vector service not initialized")

        logger.info(f"Embedding {len(request.entries)} atlas entries (chunk_size={request.chunk_size})")

        result = await vector_service.batch_store_atlas_embeddings(
            entries=request.entries,
            chunk_size=request.chunk_size
        )

        return {
            'success': True,
            'data': result,
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Atlas batch embedding failed: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.delete("/embed-atlas-entries/{entry_id}")
async def delete_atlas_entry_embedding(entry_id: int) -> Dict[str, Any]:
    """Delete a single atlas entry from the vector index."""
    try:
        vector_service = await _get_vector_service()
        if not vector_service:
            raise HTTPException(status_code=503, detail="Vector service not initialized")

        success = await vector_service.delete_atlas_entry_embedding(entry_id)

        return {
            'success': success,
            'data': {'entry_id': entry_id, 'deleted': success},
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Delete atlas entry embedding failed for id={entry_id}: {e}")
        raise HTTPException(status_code=500, detail="Internal server error")


@router.get("/atlas-index-stats")
async def get_atlas_index_stats() -> Dict[str, Any]:
    """Return stats about the atlas_codex vector collection."""
    try:
        vector_service = await _get_vector_service()
        if not vector_service:
            return {
                'success': False,
                'data': {'status': 'uninitialized'},
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

        collection_name = vector_service.collections.get('atlas_codex', 'atlas_codex_embeddings')
        collection_info = await vector_service.get_collection_info(collection_name)

        return {
            'success': True,
            'data': {
                'collection': collection_name,
                'point_count': collection_info.get('points_count', 0),
                'vector_size': collection_info.get('vector_size'),
                'distance': str(collection_info.get('distance', '')),
                'status': str(collection_info.get('status', '')),
                'embedding_model': getattr(vector_service, 'embedding_model', None),
                'embedding_dimension': getattr(vector_service, 'embedding_dimension', None),
            },
            'timestamp': datetime.now(timezone.utc).isoformat()
        }

    except Exception as e:
        logger.error(f"Atlas index stats request failed: {e}")
        return {
            'success': False,
            'data': {'status': 'error', 'error': str(e)},
            'timestamp': datetime.now(timezone.utc).isoformat()
        }


# Bosun RAG Endpoint

_BOSUN_SYSTEM_PROMPT = """You are the Bosun, a knowledgeable and seasoned sailing instructor aboard the training vessel Nexus. You answer sailors' questions using the reference material provided below.

Rules:
- Answer using ONLY information from the Reference Material. Do not invent facts.
- If the material doesn't cover the question, say so honestly: "The atlas doesn't have a chapter on that yet."
- Be clear, concise, and practical. Use nautical terminology where appropriate.
- When citing information, mention the entry title naturally (e.g., "As covered in the Bowline Knot chapter...").
- Keep answers to 2-4 paragraphs unless the question warrants more detail.
- Do NOT use markdown headers or bullet lists unless the answer genuinely needs structure."""


def _build_rag_prompt(question: str, entries: List[Dict[str, Any]]) -> str:
    """Build the RAG prompt from retrieved atlas entries."""
    context_parts = []
    for i, entry in enumerate(entries, 1):
        title = entry.get('title', 'Untitled')
        summary = entry.get('summary', '')
        body = entry.get('body', '')
        # Use summary + truncated body for context
        content = summary
        if body:
            body_preview = body[:800].strip()
            if body_preview:
                content = f"{summary}\n\n{body_preview}"
                if len(body) > 800:
                    content += "..."

        context_parts.append(f"### {i}. {title}\n{content}")

    reference_block = "\n\n".join(context_parts) if context_parts else "(No matching entries found in the atlas.)"

    return f"""{_BOSUN_SYSTEM_PROMPT}

    ## Reference Material

    {reference_block}

    ## Sailor's Question

    {question}"""


@router.post("/bosun/ask")
async def bosun_ask(request: BosunAskRequest) -> Dict[str, Any]:
    """
    Ask the Bosun — RAG Q&A over the atlas codex.

    1. Embeds the question with nomic-embed-text
    2. Searches the atlas_codex Qdrant collection for top-K similar entries
    3. Builds a RAG prompt with retrieved context
    4. Calls the local LLM for a natural-language answer
    5. Returns answer + citations
    """
    question = request.question.strip()

    # --- Step 1–2: Vector retrieval ---
    vector_service = await _get_vector_service()
    retrieved_entries: List[Dict[str, Any]] = []

    if vector_service:
        try:
            retrieved_entries = await vector_service.find_similar_atlas_entries(
                query_text=question,
                limit=request.max_citations,
            )
        except Exception as e:
            logger.warning(f"Bosun vector search failed, continuing without context: {e}")

    # --- Step 3: Build RAG prompt ---
    prompt = _build_rag_prompt(question, retrieved_entries)

    # --- Step 4: LLM generation ---
    try:
        from transport import ChatRequest, TokenBudget, get_transport

        llm_cfg = get_config().llm

        # Build a TokenBudget from the current DB-loaded LLM config.
        cw = llm_cfg.context_window_size or 32768
        nr = 800
        prompt_overhead = 2000
        safety_margin = 256
        content = max(1, cw - nr - prompt_overhead - safety_margin)
        budget = TokenBudget(
            context_window=cw,
            response_tokens=nr,
            prompt_overhead=prompt_overhead,
            content_tokens=content,
            safety_margin=safety_margin,
        )

        resp = await get_transport().chat(ChatRequest(
            messages=[{"role": "user", "content": prompt}],
            model=llm_cfg.model_name or "",
            budget=budget,
            operation_type="bosun_rag",
            temperature=0.4,
            max_tokens=800,
        ))

        if resp.error:
            raise RuntimeError(resp.error)

        answer_text = (resp.content or "").strip()
        if not answer_text:
            answer_text = "The Bosun couldn't formulate an answer. Try rephrasing your question."

    except Exception as e:
        logger.error(f"Bosun LLM generation failed: {e}")
        # Return retrieved entries as citations even if LLM fails
        if retrieved_entries:
            top = retrieved_entries[0]
            answer_text = (
                f"The LLM is currently unavailable, but the most relevant atlas chapter is "
                f"**{top['title']}**: {top.get('summary', '')}"
            )
        else:
            raise HTTPException(
                status_code=503,
                detail="Both the LLM and vector search are unavailable."
            )

    # --- Step 5: Build citations ---
    citations = []
    for entry in retrieved_entries:
        citations.append({
            'entry_id': entry.get('entry_id'),
            'slug': entry.get('slug', ''),
            'title': entry.get('title', ''),
            'summary': entry.get('summary', ''),
            'relevance_score': round(entry.get('similarity_score', 0), 4),
        })

    return {
        'success': True,
        'data': {
            'question': question,
            'answer': answer_text,
            'citations': citations,
        },
        'timestamp': datetime.now(timezone.utc).isoformat()
    }
