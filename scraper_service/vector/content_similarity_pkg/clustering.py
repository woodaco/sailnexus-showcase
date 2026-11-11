"""Semantic clustering: cluster_content_semantically, _perform_semantic_clustering, find_or_create_cluster, initialize_clustering_system."""
from __future__ import annotations

import uuid
from datetime import datetime, timezone
from typing import Any, Dict, List

import numpy as np

import structlog

logger = structlog.get_logger(__name__)
class _ClusteringMixin:
    async def cluster_content_semantically(
        self,
        content_items: List[Dict[str, Any]],
        cluster_threshold: float = 0.7,
        max_clusters: int = 50
    ) -> Dict[str, List[Dict[str, Any]]]:
        """Cluster content semantically using vector similarity"""
        try:
            logger.info(f"Clustering {len(content_items)} items semantically")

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

            if not items_with_embeddings:
                logger.warning("No embeddings generated for clustering")
                return {}

            clusters = self._perform_semantic_clustering(
                items_with_embeddings, cluster_threshold, max_clusters
            )

            cleaned_clusters = {}
            for cluster_id, items in clusters.items():
                cleaned_items = []
                for item in items:
                    clean_item = {k: v for k, v in item.items() if k != 'embedding'}
                    cleaned_items.append(clean_item)
                cleaned_clusters[cluster_id] = cleaned_items

            self.analysis_metrics['clusters_created'] += len(cleaned_clusters)
            logger.info(f"Created {len(cleaned_clusters)} semantic clusters")

            return cleaned_clusters

        except Exception as e:
            logger.error(f"Error clustering content: {e}")
            return {}

    def _perform_semantic_clustering(
        self, items_with_embeddings: List[Dict[str, Any]], threshold: float, max_clusters: int
    ) -> Dict[str, List[Dict[str, Any]]]:
        """Perform semantic clustering using similarity threshold"""
        clusters = {}
        cluster_id = 0

        for item in items_with_embeddings:
            assigned_to_cluster = False

            for existing_cluster_id, cluster_items in clusters.items():
                cluster_embeddings = [ci['embedding'] for ci in cluster_items]
                centroid = np.mean(cluster_embeddings, axis=0)

                similarity = self._calculate_cosine_similarity(item['embedding'], centroid)

                if similarity >= threshold:
                    clusters[existing_cluster_id].append(item)
                    assigned_to_cluster = True
                    break

            if not assigned_to_cluster and cluster_id < max_clusters:
                clusters[f"cluster_{cluster_id}"] = [item]
                cluster_id += 1

        return clusters

    async def initialize_clustering_system(
        self, collection_name: str = None, cluster_collection: str = None
    ) -> bool:
        try:
            if not self.vector_service:
                logger.warning("Vector service not available for clustering system")
                return False

            if hasattr(self.vector_service, 'qdrant_client') and self.vector_service.qdrant_client:
                logger.info(f"Clustering system initialized with vector service for collection: {collection_name}")
                return True
            else:
                logger.warning("Vector service not properly initialized")
                return False

        except Exception as e:
            logger.error(f"Error initializing clustering system: {e}")
            return False

    async def find_or_create_cluster(
        self,
        item: Dict[str, Any],
        collection_name: str = 'sailboat_listings'
    ) -> Dict[str, Any]:
        """Find an existing cluster for this item or create a new one."""
        try:
            content = self._extract_content_for_similarity(item)
            if not content:
                return {'success': False, 'error': 'No content available for clustering'}

            embedding = None
            if self.vector_service and hasattr(self.vector_service, '_get_embedding'):
                embedding = await self.vector_service._get_embedding(content)

            if embedding is None:
                return {'success': False, 'error': 'Could not generate embedding for clustering'}

            embedding_array = np.array(embedding)

            best_cluster_id = None
            best_similarity = 0.0

            for cluster_id, cluster_data in self.content_clusters.items():
                centroid = cluster_data.get('centroid')
                if centroid is not None:
                    similarity = self._calculate_cosine_similarity(
                        embedding_array, np.array(centroid)
                    )
                    if similarity > best_similarity:
                        best_similarity = similarity
                        best_cluster_id = cluster_id

            if best_cluster_id and best_similarity >= self.similarity_threshold:
                cluster = self.content_clusters[best_cluster_id]
                cluster['members'].append(item.get('id', str(uuid.uuid4().hex[:8])))
                member_count = len(cluster['members'])

                old_centroid = np.array(cluster['centroid'])
                new_centroid = (old_centroid * (member_count - 1) + embedding_array) / member_count
                cluster['centroid'] = new_centroid.tolist()
                cluster['updated_at'] = datetime.now(timezone.utc).isoformat()

                logger.debug(
                    f"Added item to existing cluster {best_cluster_id} "
                    f"(similarity: {best_similarity:.3f}, members: {member_count})"
                )

                return {
                    'success': True,
                    'cluster_id': best_cluster_id,
                    'cluster_type': cluster.get('cluster_type', 'semantic'),
                    'member_count': member_count,
                    'similarity': best_similarity,
                    'action': 'joined_existing'
                }

            cluster_id = f"cluster_{uuid.uuid4().hex[:8]}"
            item_id = item.get('id', str(uuid.uuid4().hex[:8]))

            self.content_clusters[cluster_id] = {
                'centroid': embedding_array.tolist(),
                'members': [item_id],
                'cluster_type': 'semantic',
                'collection': collection_name,
                'metadata': {
                    'source': item.get('source', 'unknown'),
                    'domain': item.get('domain', 'unknown'),
                },
                'created_at': datetime.now(timezone.utc).isoformat(),
                'updated_at': datetime.now(timezone.utc).isoformat()
            }

            self.analysis_metrics['clusters_created'] += 1

            logger.debug(f"Created new cluster {cluster_id} for collection {collection_name}")

            return {
                'success': True,
                'cluster_id': cluster_id,
                'cluster_type': 'semantic',
                'member_count': 1,
                'similarity': 0.0,
                'action': 'created_new'
            }

        except Exception as e:
            logger.error(f"Error in find_or_create_cluster: {e}")
            return {'success': False, 'error': str(e)}
