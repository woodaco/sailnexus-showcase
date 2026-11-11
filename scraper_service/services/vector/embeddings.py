"""Embedding lookup + search-text construction helpers for VectorService.

Owns the single embedding code path (transport.embed) and the helpers
that build searchable text strings for each domain (listings, atlas
codex, boat specs). Also owns the embedding-server health probe.
Implemented as a mixin so methods continue to operate against the
``VectorService`` instance state (``self.embedding_model``,
``self.llm_base_url`` etc).
"""

import asyncio
import logging
import time
from typing import Dict, List, Optional, Any

import httpx

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from config import health_status as hs_values
from transport.http_pool import HttpClientKind, get_client
from utils.resilience import RequestContext


class EmbeddingsMixin:
    """Embedding generation + search-text builders + embedding health."""

    async def _test_llm_embeddings(self) -> bool:
        """Test that LLM embedding endpoint works and returns correct dimensions."""
        max_attempts = 3
        retry_delay = 5.0

        from config.service_timeouts import get_service_timeouts

        embedding_test_timeout = get_service_timeouts().qdrant_operation_seconds
        for attempt in range(1, max_attempts + 1):
            try:
                test_embedding = await asyncio.wait_for(
                    self._get_embedding("test query for dimension check"),
                    timeout=embedding_test_timeout,
                )

                if test_embedding is None:
                    if attempt < max_attempts:
                        logger.info(
                            "Embedding test returned None (attempt %d/%d), retrying in %.0fs...",
                            attempt, max_attempts, retry_delay
                        )
                        await asyncio.sleep(retry_delay)
                        continue
                    logger.warning("Embedding test returned None after %d attempts", max_attempts)
                    return False

                actual_dim = len(test_embedding)

                if actual_dim < 10:
                    if attempt < max_attempts:
                        logger.warning(
                            "LLM embedding test returned suspiciously small dimension %d "
                            "(expected ~%d, attempt %d/%d). The embedding model '%s' may not be "
                            "loaded yet. Retrying in %.0fs...",
                            actual_dim, self.embedding_dimension, attempt, max_attempts,
                            self.embedding_model, retry_delay
                        )
                        await asyncio.sleep(retry_delay)
                        continue
                    logger.warning(
                        "LLM embedding test returned suspiciously small dimension %d "
                        "(expected ~%d) after %d attempts. Keeping configured dimension.",
                        actual_dim, self.embedding_dimension, max_attempts
                    )
                    return False

                # Valid dimension received
                if actual_dim != self.embedding_dimension:
                    logger.info(
                        "Embedding dimension auto-detected: %d (configured: %d). Updating.",
                        actual_dim, self.embedding_dimension
                    )
                    self.embedding_dimension = actual_dim

                logger.info(
                    "Embedding test passed: model=%s, dimension=%d",
                    self.embedding_model, actual_dim
                )
                return True

            except asyncio.TimeoutError:
                if attempt < max_attempts:
                    logger.warning(
                        "Embedding test timed out (attempt %d/%d), retrying in %.0fs...",
                        attempt, max_attempts, retry_delay
                    )
                    await asyncio.sleep(retry_delay)
                    continue
                logger.warning("Embedding test timed out after %d attempts", max_attempts)
                return False
            except Exception as e:
                if attempt < max_attempts:
                    logger.warning(
                        "Embedding test failed (attempt %d/%d): %s. Retrying in %.0fs...",
                        attempt, max_attempts, e, retry_delay
                    )
                    await asyncio.sleep(retry_delay)
                    continue
                logger.error("LLM embedding model not available after %d attempts: %s", max_attempts, e)
                return False

        return False

    async def _log_available_models(self) -> None:
        """Query the LLM server for installed models and log actionable guidance."""
        try:
            base = (self.llm_base_url or "").rstrip("/")
            if not base:
                return
            client = get_client(HttpClientKind.Internal)
            resp = await client.get(
                f"{base}/v1/models",
                timeout=httpx.Timeout(connect=5.0, read=5.0, write=5.0, pool=5.0),
            )
            if resp.status_code == 200:
                models = [m.get('id', '') for m in resp.json().get('data', [])]
                logger.error(
                    f"Embedding model '{self.embedding_model}' is NOT loaded on the LLM server. "
                    f"Loaded models: {models}. "
                    f"Fix: load '{self.embedding_model}' in your LLM server or change the "
                    f"embedding model in Admin > LLM Configuration."
                )
        except Exception as e:
            logger.debug(f"Embedding model validation check failed: {e}")

    # Note: dynamic chain building is now the router's job (it handles
    # the eligible-worker selection internally). The legacy
    # ``_build_dynamic_embedding_route_chain`` was deleted in the router
    # refactor — the router's worker registry is the canonical source.

    async def _get_embedding(self, text: str) -> Optional[List[float]]:
        """Return a dense embedding vector for ``text`` via the transport stack.

        Single path for every embedding call in the service. The transport
        (``get_transport().embed(req)``) flows through the complete
        middleware chain — ``LoggingMiddleware`` (full audit log per
        call), ``CachingMiddleware`` (response dedup), ``LlmRouter``
        (per-server queueing, failover, capability filtering), and
        ``LocalLlmTransport._execute_embed`` (server-type-aware payload +
        endpoint selection). Cloud-provider fallback also lives in the
        composite transport.

        There is no second path. No direct-HTTP fallback. No local
        endpoint-probing cache. No in-process response dict cache
        (``CachingMiddleware`` already handles that). No resilient-
        executor wrapper around this — retries and circuit-breaking are
        the router's job.
        """
        if not text or not text.strip():
            return None

        from transport import EmbedRequest, TokenBudget, get_transport

        try:
            transport = get_transport()
        except Exception as exc:
            logger.warning("transport unavailable for embedding: %s", exc)
            return None

        # Embeddings don't consume the token budget; the transport layer
        # ignores it on the embed path.
        req = EmbedRequest(
            texts=[text],
            model=self.embedding_model,
            budget=TokenBudget(
                context_window=8192,
                response_tokens=0,
                prompt_overhead=0,
                content_tokens=8192,
                safety_margin=0,
            ),
            operation_type="embedding",
        )

        try:
            vectors = await transport.embed(req)
        except Exception as exc:
            correlation_id = RequestContext.get_correlation_id()
            logger.warning(
                "[%s] embedding failed (model=%s): %s",
                correlation_id, self.embedding_model, exc,
            )
            return None

        if not vectors:
            return None
        return vectors[0]

    async def get_embedding(self, text: str) -> Optional[List[float]]:
        """Get embedding for text (public wrapper for _get_embedding)"""
        return await self._get_embedding(text)

    # ── Search-text builders ────────────────────────────────────────────

    def _create_listing_search_text(self, listing_data: Dict[str, Any]) -> str:
        """Create searchable text from listing data"""
        parts = []

        # Key fields
        if listing_data.get('make'):
            parts.append(f"Make: {listing_data['make']}")
        if listing_data.get('model'):
            parts.append(f"Model: {listing_data['model']}")
        if listing_data.get('year'):
            parts.append(f"Year: {listing_data['year']}")
        if listing_data.get('boat_type'):
            parts.append(f"Type: {listing_data['boat_type']}")
        if listing_data.get('location'):
            parts.append(f"Location: {listing_data['location']}")

        # Description
        if listing_data.get('description'):
            parts.append(f"Description: {listing_data['description'][:500]}")  # Limit length

        # Specifications
        specs = ['length_overall', 'beam', 'draft', 'displacement', 'engine_type', 'fuel_type']
        for spec in specs:
            if listing_data.get(spec):
                parts.append(f"{spec.replace('_', ' ').title()}: {listing_data[spec]}")

        return " ".join(parts)

    def _create_spec_search_text(self, spec_data: Dict[str, Any]) -> str:
        """Create searchable text from specification data"""
        parts = []

        # Basic info
        if spec_data.get('make'):
            parts.append(f"Make: {spec_data['make']}")
        if spec_data.get('model'):
            parts.append(f"Model: {spec_data['model']}")
        if spec_data.get('year'):
            parts.append(f"Year: {spec_data['year']}")

        # All specifications
        for key, value in spec_data.items():
            if key not in ['make', 'model', 'year'] and value:
                parts.append(f"{key.replace('_', ' ').title()}: {value}")

        return " ".join(parts)

    def _create_atlas_search_text(self, entry_data: Dict[str, Any]) -> str:
        """Build searchable text from an atlas codex entry for embedding."""
        parts = []

        title = entry_data.get('title', '')
        if title:
            parts.append(f"Title: {title}")

        subtitle = entry_data.get('subtitle', '')
        if subtitle:
            parts.append(f"Subtitle: {subtitle}")

        summary = entry_data.get('summary', '')
        if summary:
            parts.append(f"Summary: {summary}")

        body = entry_data.get('body', '')
        if body:
            # Truncate body to first 1500 chars to stay within embedding model limits
            parts.append(f"Content: {body[:1500]}")

        pillar = entry_data.get('pillar_slug', '')
        if pillar:
            parts.append(f"Pillar: {pillar}")

        topic = entry_data.get('topic_slug', '')
        if topic:
            parts.append(f"Topic: {topic}")

        tags = entry_data.get('tags_json', '')
        if tags:
            parts.append(f"Tags: {tags}")

        return " ".join(parts) if parts else "atlas entry"

    # ── Embedding service health ────────────────────────────────────────

    async def embedding_health_check(self, timeout_seconds: float = 15.0) -> Dict[str, Any]:
        """Check health of embedding service specifically.

        Args:
        timeout_seconds: Max time for embedding test. Default 15s to fail fast
        when primary GPU server is busy (prevents 110s+ hangs).
        """
        try:
            start_time = time.time()

            # Test with a simple embedding, wrapped in a timeout
            test_text = "health check test"
            try:
                test_result = await asyncio.wait_for(
                    self._get_embedding(test_text),
                    timeout=timeout_seconds
                )
            except asyncio.TimeoutError:
                elapsed_ms = int((time.time() - start_time) * 1000)
                return {
                    "status": hs_values.Unhealthy,
                    "model_loaded": False,
                    "model_name": self.embedding_model,
                    "llm_url": self.llm_base_url,
                    "error": f"Embedding generation timed out after {timeout_seconds}s",
                    "response_time_ms": elapsed_ms
                }

            elapsed_ms = int((time.time() - start_time) * 1000)

            if test_result:
                return {
                    "status": hs_values.Healthy,
                    "model_loaded": True,
                    "model_name": self.embedding_model,
                    "embedding_dimensions": len(test_result),
                    "llm_url": self.llm_base_url,
                    "timeout_seconds": self.embedding_timeout_seconds,
                    "response_time_ms": elapsed_ms
                }
            else:
                return {
                    "status": hs_values.Unhealthy,
                    "model_loaded": False,
                    "model_name": self.embedding_model,
                    "llm_url": self.llm_base_url,
                    "error": "Embedding generation returned no result",
                    "response_time_ms": elapsed_ms
                }
        except Exception as e:
            # Intentional: health check must catch all errors to report status
            return {
                "status": hs_values.Unhealthy,
                "model_loaded": False,
                "model_name": self.embedding_model,
                "llm_url": self.llm_base_url,
                "error": str(e)
            }
