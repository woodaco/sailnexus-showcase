"""
Core similarity-method implementations for `DuplicateDetector`.

Implements the four `SimilarityMethod` flavours (exact / fuzzy / semantic /
composite), the weighted-similarity aggregator, duplicate-type
classification, confidence scoring, and field-difference / evidence
assembly. Composed into `DuplicateDetector` via multiple inheritance.
"""

import logging
import statistics
from typing import Any, Dict, List, Tuple

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)


class SimilarityMethodsMixin:
    async def _calculate_exact_similarity(
        self,
        record1: Dict[str, Any],
        record2: Dict[str, Any]
    ) -> List["SimilarityScore"]:
        """Calculate exact similarity scores"""
        from ..duplicate_detector import SimilarityMethod, SimilarityScore

        similarity_scores = []

        # Compare each field for exact matches
        all_fields = set(record1.keys()) | set(record2.keys())

        for field in all_fields:
            if field in ['id', 'url', 'listing_date']:
                continue  # Skip metadata fields for exact comparison

            val1 = record1.get(field)
            val2 = record2.get(field)

            if val1 is None and val2 is None:
                continue

            score = 0.0
            confidence = 1.0

            if val1 == val2:
                score = 1.0
            elif val1 is None or val2 is None:
                score = 0.0
            else:
                # Normalize and compare strings
                if isinstance(val1, str) and isinstance(val2, str):
                    norm1 = self._normalize_string(val1)
                    norm2 = self._normalize_string(val2)
                    if norm1 == norm2:
                        score = 1.0
                    elif norm1 in norm2 or norm2 in norm1:
                        score = 0.8

                # Compare numbers with tolerance
                elif isinstance(val1, (int, float)) and isinstance(val2, (int, float)):
                    if field == 'price':
                        tolerance = self.similarity_thresholds['price_tolerance']
                        diff = abs(val1 - val2) / max(val1, val2, 1)
                        score = max(0, 1 - (diff / tolerance))
                    elif field == 'year':
                        tolerance = self.similarity_thresholds['year_tolerance']
                        diff = abs(val1 - val2)
                        score = 1.0 if diff <= tolerance else 0.0
                    else:
                        tolerance = self.similarity_thresholds['dimension_tolerance']
                        diff = abs(val1 - val2) / max(val1, val2, 1)
                        score = max(0, 1 - (diff / tolerance))

            if score > 0:
                similarity_scores.append(SimilarityScore(
                    method=SimilarityMethod.EXACT,
                    field=field,
                    score=score,
                    confidence=confidence,
                    metadata={'val1': str(val1), 'val2': str(val2)}
                ))

        return similarity_scores

    async def _calculate_fuzzy_similarity(
        self,
        record1: Dict[str, Any],
        record2: Dict[str, Any]
    ) -> List["SimilarityScore"]:
        """Calculate fuzzy similarity scores"""
        from ..duplicate_detector import SimilarityMethod, SimilarityScore

        similarity_scores = []

        text_fields = ['title', 'description', 'make', 'model', 'location', 'features']

        for field in text_fields:
            val1 = record1.get(field)
            val2 = record2.get(field)

            if not val1 or not val2:
                continue

            # Convert to strings and normalize
            str1 = self._normalize_string(str(val1))
            str2 = self._normalize_string(str(val2))

            if not str1 or not str2:
                continue

            # Calculate various fuzzy similarity metrics
            char_similarity = self._character_similarity(str1, str2)
            word_similarity = self._word_similarity(str1, str2)
            sequence_similarity = self._sequence_similarity(str1, str2)

            # Combine metrics with field-specific weights
            if field == 'title':
                # Title requires high word similarity
                combined_score = (word_similarity * 0.6 + sequence_similarity * 0.3 + char_similarity * 0.1)
            elif field == 'description':
                # Description allows more variation
                combined_score = (word_similarity * 0.5 + char_similarity * 0.3 + sequence_similarity * 0.2)
            else:
                # Other fields balanced approach
                combined_score = (word_similarity * 0.4 + sequence_similarity * 0.4 + char_similarity * 0.2)

            # Confidence based on string lengths and similarity consistency
            confidence = self._calculate_text_confidence(str1, str2, char_similarity, word_similarity)

            if combined_score >= 0.3:  # Only include reasonably similar text
                similarity_scores.append(SimilarityScore(
                    method=SimilarityMethod.FUZZY,
                    field=field,
                    score=combined_score,
                    confidence=confidence,
                    metadata={
                        'char_sim': char_similarity,
                        'word_sim': word_similarity,
                        'seq_sim': sequence_similarity
                    }
                ))

        return similarity_scores

    async def _calculate_semantic_similarity(
        self,
        record1: Dict[str, Any],
        record2: Dict[str, Any]
    ) -> List["SimilarityScore"]:
        """Calculate semantic similarity using vector embeddings"""
        from ..duplicate_detector import SimilarityMethod, SimilarityScore

        similarity_scores = []

        if not self.vector_service:
            logger.debug("Vector service not available for semantic similarity")
            return similarity_scores

        try:
            # Combine key fields for semantic comparison
            text1 = self._create_semantic_signature(record1)
            text2 = self._create_semantic_signature(record2)

            if not text1 or not text2:
                return similarity_scores

            # Get embeddings (this would call the vector service)
            # For now, return placeholder implementation
            semantic_similarity = await self._get_semantic_similarity_from_vectors(text1, text2)

            if semantic_similarity >= self.similarity_thresholds['semantic_threshold']:
                similarity_scores.append(SimilarityScore(
                    method=SimilarityMethod.SEMANTIC,
                    field='combined_semantic',
                    score=semantic_similarity,
                    confidence=0.85,
                    metadata={'text1_len': len(text1), 'text2_len': len(text2)}
                ))

        except Exception as e:
            logger.debug(f"Semantic similarity calculation failed: {e}")

        return similarity_scores

    async def _calculate_composite_similarity(
        self,
        record1: Dict[str, Any],
        record2: Dict[str, Any]
    ) -> List["SimilarityScore"]:
        """Calculate composite similarity using all methods"""
        all_scores = []

        # Get scores from all methods
        exact_scores = await self._calculate_exact_similarity(record1, record2)
        fuzzy_scores = await self._calculate_fuzzy_similarity(record1, record2)
        semantic_scores = await self._calculate_semantic_similarity(record1, record2)

        # Combine scores, preferring higher-confidence methods
        field_best_scores = {}

        for score in exact_scores + fuzzy_scores + semantic_scores:
            field = score.field
            if field not in field_best_scores or score.score > field_best_scores[field].score:
                field_best_scores[field] = score

        all_scores = list(field_best_scores.values())

        return all_scores

    async def _get_semantic_similarity_from_vectors(self, text1: str, text2: str) -> float:
        """Get semantic similarity using vector embeddings when available.

        If a vector service with embedding capability is available, computes
        real cosine similarity between the two text embeddings. Otherwise
        falls back to word-overlap (Jaccard) similarity.
        """
        try:
            if self.vector_service and hasattr(self.vector_service, '_get_embedding'):
                # Use real vector embeddings for semantic similarity
                embedding1 = await self.vector_service._get_embedding(text1)
                embedding2 = await self.vector_service._get_embedding(text2)

                if embedding1 and embedding2:
                    # Cosine similarity
                    dot = sum(a * b for a, b in zip(embedding1, embedding2))
                    norm1 = sum(a * a for a in embedding1) ** 0.5
                    norm2 = sum(b * b for b in embedding2) ** 0.5
                    if norm1 > 0 and norm2 > 0:
                        return dot / (norm1 * norm2)
                    return 0.0

                # Embedding generation failed; fall through to word overlap
                logger.debug("Vector embedding generation failed, falling back to word overlap")

            # Fallback: word-overlap (Jaccard) similarity — not true semantic similarity
            return self._get_word_overlap_similarity(text1, text2)

        except Exception as e:
            logger.debug(f"Vector similarity calculation failed: {e}")
            return self._get_word_overlap_similarity(text1, text2)

    def _calculate_weighted_similarity(
        self,
        similarity_scores: List["SimilarityScore"],
        record1: Dict[str, Any],
        record2: Dict[str, Any]
    ) -> float:
        """Calculate overall weighted similarity score"""
        if not similarity_scores:
            return 0.0

        total_weighted_score = 0.0
        total_weight = 0.0

        for score in similarity_scores:
            field = score.field
            if field in self.field_weights:
                weight = self.field_weights[field]
                # Apply confidence as additional weight factor
                effective_weight = weight * score.confidence
                total_weighted_score += score.score * effective_weight
                total_weight += effective_weight

        if total_weight == 0:
            # Fallback to simple average
            return statistics.mean([s.score for s in similarity_scores])

        return total_weighted_score / total_weight

    def _determine_duplicate_type(self, similarity: float) -> "DuplicateType":
        """Determine duplicate type based on similarity score"""
        from ..duplicate_detector import DuplicateType

        if similarity >= self.similarity_thresholds['exact_duplicate']:
            return DuplicateType.EXACT_DUPLICATE
        elif similarity >= self.similarity_thresholds['near_duplicate']:
            return DuplicateType.NEAR_DUPLICATE
        elif similarity >= self.similarity_thresholds['possible_duplicate']:
            return DuplicateType.POSSIBLE_DUPLICATE
        else:
            return DuplicateType.VARIANT

    def _calculate_confidence(
        self,
        similarity_scores: List["SimilarityScore"],
        overall_similarity: float
    ) -> float:
        """Calculate confidence in duplicate detection"""
        if not similarity_scores:
            return 0.0

        # Base confidence from number of matching fields
        field_count_factor = min(1.0, len(similarity_scores) / 8)  # 8 fields = 100% factor

        # Consistency factor - lower variance in scores = higher confidence
        scores = [s.score for s in similarity_scores]
        if len(scores) > 1:
            score_variance = statistics.variance(scores)
            consistency_factor = max(0.0, 1.0 - score_variance)
        else:
            consistency_factor = 0.8  # Moderate confidence for single field

        # Score magnitude factor - higher scores = higher confidence
        magnitude_factor = overall_similarity

        # Individual confidence factor - average of field confidences
        avg_field_confidence = statistics.mean([s.confidence for s in similarity_scores])

        # Combine factors
        overall_confidence = (
            field_count_factor * 0.25 +
            consistency_factor * 0.25 +
            magnitude_factor * 0.25 +
            avg_field_confidence * 0.25
        )

        return min(1.0, overall_confidence)

    def _analyze_field_differences(
        self,
        record1: Dict[str, Any],
        record2: Dict[str, Any],
        similarity_scores: List["SimilarityScore"]
    ) -> Tuple[List[str], List[str]]:
        """Analyze which fields match and differ"""
        matching_fields = []
        differing_fields = []

        # Get high-similarity fields as matching
        high_similarity_threshold = 0.8
        for score in similarity_scores:
            if score.field and score.score >= high_similarity_threshold:
                matching_fields.append(score.field)
            elif score.field and score.score < 0.5:
                differing_fields.append(score.field)

        # Check for fields present in one record but not the other
        all_fields = set(record1.keys()) | set(record2.keys())
        scored_fields = {s.field for s in similarity_scores if s.field}

        for field in all_fields - scored_fields:
            if field in ['id', 'url']:  # Skip metadata
                continue

            val1 = record1.get(field)
            val2 = record2.get(field)

            if (val1 is None) != (val2 is None):  # One has value, other doesn't
                differing_fields.append(field)

        return matching_fields, differing_fields

    def _gather_evidence(
        self,
        record1: Dict[str, Any],
        record2: Dict[str, Any],
        similarity_scores: List["SimilarityScore"]
    ) -> Dict[str, Any]:
        """Gather evidence supporting duplicate classification"""
        evidence = {
            'strong_matches': [],
            'weak_matches': [],
            'key_differences': [],
            'supporting_factors': []
        }

        for score in similarity_scores:
            if not score.field:
                continue

            if score.score >= 0.9:
                evidence['strong_matches'].append({
                    'field': score.field,
                    'score': score.score,
                    'method': score.method.value
                })
            elif score.score >= 0.7:
                evidence['weak_matches'].append({
                    'field': score.field,
                    'score': score.score,
                    'method': score.method.value
                })
            elif score.score < 0.3:
                evidence['key_differences'].append({
                    'field': score.field,
                    'val1': str(record1.get(score.field, '')),
                    'val2': str(record2.get(score.field, ''))
                })

        # Identify supporting factors
        if any(s.field == 'price' and s.score > 0.9 for s in similarity_scores):
            evidence['supporting_factors'].append('identical_price')

        if any(s.field in ['title', 'make', 'model'] and s.score > 0.8 for s in similarity_scores):
            evidence['supporting_factors'].append('strong_title_match')

        return evidence
