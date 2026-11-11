"""High-level pipelines: cross-collection links, dup-detection setup, quality prediction, validation."""
from __future__ import annotations

from typing import Any, Dict

import numpy as np

import structlog

logger = structlog.get_logger(__name__)
class _PipelinesMixin:
    async def create_cross_collection_links(
        self,
        source_collection: str = None,
        target_collection: str = None,
        relationship_type: str = None,
    ) -> bool:
        """Create semantic links between related items across collections."""
        try:
            if not self.vector_service:
                logger.warning("Vector service not available for cross-collection linking")
                return False

            collections_to_link = []
            if source_collection and target_collection:
                collections_to_link = [(source_collection, target_collection)]
            else:
                available_collections = await self.vector_service.list_collections()
                if len(available_collections) < 2:
                    logger.info("Fewer than 2 collections available, skipping cross-collection links")
                    return True

                for i, coll_a in enumerate(available_collections):
                    for coll_b in available_collections[i + 1:]:
                        collections_to_link.append((coll_a, coll_b))

            if not collections_to_link:
                logger.info("No collection pairs to link")
                return True

            cross_collection_threshold = self.similarity_threshold * 0.9
            links = []

            for coll_a, coll_b in collections_to_link:
                try:
                    items_a = await self._get_collection_items_safe(coll_a, limit=100)
                    items_b = await self._get_collection_items_safe(coll_b, limit=100)

                    if not items_a or not items_b:
                        continue

                    vectors_a = []
                    valid_items_a = []
                    for item in items_a:
                        vec = item.get('vector', [])
                        if vec and len(vec) > 0:
                            vectors_a.append(vec)
                            valid_items_a.append(item)

                    vectors_b = []
                    valid_items_b = []
                    for item in items_b:
                        vec = item.get('vector', [])
                        if vec and len(vec) > 0:
                            vectors_b.append(vec)
                            valid_items_b.append(item)

                    if not vectors_a or not vectors_b:
                        continue

                    dim_a = len(vectors_a[0])
                    dim_b = len(vectors_b[0])
                    if dim_a != dim_b:
                        logger.debug(
                            f"Skipping {coll_a} <-> {coll_b}: "
                            f"incompatible dimensions ({dim_a} vs {dim_b})"
                        )
                        continue

                    matrix_a = np.array(vectors_a, dtype=np.float32)
                    matrix_b = np.array(vectors_b, dtype=np.float32)

                    norms_a = np.linalg.norm(matrix_a, axis=1, keepdims=True)
                    norms_b = np.linalg.norm(matrix_b, axis=1, keepdims=True)
                    norms_a = np.where(norms_a == 0, 1.0, norms_a)
                    norms_b = np.where(norms_b == 0, 1.0, norms_b)

                    normed_a = matrix_a / norms_a
                    normed_b = matrix_b / norms_b

                    similarity_matrix = np.dot(normed_a, normed_b.T)

                    above_threshold = np.argwhere(similarity_matrix >= cross_collection_threshold)

                    for idx_pair in above_threshold:
                        i_a, i_b = int(idx_pair[0]), int(idx_pair[1])
                        similarity = float(similarity_matrix[i_a, i_b])

                        links.append({
                            'source_collection': coll_a,
                            'source_id': valid_items_a[i_a].get('id', ''),
                            'target_collection': coll_b,
                            'target_id': valid_items_b[i_b].get('id', ''),
                            'similarity': similarity,
                            'link_type': relationship_type or 'semantic_similarity'
                        })

                except Exception as e:
                    logger.debug(f"Error creating links between {coll_a} and {coll_b}: {e}")
                    continue

            if not hasattr(self, 'cross_collection_links'):
                self.cross_collection_links = []
            self.cross_collection_links = links

            logger.info(f"Created {len(links)} cross-collection semantic links")
            return True

        except Exception as e:
            logger.error(f"Error creating cross-collection links: {e}")
            return False

    async def setup_duplicate_detection_pipeline(
        self, content_collection: str = None, duplicate_collection: str = None
    ) -> bool:
        """Setup automated duplicate detection pipeline"""
        try:
            if not self.vector_service:
                logger.warning("Vector service not available for duplicate detection setup")
                return False

            logger.info(f"Setting up duplicate detection pipeline for content collection: {content_collection}")

            self.duplicate_detection_config = {
                'content_collection': content_collection or 'sailboat_listings',
                'duplicate_collection': duplicate_collection or 'duplicate_signatures',
                'similarity_threshold': 0.95,
                'batch_size': 100,
                'enabled': True,
                'auto_merge': False
            }

            logger.info("Duplicate detection pipeline configured")
            return True

        except Exception as e:
            logger.error(f"Error setting up duplicate detection pipeline: {e}")
            return False

    async def create_quality_prediction_system(
        self, content_collection: str = None, pattern_collection: str = None
    ) -> bool:
        """Create system for predicting content quality"""
        try:
            if not self.vector_service:
                logger.warning("Vector service not available for quality prediction setup")
                return False

            logger.info(f"Creating quality prediction system for content collection: {content_collection}")

            self.quality_prediction_config = {
                'content_collection': content_collection or 'sailboat_listings',
                'pattern_collection': pattern_collection or 'quality_patterns',
                'word_count_weight': 0.3,
                'structure_weight': 0.3,
                'completeness_weight': 0.4,
                'min_quality_threshold': 0.5,
                'enabled': True,
                'prediction_features': [
                    'content_completeness',
                    'structured_data_presence',
                    'text_quality_score',
                    'metadata_richness',
                    'data_consistency'
                ]
            }

            if hasattr(self.vector_service, 'qdrant_client') and self.vector_service.qdrant_client:
                try:
                    collections = await self.vector_service.list_collections()
                    if pattern_collection in collections:
                        logger.debug(f"Quality patterns collection {pattern_collection} found")
                    else:
                        logger.debug(f"Quality patterns collection {pattern_collection} will be created on demand")
                except Exception as e:
                    logger.debug(f"Error checking collections for quality prediction: {e}")

            logger.info("Quality prediction system initialized successfully")
            return True

        except Exception as e:
            logger.error(f"Error creating quality prediction system: {e}")
            return False

    async def validate_extraction_against_similar(
        self,
        extracted_specs: Dict[str, Any],
        make: str,
        model: str
    ) -> Dict[str, Any]:
        """Validate extracted boat specifications against similar boats in the vector DB.

        Flags fields that are statistical outliers (>2 std devs from mean).
        Non-blocking: flags anomalies but never rejects extractions.
        """
        result = {
            'is_valid': True,
            'anomaly_flags': {},
            'checked_fields': [],
            'similar_boats_count': 0
        }

        if not extracted_specs:
            return result

        numeric_fields = ['length_overall', 'beam', 'displacement', 'draft',
                         'ballast', 'sail_area_total', 'mast_height']

        try:
            if not self.vector_service or not self.vector_service.qdrant_client:
                return result

            search_text = f"{make} {model} sailboat specifications"
            embedding = await self.vector_service._get_embedding(search_text)
            if not embedding:
                return result

            collection_name = self.vector_service.collections.get(
                'sailboat_listings', 'sailboat_listings_embeddings'
            )
            if self.vector_service.qdrant_client is None:
                return result
            search_response = await self.vector_service.qdrant_client.query_points(
                collection_name=collection_name,
                query=embedding,
                limit=20,
                score_threshold=0.5,
                with_payload=True
            )

            similar_points = search_response.points if hasattr(search_response, 'points') else search_response
            if not similar_points:
                return result

            result['similar_boats_count'] = len(similar_points)

            field_values = {field: [] for field in numeric_fields}
            for point in similar_points:
                boat_data = point.payload.get('listing_data', {})
                for field in numeric_fields:
                    val = boat_data.get(field)
                    if val is not None:
                        try:
                            field_values[field].append(float(val))
                        except (ValueError, TypeError):
                            pass

            for field in numeric_fields:
                extracted_val = extracted_specs.get(field)
                if extracted_val is None:
                    continue

                try:
                    extracted_val = float(extracted_val)
                except (ValueError, TypeError):
                    continue

                result['checked_fields'].append(field)
                values = field_values[field]

                if len(values) < 3:
                    continue

                mean = np.mean(values)
                std = np.std(values)

                if std == 0:
                    if abs(extracted_val - mean) > 0.01:
                        z_score = float('inf')
                        result['anomaly_flags'][field] = {
                            'value': extracted_val,
                            'mean': round(float(mean), 2),
                            'std': 0.0,
                            'z_score': z_score,
                            'message': f"{field}={extracted_val} differs from uniform value {round(float(mean), 2)}"
                        }
                        result['is_valid'] = False
                else:
                    z_score = abs(extracted_val - mean) / std
                    if z_score > 2.0:
                        result['anomaly_flags'][field] = {
                            'value': extracted_val,
                            'mean': round(float(mean), 2),
                            'std': round(float(std), 2),
                            'z_score': round(float(z_score), 2),
                            'message': f"{field}={extracted_val} is {round(float(z_score), 1)} std devs from mean {round(float(mean), 2)}"
                        }
                        result['is_valid'] = False

        except Exception as e:
            logger.warning(f"Extraction validation failed (non-fatal): {e}")

        return result
