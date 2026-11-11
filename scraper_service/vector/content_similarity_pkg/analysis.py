"""Duplicate detection, relationship analysis, similarity matrix, classification, quality, outliers."""
from __future__ import annotations

from collections import defaultdict
from typing import Any, Dict, List

import numpy as np

import structlog

logger = structlog.get_logger(__name__)
class _AnalysisMixin:
    async def detect_duplicates(
        self,
        content_items: List[Dict[str, Any]],
        similarity_threshold: float = 0.95
    ) -> Dict[str, List[Dict[str, Any]]]:
        """Detect duplicate content using vector similarity"""
        try:
            duplicates = defaultdict(list)
            processed_items = []

            logger.info(f"Analyzing {len(content_items)} items for duplicates")

            for i, item in enumerate(content_items):
                content = self._extract_content_for_similarity(item)
                if not content:
                    continue

                embedding = await self.vector_service._get_embedding(content)
                if not embedding:
                    continue

                item_with_embedding = {
                    **item,
                    'embedding': embedding,
                    'content_for_similarity': content,
                    'original_index': i
                }

                duplicates_found = False
                for processed_item in processed_items:
                    similarity = self._calculate_cosine_similarity(
                        embedding, processed_item['embedding']
                    )

                    if similarity >= similarity_threshold:
                        duplicate_group_id = processed_item.get('duplicate_group_id', processed_item['original_index'])
                        item_with_embedding['duplicate_group_id'] = duplicate_group_id
                        duplicates[duplicate_group_id].append(item_with_embedding)
                        duplicates_found = True
                        self.analysis_metrics['duplicates_found'] += 1
                        break

                if not duplicates_found:
                    item_with_embedding['duplicate_group_id'] = i

                processed_items.append(item_with_embedding)

            duplicate_groups = {}
            for group_id, items in duplicates.items():
                cleaned_items = []
                for item in items:
                    clean_item = {k: v for k, v in item.items() if k not in ['embedding']}
                    cleaned_items.append(clean_item)
                duplicate_groups[str(group_id)] = cleaned_items

            logger.info(f"Found {len(duplicate_groups)} duplicate groups")
            return duplicate_groups

        except Exception as e:
            logger.error(f"Error detecting duplicates: {e}")
            return {}

    async def analyze_content_relationships(
        self, content_items: List[Dict[str, Any]]
    ) -> Dict[str, Any]:
        """Analyze relationships between content items"""
        try:
            relationships = {
                'similarity_matrix': {},
                'content_types': defaultdict(list),
                'quality_distribution': {},
                'semantic_groups': {},
                'outliers': []
            }

            items_with_embeddings = []
            for i, item in enumerate(content_items):
                content = self._extract_content_for_similarity(item)
                if content:
                    embedding = await self.vector_service._get_embedding(content)
                    if embedding:
                        items_with_embeddings.append({
                            **item,
                            'embedding': np.array(embedding),
                            'item_id': i
                        })

            relationships['similarity_matrix'] = self._build_similarity_matrix(items_with_embeddings)

            for item in items_with_embeddings:
                content_type = self._classify_content_type(item)
                relationships['content_types'][content_type].append(item['item_id'])

            relationships['quality_distribution'] = self._analyze_quality_distribution(items_with_embeddings)

            relationships['semantic_groups'] = await self._find_semantic_groups(items_with_embeddings)

            relationships['outliers'] = self._identify_outliers(items_with_embeddings)

            return relationships

        except Exception as e:
            logger.error(f"Error analyzing content relationships: {e}")
            return {}

    def _build_similarity_matrix(self, items_with_embeddings: List[Dict[str, Any]]) -> Dict[str, Dict[str, float]]:
        matrix = {}

        for i, item1 in enumerate(items_with_embeddings):
            matrix[str(i)] = {}
            for j, item2 in enumerate(items_with_embeddings):
                if i == j:
                    matrix[str(i)][str(j)] = 1.0
                else:
                    similarity = self._calculate_cosine_similarity(
                        item1['embedding'], item2['embedding']
                    )
                    matrix[str(i)][str(j)] = similarity

        return matrix

    def _classify_content_type(self, item: Dict[str, Any]) -> str:
        content = self._extract_content_for_similarity(item)
        if not content:
            return 'unknown'

        content_lower = content.lower()

        if any(term in content_lower for term in ['price', 'for sale', 'contact', '$']):
            return 'listing'

        if any(term in content_lower for term in ['length', 'beam', 'draft', 'displacement']):
            return 'specification'

        if any(term in content_lower for term in ['home', 'about', 'contact', 'menu']):
            return 'navigation'

        return 'general'

    def _analyze_quality_distribution(self, items_with_embeddings: List[Dict[str, Any]]) -> Dict[str, Any]:
        quality_scores = []

        for item in items_with_embeddings:
            content = self._extract_content_for_similarity(item)
            if content:
                word_count = len(content.split())
                has_numbers = any(c.isdigit() for c in content)
                has_structured_data = ':' in content or '|' in content

                quality = 0.0
                quality += min(word_count / 100, 1.0) * 0.4
                quality += 0.3 if has_numbers else 0
                quality += 0.3 if has_structured_data else 0

                quality_scores.append(quality)

        if quality_scores:
            return {
                'mean_quality': np.mean(quality_scores),
                'std_quality': np.std(quality_scores),
                'min_quality': np.min(quality_scores),
                'max_quality': np.max(quality_scores),
                'quality_scores': quality_scores
            }
        else:
            return {'error': 'No quality scores calculated'}

    async def _find_semantic_groups(self, items_with_embeddings: List[Dict[str, Any]]) -> Dict[str, List[int]]:
        try:
            clusters = self._perform_semantic_clustering(items_with_embeddings, 0.6, 20)

            semantic_groups = {}
            for cluster_id, items in clusters.items():
                semantic_groups[cluster_id] = [item['item_id'] for item in items]

            return semantic_groups

        except Exception as e:
            logger.error(f"Error finding semantic groups: {e}")
            return {}

    def _identify_outliers(self, items_with_embeddings: List[Dict[str, Any]]) -> List[int]:
        outliers = []

        if len(items_with_embeddings) < 3:
            return outliers

        try:
            for i, item in enumerate(items_with_embeddings):
                similarities = []

                for j, other_item in enumerate(items_with_embeddings):
                    if i != j:
                        similarity = self._calculate_cosine_similarity(
                            item['embedding'], other_item['embedding']
                        )
                        similarities.append(similarity)

                avg_similarity = np.mean(similarities)
                if avg_similarity < 0.3:
                    outliers.append(item['item_id'])

        except Exception as e:
            logger.debug(f"Error identifying outliers: {e}")

        return outliers
