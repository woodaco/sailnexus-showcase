"""Core lookup / store / find_similar logic for PatternLearningService."""

import hashlib
from datetime import datetime, timezone
from typing import Dict, Optional, Any
from urllib.parse import urlparse

import structlog

logger = structlog.get_logger(__name__)
class CoreMixin:
    async def initialize(self) -> bool:
        """Initialize the pattern learning service"""
        try:
            if self._initialized:
                return True

            if self.vector_service:
                # Test vector service availability
                if hasattr(self.vector_service, 'qdrant_client') and self.vector_service.qdrant_client:
                    self._initialized = True
                    logger.info("Pattern learning service initialized successfully")
                    return True
                else:
                    logger.warning("Vector service not properly initialized - pattern learning disabled")
                    return False
            else:
                logger.warning("No vector service provided - pattern learning disabled")
                return False

        except Exception as e:
            logger.error(f"Failed to initialize pattern learning service: {e}")
            return False

    async def get_pattern_for_url(self, url: str) -> Optional[Dict[str, Any]]:
        """
        Quick URL-based pattern lookup for orchestrator use.
        Returns cached pattern if available, None otherwise.
        """
        try:
            if not self.vector_service or not self.vector_service.qdrant_client:
                return None

            # Create simple URL-based cache key
            parsed = urlparse(url)
            cache_key = hashlib.md5(f"{parsed.netloc}:{parsed.path}".encode()).hexdigest()

            # Check local cache first
            cached_result = self._check_local_cache(cache_key)
            if cached_result:
                self.learning_metrics['cache_hits'] += 1
                logger.debug(f"Pattern cache hit for URL: {url}")
                return cached_result

            self.learning_metrics['cache_misses'] += 1
            logger.debug(f"No cached pattern for URL: {url}")
            return None

        except Exception as e:
            logger.error(f"Error getting pattern for URL {url}: {e}")
            return None

    async def find_similar_extraction_pattern(
        self,
        url: str,
        content: str,
        instruction: str,
        min_similarity: float = 0.75
    ) -> Optional[Dict[str, Any]]:
        """Find similar extraction patterns for reuse"""
        try:
            if not self.vector_service or not self.vector_service.qdrant_client:
                return None

            # Create pattern signature
            pattern_signature = self._create_pattern_signature(url, content, instruction)

            # Check local cache first
            cache_key = hashlib.md5(pattern_signature.encode()).hexdigest()
            cached_result = self._check_local_cache(cache_key)
            if cached_result:
                self.learning_metrics['cache_hits'] += 1
                logger.debug(f"Local cache hit for pattern: {cache_key[:8]}...")
                return cached_result

            self.learning_metrics['cache_misses'] += 1

            # Search vector database for similar patterns
            similar_patterns = await self.vector_service.find_similar_extraction_patterns(
                pattern_signature=pattern_signature,
                url=url,
                limit=5,
                min_similarity=min_similarity
            )

            if similar_patterns:
                best_pattern = similar_patterns[0]

                # Cache the result locally
                self._cache_locally(cache_key, best_pattern)

                # Log pattern reuse
                self.learning_metrics['patterns_reused'] += 1
                self.learning_metrics['total_time_saved'] += 30.0  # Estimated time saved

                logger.info(f"Pattern reuse: Found similar pattern with {best_pattern['similarity_score']:.3f} similarity")
                logger.debug(f"Pattern source: {best_pattern.get('source_url', 'unknown')}")

                return best_pattern

            logger.debug("No similar extraction patterns found")
            return None

        except Exception as e:
            logger.error(f"Error finding similar extraction pattern: {e}")
            return None

    async def store_extraction_pattern(
        self,
        url: str,
        content: str,
        instruction: str,
        extraction_result: Dict[str, Any],
        quality_threshold: float = 0.7
    ) -> bool:
        """Store successful extraction pattern for future reuse"""
        try:
            if not self.vector_service or not self.vector_service.qdrant_client:
                return False

            # Only store high-quality patterns
            extraction_quality = extraction_result.get('extraction_quality', 0)
            if extraction_quality < quality_threshold:
                logger.debug(f"Pattern quality {extraction_quality:.2f} below threshold {quality_threshold}, not storing")
                return False

            # Create pattern signature
            pattern_signature = self._create_pattern_signature(url, content, instruction)

            # Store in vector database
            success = await self.vector_service.store_extraction_pattern(
                url=url,
                pattern_signature=pattern_signature,
                instruction=instruction,
                extraction_result=extraction_result
            )

            if success:
                self.learning_metrics['patterns_stored'] += 1
                logger.info(f"Stored extraction pattern (quality: {extraction_quality:.2f})")

                # Also cache locally for immediate reuse
                cache_key = hashlib.md5(pattern_signature.encode()).hexdigest()
                pattern_data = {
                    'pattern_data': extraction_result,
                    'source_url': url,
                    'similarity_score': 1.0,  # Perfect match for same pattern
                    'created_at': datetime.now(timezone.utc).isoformat()
                }
                self._cache_locally(cache_key, pattern_data)

            return success

        except Exception as e:
            logger.error(f"Error storing extraction pattern: {e}")
            return False

    async def cleanup(self) -> bool:
        """Clean up pattern learning service resources"""
        try:
            # Clear local cache
            self.pattern_cache.clear()

            # Clear learning data
            if hasattr(self, 'domain_strategies'):
                self.domain_strategies.clear()
            if hasattr(self, 'quality_training_data'):
                self.quality_training_data.clear()
            if hasattr(self, 'quality_prediction_model'):
                self.quality_prediction_model.clear()

            # Reset metrics
            self.reset_metrics()

            logger.info("Pattern learning service cleaned up successfully")
            return True

        except Exception as e:
            logger.error(f"Error during pattern learning service cleanup: {e}")
            return False
