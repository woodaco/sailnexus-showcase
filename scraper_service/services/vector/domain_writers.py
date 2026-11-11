"""Domain-specific embedding store / find operations.

Per-data-type adapters (listings, atlas codex entries, boat specs, URL
patterns, extraction patterns) layered on top of the generic
``store_vector`` / ``search_similar_vectors`` primitives. Implemented as
a mixin so each method continues to operate against the
``VectorService`` instance state (``self.collections``, ``self._mode``
etc).
"""

import asyncio
import hashlib
import logging
from typing import Dict, List, Optional, Any
from datetime import datetime, timezone

import httpx

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from utils.data_utils import extract_domain
from config import get_config


class DomainWritersMixin:
    """Per-domain store/find adapters on top of the generic vector ops."""

    # ── Sailboat listings ───────────────────────────────────────────────

    async def batch_store_listing_embeddings(self, listings: List[Dict[str, Any]], chunk_size: int = 10) -> Dict[str, Any]:
        """Batch store multiple listing embeddings, processing in chunks via asyncio.gather.

        Each listing dict MAY include a ``listing_id`` (int) key. When present, it becomes the
        Qdrant point ID so the .NET backend can look up, delete, and join results by listing_id.
        When absent, a URL hash is used as the point ID (legacy path for pattern learning)."""
        total = len(listings)
        success_count = 0
        fail_count = 0
        errors = []

        for i in range(0, total, chunk_size):
            chunk = listings[i:i + chunk_size]
            tasks = []
            for listing in chunk:
                url = listing.get('source_url', listing.get('url', f"listing_{listing.get('id', 'unknown')}"))
                # Pull listing_id if caller provided it (preferred path for .NET backend writes)
                listing_id = listing.get('listing_id')
                if listing_id is None:
                    # Legacy fallback: allow callers that used 'id' as the listing identifier
                    listing_id = listing.get('id')
                try:
                    listing_id = int(listing_id) if listing_id is not None else None
                except (TypeError, ValueError):
                    listing_id = None
                tasks.append(self.store_listing_embedding(listing, url, listing_id=listing_id))

            results = await asyncio.gather(*tasks, return_exceptions=True)
            for j, result in enumerate(results):
                if isinstance(result, Exception):
                    fail_count += 1
                    errors.append(str(result))
                    logger.error(f"Batch embedding error for listing {i + j}: {result}")
                elif result:
                    success_count += 1
                else:
                    fail_count += 1

            logger.info(f"Batch embedding progress: {min(i + chunk_size, total)}/{total} processed")

        logger.info(f"Batch embedding complete: {success_count} succeeded, {fail_count} failed out of {total}")
        return {
            'total': total,
            'success_count': success_count,
            'fail_count': fail_count,
            'errors': errors[:10]  # Limit error list
        }

    async def store_listing_embedding(
        self,
        listing_data: Dict[str, Any],
        url: str,
        listing_id: Optional[int] = None
    ) -> bool:
        """Store sailboat listing with embedding for semantic search.

        When ``listing_id`` is provided, it is used as the stable Qdrant point ID so the
        .NET backend can upsert/delete by listing_id and join search results by integer key.
        Otherwise the URL hash is used (legacy path for pattern-learning writes that don't
        have a backend listing row)."""
        try:
            # Create searchable text from listing data
            searchable_text = self._create_listing_search_text(listing_data)

            # Get embedding
            embedding = await self._get_embedding(searchable_text)
            if not embedding:
                logger.warning(f"Could not generate embedding for listing: {url}")
                return False

            # Point ID: prefer explicit listing_id (stable integer key for .NET joins),
            # fall back to URL hash for legacy callers without a backend row.
            if listing_id is not None:
                point_id: Any = listing_id
            else:
                point_id = hashlib.md5(url.encode()).hexdigest()

            payload = {
                'listing_id': listing_id,  # Explicit top-level int (nullable) for filter + join
                'url': url,
                'listing_data': listing_data,
                'searchable_text': searchable_text,
                'data_type': 'sailboat_listing',
                'created_at': datetime.now(timezone.utc).isoformat(),
                'title': listing_data.get('title', ''),
                'make': listing_data.get('make', ''),
                'model': listing_data.get('model', ''),
                'year': listing_data.get('year'),
                'price': listing_data.get('price'),
                'length_overall': listing_data.get('length_overall'),
                'location': listing_data.get('location', ''),
                'city': listing_data.get('city', ''),
                'state': listing_data.get('state', ''),
                'country': listing_data.get('country', ''),
                'hull_material': listing_data.get('hull_material', ''),
                'rig_type': listing_data.get('rig_type', ''),
                'condition': listing_data.get('condition', ''),
                'boat_type': listing_data.get('boat_type', ''),
                'image_url': listing_data.get('image_url') or listing_data.get('main_image_url', '')
            }

            success = await self.store_vector(
                collection_name=self.collections['sailboat_listings'],
                vector_id=point_id,
                vector=embedding,
                payload=payload
            )

            if success:
                logger.debug(f"Stored listing embedding: id={listing_id} {listing_data.get('make', '')} {listing_data.get('model', '')}")

            return success

        except (ValueError, KeyError, TypeError, ConnectionError, httpx.HTTPError) as e:
            logger.error(f"Failed to store listing embedding: {e}")
            return False

    async def delete_listing_embedding(self, listing_id: int) -> bool:
        """Delete a single listing from the sailboat_listings Qdrant collection by listing_id.

        Called by the .NET backend when a listing is soft-deleted or deactivated, so search
        results don't include stale boats. Idempotent: returns True even if the point
        doesn't exist (nothing to delete is success)."""
        try:
            collection_name = self.collections.get('sailboat_listings', 'sailboat_listings_embeddings')

            if self._mode == 'qdrant' and self.qdrant_client:
                from qdrant_client.models import PointIdsList
                await self.qdrant_client.delete(
                    collection_name=collection_name,
                    points_selector=PointIdsList(points=[listing_id])
                )
                logger.debug(f"Deleted listing embedding id={listing_id} from Qdrant")
                return True

            elif self._mode == 'memory' and self.memory_service:
                # In-memory fallback: no stable delete API, so we no-op
                logger.debug(f"delete_listing_embedding called in memory mode (no-op) id={listing_id}")
                return True

            return False
        except (ConnectionError, httpx.HTTPError, ValueError, KeyError, AttributeError) as e:
            logger.error(f"Failed to delete listing embedding id={listing_id}: {e}")
            return False

    async def find_similar_listings(self, query_text: str, limit: int = 10, filters: Dict[str, Any] = None) -> List[Dict[str, Any]]:
        """Find similar sailboat listings using vector search"""
        try:
            # Get embedding for query
            query_embedding = await self._get_embedding(query_text)
            if not query_embedding:
                logger.warning(f"Could not generate embedding for query: {query_text}")
                return []

            normalized_filters: Dict[str, Any] = {}
            if filters:
                for key, value in filters.items():
                    if key in ['make', 'model', 'location', 'boat_type'] and value:
                        normalized_filters[key] = value
                    elif key == 'min_price' and value:
                        normalized_filters['price'] = {'gte': value}
                    elif key == 'max_price' and value:
                        if 'price' in normalized_filters and isinstance(normalized_filters['price'], dict):
                            normalized_filters['price']['lte'] = value
                        else:
                            normalized_filters['price'] = {'lte': value}
                    elif key == 'min_year' and value:
                        normalized_filters['year'] = {'gte': value}

            search_results = await self.search_similar_vectors(
                collection_name=self.collections['sailboat_listings'],
                query_vector=query_embedding,
                limit=limit,
                filters=normalized_filters
            )

            # Format results
            results = []
            for result in search_results:
                listing = {
                    'listing_data': result['payload'].get('listing_data', {}),
                    'url': result['payload'].get('url', ''),
                    'similarity_score': result['score'],
                    'searchable_text': result['payload'].get('searchable_text', ''),
                    'created_at': result['payload'].get('created_at', '')
                }
                results.append(listing)

            logger.info(f"Found {len(results)} similar listings for query: {query_text}")
            return results

        except (ValueError, KeyError, TypeError, ConnectionError, httpx.HTTPError) as e:
            logger.error(f"Failed to find similar listings: {e}")
            return []

    # ── Atlas codex ─────────────────────────────────────────────────────

    async def store_atlas_entry_embedding(self, entry_data: Dict[str, Any]) -> bool:
        """Store an atlas codex entry with embedding for semantic search.

        Raises on failure so the batch caller can capture the exact reason in
        its errors list (rather than swallowing into a silent False).
        """
        entry_id = entry_data.get('entry_id')
        if entry_id is None:
            raise ValueError("entry_id is required")

        searchable_text = self._create_atlas_search_text(entry_data)

        embedding = await self._get_embedding(searchable_text)
        if not embedding:
            raise RuntimeError(
                f"Embedding generation returned None for atlas entry {entry_id} "
                f"(text length={len(searchable_text)})"
            )

        payload = {
            'entry_id': int(entry_id),
            'slug': entry_data.get('slug', ''),
            'title': entry_data.get('title', ''),
            'subtitle': entry_data.get('subtitle', ''),
            'summary': entry_data.get('summary', ''),
            'body': entry_data.get('body', ''),
            'pillar_slug': entry_data.get('pillar_slug', ''),
            'topic_slug': entry_data.get('topic_slug', ''),
            'difficulty': entry_data.get('difficulty'),
            'tags_json': entry_data.get('tags_json', ''),
            'searchable_text': searchable_text,
            'data_type': 'atlas_codex_entry',
            'created_at': datetime.now(timezone.utc).isoformat(),
        }

        success = await self.store_vector(
            collection_name=self.collections['atlas_codex'],
            vector_id=int(entry_id),
            vector=embedding,
            payload=payload
        )

        if not success:
            raise RuntimeError(
                f"store_vector returned False for atlas entry {entry_id} "
                f"(collection={self.collections['atlas_codex']}, "
                f"mode={self._mode}, embedding_dim={len(embedding)})"
            )

        logger.info(f"Stored atlas entry embedding: id={entry_id} {entry_data.get('title', '')}")
        return True

    async def batch_store_atlas_embeddings(self, entries: List[Dict[str, Any]], chunk_size: int = 5) -> Dict[str, Any]:
        """Batch store atlas codex entry embeddings, processing in chunks.

        Returns a per-id ``results`` map alongside the aggregate counters so
        callers can stamp ``LastIndexedAt`` only for the entry_ids that
        actually succeeded (instead of relying on positional ordering, which
        breaks the moment one entry in the middle of the batch fails).
        """
        total = len(entries)
        success_count = 0
        fail_count = 0
        errors: List[str] = []
        results: Dict[str, bool] = {}

        for i in range(0, total, chunk_size):
            chunk = entries[i:i + chunk_size]
            tasks = [self.store_atlas_entry_embedding(entry) for entry in chunk]

            chunk_results = await asyncio.gather(*tasks, return_exceptions=True)
            for j, result in enumerate(chunk_results):
                entry_id = chunk[j].get('entry_id')
                key = str(entry_id) if entry_id is not None else f"__missing_id_{i + j}__"

                if isinstance(result, Exception):
                    fail_count += 1
                    err_msg = f"{type(result).__name__}: {result}"
                    errors.append(err_msg)
                    results[key] = False
                    logger.error(
                        f"Batch atlas embedding error for entry index {i + j} "
                        f"(entry_id={entry_id}): {err_msg}"
                    )
                elif result:
                    success_count += 1
                    results[key] = True
                else:
                    fail_count += 1
                    errors.append("store_atlas_entry_embedding returned False")
                    results[key] = False

            logger.info(f"Atlas batch embedding progress: {min(i + chunk_size, total)}/{total}")

        logger.info(f"Atlas batch embedding complete: {success_count}/{total} succeeded")
        return {
            'total': total,
            'success_count': success_count,
            'fail_count': fail_count,
            'errors': errors[:10],
            # Map of entry_id (string-keyed for JSON safety) → bool success.
            # Consumed by .NET IndexBatchNowAsync to stamp per-id success
            # rather than all-or-nothing (W9-6).
            'results': results,
        }

    async def delete_atlas_entry_embedding(self, entry_id: int) -> bool:
        """Delete a single atlas entry from the atlas_codex Qdrant collection."""
        try:
            collection_name = self.collections.get('atlas_codex', 'atlas_codex_embeddings')

            if self._mode == 'qdrant' and self.qdrant_client:
                from qdrant_client.models import PointIdsList
                await self.qdrant_client.delete(
                    collection_name=collection_name,
                    points_selector=PointIdsList(points=[entry_id])
                )
                logger.debug(f"Deleted atlas entry embedding id={entry_id} from Qdrant")
                return True

            elif self._mode == 'memory' and self.memory_service:
                logger.debug(f"delete_atlas_entry_embedding called in memory mode (no-op) id={entry_id}")
                return True

            return False
        except (ConnectionError, ValueError, KeyError, AttributeError) as e:
            logger.error(f"Failed to delete atlas entry embedding id={entry_id}: {e}")
            return False

    async def find_similar_atlas_entries(self, query_text: str, limit: int = 5) -> List[Dict[str, Any]]:
        """Find similar atlas codex entries using vector search."""
        try:
            query_embedding = await self._get_embedding(query_text)
            if not query_embedding:
                logger.warning(f"Could not generate embedding for atlas query: {query_text}")
                return []

            search_results = await self.search_similar_vectors(
                collection_name=self.collections['atlas_codex'],
                query_vector=query_embedding,
                limit=limit,
            )

            results = []
            for result in search_results:
                payload = result.get('payload', {})
                results.append({
                    'entry_id': payload.get('entry_id'),
                    'slug': payload.get('slug', ''),
                    'title': payload.get('title', ''),
                    'subtitle': payload.get('subtitle', ''),
                    'summary': payload.get('summary', ''),
                    'body': payload.get('body', ''),
                    'pillar_slug': payload.get('pillar_slug', ''),
                    'topic_slug': payload.get('topic_slug', ''),
                    'difficulty': payload.get('difficulty'),
                    'similarity_score': result.get('score', 0),
                })

            logger.info(f"Found {len(results)} similar atlas entries for query: {query_text[:80]}")
            return results

        except (ValueError, KeyError, TypeError, ConnectionError) as e:
            logger.error(f"Failed to find similar atlas entries: {e}")
            return []

    # ── Boat specs ──────────────────────────────────────────────────────

    async def store_boat_spec_embedding(self, spec_data: Dict[str, Any], boat_id: str) -> bool:
        """Store boat specification with embedding for enrichment"""
        try:
            # Create searchable text from specifications
            searchable_text = self._create_spec_search_text(spec_data)

            # Get embedding
            embedding = await self._get_embedding(searchable_text)
            if not embedding:
                logger.warning(f"Could not generate embedding for boat spec: {boat_id}")
                return False

            # Create payload
            payload = {
                'boat_id': boat_id,
                'spec_data': spec_data,
                'searchable_text': searchable_text,
                'data_type': 'boat_specification',
                'created_at': datetime.now(timezone.utc).isoformat(),
                'make': spec_data.get('make', ''),
                'model': spec_data.get('model', ''),
                'year': spec_data.get('year'),
                'length_overall': spec_data.get('length_overall'),
                'beam': spec_data.get('beam'),
                'displacement': spec_data.get('displacement')
            }

            success = await self.store_vector(
                collection_name=self.collections['boat_specifications'],
                vector_id=boat_id,
                vector=embedding,
                payload=payload
            )

            if success:
                logger.debug(f"Stored boat spec embedding: {spec_data.get('make', '')} {spec_data.get('model', '')}")

            return success

        except (ValueError, KeyError, TypeError, ConnectionError, httpx.HTTPError) as e:
            logger.error(f"Failed to store boat spec embedding: {e}")
            return False

    async def find_boat_specifications(self, make: str, model: str, year: Optional[int] = None) -> List[Dict[str, Any]]:
        """Find boat specifications for enrichment"""
        try:
            # Create search query
            query_parts = [make, model]
            if year:
                query_parts.append(str(year))
            query_text = " ".join(query_parts)

            # Get embedding for query
            query_embedding = await self._get_embedding(query_text)
            if not query_embedding:
                return []

            search_filters: Dict[str, Any] = {
                'make': make,
                'model': model
            }
            if year:
                search_filters['year'] = year

            search_results = await self.search_similar_vectors(
                collection_name=self.collections['boat_specifications'],
                query_vector=query_embedding,
                limit=5,
                filters=search_filters
            )

            # Format results
            results = []
            for result in search_results:
                spec = {
                    'spec_data': result['payload'].get('spec_data', {}),
                    'boat_id': result['payload'].get('boat_id', ''),
                    'similarity_score': result['score'],
                    'created_at': result['payload'].get('created_at', '')
                }
                results.append(spec)

            logger.info(f"Found {len(results)} specifications for {make} {model}")
            return results

        except (ValueError, KeyError, TypeError, ConnectionError, httpx.HTTPError) as e:
            logger.error(f"Failed to find boat specifications: {e}")
            return []

    # ── URL patterns ────────────────────────────────────────────────────

    async def store_url_pattern(self, url: str, content_type: str, success_indicators: List[str]) -> bool:
        """Store successful URL patterns for intelligent discovery"""
        try:
            # Create searchable text from URL and indicators
            searchable_text = f"URL: {url} Content: {content_type} Indicators: {' '.join(success_indicators)}"

            # Get embedding
            embedding = await self._get_embedding(searchable_text)
            if not embedding:
                return False

            # Create payload
            point_id = hashlib.md5(url.encode()).hexdigest()
            payload = {
                'url': url,
                'content_type': content_type,
                'success_indicators': success_indicators,
                'searchable_text': searchable_text,
                'data_type': 'url_pattern',
                'created_at': datetime.now(timezone.utc).isoformat()
            }

            return await self.store_vector(
                collection_name=self.collections['url_patterns'],
                vector_id=point_id,
                vector=embedding,
                payload=payload
            )

        except (ValueError, KeyError, TypeError, ConnectionError, httpx.HTTPError) as e:
            logger.error(f"Failed to store URL pattern: {e}")
            return False

    async def find_similar_urls(self, query_url: str, content_type: str, limit: int = 10) -> List[Dict[str, Any]]:
        """Find similar successful URL patterns"""
        try:
            query_text = f"URL: {query_url} Content: {content_type}"
            query_embedding = await self._get_embedding(query_text)
            if not query_embedding:
                return []

            search_results = await self.search_similar_vectors(
                collection_name=self.collections['url_patterns'],
                query_vector=query_embedding,
                limit=limit
            )

            results = []
            for result in search_results:
                pattern = {
                    'url': result['payload'].get('url', ''),
                    'content_type': result['payload'].get('content_type', ''),
                    'success_indicators': result['payload'].get('success_indicators', []),
                    'similarity_score': result['score'],
                    'created_at': result['payload'].get('created_at', '')
                }
                results.append(pattern)

            return results

        except (ValueError, KeyError, TypeError, ConnectionError, httpx.HTTPError) as e:
            logger.error(f"Failed to find similar URLs: {e}")
            return []

    # ── Extraction patterns ─────────────────────────────────────────────

    async def store_extraction_pattern(self, url: str, pattern_signature: str, instruction: str, extraction_result: Dict[str, Any]) -> bool:
        """Store successful extraction pattern for intelligent reuse"""
        try:
            # Create searchable text from pattern signature
            searchable_text = f"Pattern: {pattern_signature} | Instruction: {instruction}"

            # Get embedding for pattern
            embedding = await self._get_embedding(searchable_text)
            if not embedding:
                logger.warning(f"Could not generate embedding for extraction pattern: {url}")
                return False

            # Create unique pattern ID
            pattern_id = hashlib.md5(f"{url}_{instruction}_{datetime.now(timezone.utc).isoformat()}".encode()).hexdigest()

            # Create payload
            payload = {
                'pattern_id': pattern_id,
                'url': url,
                'pattern_signature': pattern_signature,
                'instruction': instruction,
                'extraction_result': extraction_result,
                'searchable_text': searchable_text,
                'data_type': 'extraction_pattern',
                'created_at': datetime.now(timezone.utc).isoformat(),
                'extraction_quality': extraction_result.get('extraction_quality', 0),
                'extraction_method': extraction_result.get('extraction_method', 'llm'),
                'domain': extract_domain(url, strip_www=False, default=''),
                'content_patterns': self._extract_content_signature(pattern_signature)
            }

            success = await self.store_vector(
                collection_name=self.collections['extraction_patterns'],
                vector_id=pattern_id,
                vector=embedding,
                payload=payload
            )

            if success:
                logger.debug(f"Stored extraction pattern: {extract_domain(url, strip_www=False, default='')} (quality: {extraction_result.get('extraction_quality', 0):.2f})")

            return success

        except Exception as e:
            logger.error(f"Failed to store extraction pattern: {e}")
            return False

    async def find_similar_extraction_patterns(self, pattern_signature: str, url: str, limit: int = 5, min_similarity: float = 0.7) -> List[Dict[str, Any]]:
        """Find similar extraction patterns for intelligent reuse"""
        try:
            # Create search query
            searchable_text = f"Pattern: {pattern_signature}"

            # Get embedding for query
            query_embedding = await self._get_embedding(searchable_text)
            if not query_embedding:
                logger.warning(f"Could not generate embedding for pattern query: {pattern_signature}")
                return []

            # Extract domain for filtering
            domain = extract_domain(url, strip_www=False, default='')

            # Try domain-specific search first (if in Qdrant mode)
            results = []
            if self._mode == 'qdrant' and self.qdrant_client and domain:
                # First search within same domain
                domain_results = await self.search_similar_vectors(
                    collection_name=self.collections['extraction_patterns'],
                    query_vector=query_embedding,
                    limit=limit,
                    score_threshold=min_similarity,
                    filters={'domain': domain}
                )
                results.extend(domain_results)

                # If we don't get enough results, search without domain filter
                # at a relaxed similarity threshold. Multiplier sourced from DB
                # config (LlmConfiguration.SimilarityFallbackMultiplier) — was
                # hardcoded `* 0.9` before Phase 3b.
                if len(results) < limit:
                    remaining_limit = limit - len(results)
                    fallback_threshold = min_similarity * get_config().llm.similarity_fallback_multiplier
                    additional_results = await self.search_similar_vectors(
                        collection_name=self.collections['extraction_patterns'],
                        query_vector=query_embedding,
                        limit=remaining_limit,
                        score_threshold=fallback_threshold
                    )

                    # Combine results, avoiding duplicates
                    existing_ids = {r['id'] for r in results}
                    for result in additional_results:
                        if result['id'] not in existing_ids:
                            results.append(result)
            else:
                # In memory mode or no domain filter, do simple search
                results = await self.search_similar_vectors(
                    collection_name=self.collections['extraction_patterns'],
                    query_vector=query_embedding,
                    limit=limit,
                    score_threshold=min_similarity
                )

            # Format results
            formatted_results = []
            for result in results:
                pattern = {
                    'pattern_data': result['payload'].get('extraction_result', {}),
                    'source_url': result['payload'].get('url', ''),
                    'similarity_score': result['score'],
                    'pattern_signature': result['payload'].get('pattern_signature', ''),
                    'instruction': result['payload'].get('instruction', ''),
                    'extraction_quality': result['payload'].get('extraction_quality', 0),
                    'created_at': result['payload'].get('created_at', ''),
                    'domain': result['payload'].get('domain', ''),
                    'extraction_method': result['payload'].get('extraction_method', 'llm')
                }
                formatted_results.append(pattern)

            logger.info(f"Found {len(formatted_results)} similar extraction patterns for domain: {domain}")
            return formatted_results

        except Exception as e:
            logger.error(f"Failed to find similar extraction patterns: {e}")
            return []

    def _extract_content_signature(self, pattern_signature: str) -> str:
        """Extract content patterns from pattern signature"""
        try:
            if 'Content Patterns:' in pattern_signature:
                parts = pattern_signature.split('Content Patterns:')
                if len(parts) > 1:
                    content_part = parts[1].split('|')[0].strip()
                    return content_part
            return 'unknown'
        except Exception:
            return 'unknown'
