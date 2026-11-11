"""Init, lifecycle (initialize/cleanup), find_similar_content, helpers, metrics, cache."""
from __future__ import annotations

import hashlib
import json
from typing import Any, Dict, List, Optional

import numpy as np

import structlog

logger = structlog.get_logger(__name__)
class _Base:
    def __init__(self, vector_service=None, similarity_threshold: float = 0.8):
        self.vector_service = vector_service
        self.similarity_threshold = similarity_threshold
        self.content_clusters = {}
        self.similarity_cache = {}
        self.analysis_metrics = {
            'similarity_checks': 0,
            'clusters_created': 0,
            'duplicates_found': 0,
            'cache_hits': 0
        }
        self._initialized = False

    async def initialize(self) -> bool:
        """Initialize the content similarity engine"""
        try:
            if self._initialized:
                return True

            if self.vector_service:
                if hasattr(self.vector_service, 'qdrant_client') and self.vector_service.qdrant_client:
                    self._initialized = True
                    logger.info("Content similarity engine initialized successfully")
                    return True
                else:
                    logger.warning("Vector service not properly initialized - content similarity disabled")
                    return False
            else:
                logger.warning("No vector service provided - content similarity disabled")
                return False

        except Exception as e:
            logger.error(f"Failed to initialize content similarity engine: {e}")
            return False

    async def find_similar_content(
        self,
        content: str,
        content_type: str = 'general',
        limit: int = 10,
        min_similarity: float = None
    ) -> List[Dict[str, Any]]:
        """Find similar content using vector similarity"""
        try:
            if not self.vector_service or not self.vector_service.qdrant_client:
                logger.warning("Vector service not available for similarity search")
                return []

            min_similarity = min_similarity or self.similarity_threshold
            self.analysis_metrics['similarity_checks'] += 1

            content_hash = self._hash_content(content)
            cache_key = f"{content_hash}_{content_type}_{min_similarity}"

            if cache_key in self.similarity_cache:
                self.analysis_metrics['cache_hits'] += 1
                return self.similarity_cache[cache_key]

            embedding = await self.vector_service._get_embedding(content)
            if not embedding:
                logger.warning("Could not generate embedding for content similarity")
                return []

            if content_type == 'listing':
                similar_items = await self._find_similar_listings(content, embedding, limit, min_similarity)
            elif content_type == 'specification':
                similar_items = await self._find_similar_specifications(content, embedding, limit, min_similarity)
            else:
                similar_items = await self._find_similar_general_content(content, embedding, limit, min_similarity)

            self.similarity_cache[cache_key] = similar_items

            logger.info(f"Found {len(similar_items)} similar {content_type} items")
            return similar_items

        except Exception as e:
            logger.error(f"Error finding similar content: {e}")
            return []

    # ── Helpers ────────────────────────────────────────────────────

    def _extract_content_for_similarity(self, item: Dict[str, Any]) -> Optional[str]:
        """Extract content from item for similarity analysis"""
        for field in ['content', 'description', 'text', 'title', 'name']:
            if field in item and item[field]:
                return str(item[field])

        for field in ['listing_data', 'spec_data', 'data']:
            if field in item and isinstance(item[field], dict):
                nested_content = []
                for key, value in item[field].items():
                    if value and isinstance(value, (str, int, float)):
                        nested_content.append(f"{key}: {value}")
                if nested_content:
                    return " | ".join(nested_content)

        try:
            return json.dumps(item, default=str)[:1000]
        except (TypeError, ValueError):
            return None

    def _calculate_cosine_similarity(self, embedding1, embedding2) -> float:
        """Calculate cosine similarity between two embeddings"""
        try:
            vec1 = np.array(embedding1)
            vec2 = np.array(embedding2)

            dot_product = np.dot(vec1, vec2)
            norm1 = np.linalg.norm(vec1)
            norm2 = np.linalg.norm(vec2)

            if norm1 == 0 or norm2 == 0:
                return 0.0

            similarity = dot_product / (norm1 * norm2)
            return float(similarity)

        except Exception as e:
            logger.debug(f"Error calculating cosine similarity: {e}")
            return 0.0

    def _hash_content(self, content: str) -> str:
        return hashlib.md5(content.encode()).hexdigest()

    def get_similarity_metrics(self) -> Dict[str, Any]:
        metrics = self.analysis_metrics.copy()

        total_checks = metrics['similarity_checks']
        if total_checks > 0:
            metrics['cache_hit_rate'] = metrics['cache_hits'] / total_checks
        else:
            metrics['cache_hit_rate'] = 0.0

        return metrics

    def clear_cache(self):
        self.similarity_cache.clear()
        logger.info("Similarity cache cleared")

    async def cleanup(self) -> bool:
        try:
            self.clear_cache()
            self.content_clusters.clear()

            self.analysis_metrics = {
                'similarity_checks': 0,
                'clusters_created': 0,
                'duplicates_found': 0,
                'cache_hits': 0
            }

            logger.info("Content similarity engine cleaned up successfully")
            return True

        except Exception as e:
            logger.error(f"Error during content similarity engine cleanup: {e}")
            return False
