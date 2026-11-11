"""
String/text similarity helpers for `DuplicateDetector`.

Pure-string utilities and small helpers that are independent of any
particular similarity method. Composed into `DuplicateDetector` via
multiple inheritance.
"""

import json
import re
from typing import Any, Dict


class StringSimilarityMixin:
    # String similarity helper methods

    def _normalize_string(self, text: str) -> str:
        """Normalize string for comparison"""
        if not isinstance(text, str):
            return str(text)

        # Convert to lowercase
        normalized = text.lower()

        # Remove extra whitespace
        normalized = re.sub(r'\s+', ' ', normalized).strip()

        # Remove common noise words for boat listings
        noise_words = ['boat', 'yacht', 'sailboat', 'for', 'sale', 'ft', 'foot', 'feet']
        words = normalized.split()
        filtered_words = [w for w in words if w not in noise_words]

        return ' '.join(filtered_words) if filtered_words else normalized

    def _character_similarity(self, str1: str, str2: str) -> float:
        """Calculate character-level similarity"""
        if not str1 or not str2:
            return 0.0

        # Simple character overlap ratio
        chars1 = set(str1)
        chars2 = set(str2)

        intersection = len(chars1.intersection(chars2))
        union = len(chars1.union(chars2))

        return intersection / union if union > 0 else 0.0

    def _word_similarity(self, str1: str, str2: str) -> float:
        """Calculate word-level similarity"""
        if not str1 or not str2:
            return 0.0

        words1 = set(str1.split())
        words2 = set(str2.split())

        if not words1 or not words2:
            return 0.0

        intersection = len(words1.intersection(words2))
        union = len(words1.union(words2))

        return intersection / union if union > 0 else 0.0

    def _sequence_similarity(self, str1: str, str2: str) -> float:
        """Calculate sequence similarity using longest common subsequence"""
        if not str1 or not str2:
            return 0.0

        # Simple LCS approximation
        len1, len2 = len(str1), len(str2)

        # Create matrix for dynamic programming
        matrix = [[0] * (len2 + 1) for _ in range(len1 + 1)]

        for i in range(1, len1 + 1):
            for j in range(1, len2 + 1):
                if str1[i-1] == str2[j-1]:
                    matrix[i][j] = matrix[i-1][j-1] + 1
                else:
                    matrix[i][j] = max(matrix[i-1][j], matrix[i][j-1])

        lcs_length = matrix[len1][len2]
        max_length = max(len1, len2)

        return lcs_length / max_length if max_length > 0 else 0.0

    def _calculate_text_confidence(self, str1: str, str2: str, char_sim: float, word_sim: float) -> float:
        """Calculate confidence for text similarity"""
        # Longer strings generally give more reliable comparisons
        avg_length = (len(str1) + len(str2)) / 2
        length_factor = min(1.0, avg_length / 50)  # 50 chars = full confidence

        # Consistency between different similarity measures
        consistency = 1.0 - abs(char_sim - word_sim)

        # Combine factors
        confidence = (length_factor * 0.6 + consistency * 0.4)

        return min(1.0, max(0.1, confidence))

    def _create_comparison_cache_key(self, record1: Dict[str, Any], record2: Dict[str, Any]) -> str:
        """Create cache key for record comparison"""
        id1 = record1.get('id', str(hash(json.dumps(record1, sort_keys=True))))
        id2 = record2.get('id', str(hash(json.dumps(record2, sort_keys=True))))

        # Ensure consistent ordering for cache key
        if id1 > id2:
            id1, id2 = id2, id1

        return f"{id1}::{id2}"

    def _create_semantic_signature(self, record: Dict[str, Any]) -> str:
        """Create semantic signature for record"""
        signature_parts = []

        # Include key descriptive fields
        fields_to_include = ['title', 'make', 'model', 'description', 'features']

        for field in fields_to_include:
            value = record.get(field)
            if value:
                if isinstance(value, list):
                    signature_parts.append(' '.join(str(v) for v in value))
                else:
                    signature_parts.append(str(value))

        return ' '.join(signature_parts)

    @staticmethod
    def _get_word_overlap_similarity(text1: str, text2: str) -> float:
        """Compute Jaccard word-overlap similarity between two texts.

        This is a cheap lexical proxy, NOT true semantic similarity.
        Used as a fallback when the vector service is unavailable.
        """
        words1 = set(text1.lower().split())
        words2 = set(text2.lower().split())

        if not words1 or not words2:
            return 0.0

        intersection = len(words1.intersection(words2))
        union = len(words1.union(words2))

        return intersection / union if union > 0 else 0.0
