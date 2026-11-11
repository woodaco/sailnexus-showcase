"""Indexing pipeline: content, clustering, patterns, relationships, duplicates."""

import json
import time
from datetime import datetime, timezone
from typing import Any, Dict, List

from ._shared import logger, retry_with_backoff


class IndexingMixin:
    """Mixin: ``index_scraped_content`` and per-stage indexers."""

    # integration methods for all layers

    async def index_scraped_content(
        self,
        content_items: List[Dict[str, Any]],
        source_metadata: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Index scraped content with vector analysis"""
        try:
            start_time = time.time()
            results = {
                'indexed_count': 0,
                'clustered_count': 0,
                'patterns_learned': 0,
                'relationships_created': 0,
                'duplicates_detected': 0
            }

            for item in content_items:
                # 1. Index main content
                indexed = await self._index_main_content(item, source_metadata)
                if indexed:
                    results['indexed_count'] += 1

                # 2. Perform semantic clustering
                clustered = await self._perform_semantic_clustering(item)
                if clustered:
                    results['clustered_count'] += 1

                # 3. Learn extraction patterns
                patterns_learned = await self._learn_extraction_patterns(item, source_metadata)
                results['patterns_learned'] += patterns_learned

                # 4. Build knowledge graph relationships
                relationships = await self._build_relationships(item)
                results['relationships_created'] += relationships

                # 5. Check for duplicates
                is_duplicate = await self._check_and_index_duplicates(item)
                if is_duplicate:
                    results['duplicates_detected'] += 1

            processing_time = (time.time() - start_time) * 1000

            # Update metrics
            self.metrics['total_integrations'] += 1
            self.metrics['successful_operations'] += 1
            self.metrics['vectors_indexed'] += results['indexed_count']

            logger.info(f"Indexed {results['indexed_count']} items with full integration in {processing_time:.1f}ms")

            return {
                'success': True,
                'results': results,
                'processing_time_ms': processing_time
            }

        except Exception as e:
            logger.error(f"Content indexing failed: {e}")
            self.metrics['failed_operations'] += 1
            return {
                'success': False,
                'error': str(e),
                'results': {}
            }

    async def _index_main_content(self, item: Dict[str, Any], source_metadata: Dict[str, Any]) -> bool:
        """Index main content item with retry logic"""
        try:
            # Create text representation
            text_content = self._create_indexable_text(item)

            # Get embedding with retry
            embedding = await retry_with_backoff(
                lambda: self.vector_service.get_embedding(text_content),
                operation_name="get_embedding"
            )
            if not embedding:
                return False

            # Prepare metadata
            metadata = {
                **item,
                **source_metadata,
                'indexed_at': datetime.now(timezone.utc).isoformat(),
                'content_type': 'sailboat_listing',
                'text_content': text_content[:500]  # Truncate for storage
            }

            # Store in main collection with retry
            vector_id = item.get('id', f"item_{time.time()}")
            success = await retry_with_backoff(
                lambda: self.vector_service.store_vector(
                    collection_name='sailboat_listings',
                    vector_id=vector_id,
                    vector=embedding,
                    metadata=metadata
                ),
                operation_name="store_vector"
            )

            return success

        except Exception as e:
            logger.warning(f"Main content indexing failed: {e}")
            return False

    async def _perform_semantic_clustering(self, item: Dict[str, Any]) -> bool:
        """Perform semantic clustering for the item with retry logic"""
        try:
            # Find or create semantic cluster
            cluster_result = await self.similarity_engine.find_or_create_cluster(
                item, collection_name='sailboat_listings'
            )

            if cluster_result.get('success'):
                # Update cluster collection with retry
                cluster_signature = self._create_cluster_signature(item, cluster_result)
                cluster_embedding = await retry_with_backoff(
                    lambda: self.vector_service.get_embedding(cluster_signature),
                    operation_name="get_cluster_embedding"
                )

                cluster_id = cluster_result['cluster_id']
                cluster_metadata = {
                    'cluster_id': cluster_id,
                    'cluster_type': cluster_result.get('cluster_type', 'semantic'),
                    'member_count': cluster_result.get('member_count', 1),
                    'updated_at': datetime.now(timezone.utc).isoformat()
                }
                await retry_with_backoff(
                    lambda: self.vector_service.store_vector(
                        collection_name='content_clusters',
                        vector_id=cluster_id,
                        vector=cluster_embedding,
                        metadata=cluster_metadata
                    ),
                    operation_name="store_cluster_vector"
                )

                return True

            return False

        except Exception as e:
            logger.warning(f"Semantic clustering failed: {e}")
            return False

    async def _learn_extraction_patterns(self, item: Dict[str, Any], source_metadata: Dict[str, Any]) -> int:
        """Learn extraction patterns from successful extraction with retry logic"""
        try:
            pattern_result = await self.pattern_learning.learn_from_successful_extraction(
                item, source_metadata
            )

            if pattern_result.get('success') and pattern_result.get('pattern'):
                # Store pattern in vector database with retry
                pattern_text = json.dumps(pattern_result['pattern'])
                pattern_embedding = await retry_with_backoff(
                    lambda: self.vector_service.get_embedding(pattern_text),
                    operation_name="get_pattern_embedding"
                )

                if pattern_embedding:
                    pattern_id = pattern_result['pattern_id']
                    pattern_metadata = {
                        'pattern_type': pattern_result['pattern']['type'],
                        'website_domain': source_metadata.get('domain', 'unknown'),
                        'success_rate': pattern_result.get('success_rate', 1.0),
                        'created_at': datetime.now(timezone.utc).isoformat()
                    }
                    await retry_with_backoff(
                        lambda: self.vector_service.store_vector(
                            collection_name='extraction_patterns',
                            vector_id=pattern_id,
                            vector=pattern_embedding,
                            metadata=pattern_metadata
                        ),
                        operation_name="store_pattern_vector"
                    )

                    return 1

            return 0

        except Exception as e:
            logger.warning(f"Pattern learning failed: {e}")
            return 0

    async def _build_relationships(self, item: Dict[str, Any]) -> int:
        """Build knowledge graph relationships with retry logic"""
        try:
            relationships = await self.knowledge_graph.extract_and_store_relationships(item)

            relationships_created = 0
            for relationship in relationships.get('relationships', []):
                # Create embedding for relationship with retry
                rel_text = f"{relationship['subject']} {relationship['relationship']} {relationship['object']}"
                rel_embedding = await retry_with_backoff(
                    lambda rt=rel_text: self.vector_service.get_embedding(rt),
                    operation_name="get_relationship_embedding"
                )

                if rel_embedding:
                    rel_id = relationship['id']
                    rel_metadata = {
                        'entity_type': relationship.get('subject_type', 'unknown'),
                        'relationship_type': relationship['relationship'],
                        'relationship_strength': relationship.get('strength', 1.0),
                        'context': relationship.get('context', ''),
                        'discovered_at': datetime.now(timezone.utc).isoformat()
                    }
                    await retry_with_backoff(
                        lambda rid=rel_id, remb=rel_embedding, rmeta=rel_metadata: self.vector_service.store_vector(
                            collection_name='entity_relationships',
                            vector_id=rid,
                            vector=remb,
                            metadata=rmeta
                        ),
                        operation_name="store_relationship_vector"
                    )
                    relationships_created += 1

            return relationships_created

        except Exception as e:
            logger.warning(f"Relationship building failed: {e}")
            return 0

    async def _check_and_index_duplicates(self, item: Dict[str, Any]) -> bool:
        """Check for duplicates and index signature with retry logic"""
        try:
            # Create duplicate signature
            signature = self.similarity_engine.create_duplicate_signature(item)
            signature_embedding = await retry_with_backoff(
                lambda: self.vector_service.get_embedding(signature),
                operation_name="get_duplicate_signature_embedding"
            )

            if signature_embedding:
                # Search for similar signatures with retry
                similar_items = await retry_with_backoff(
                    lambda: self.vector_service.search_similar_vectors(
                        collection_name='duplicate_signatures',
                        query_vector=signature_embedding,
                        limit=5,
                        threshold=0.85
                    ),
                    operation_name="search_duplicate_signatures"
                )

                is_duplicate = len(similar_items) > 0

                # Store signature with retry
                vector_id = item.get('id', f"dup_{time.time()}")
                dup_metadata = {
                    'content_hash': signature[:32],  # First 32 chars as hash
                    'similarity_signature': signature,
                    'is_duplicate': is_duplicate,
                    'duplicate_count': len(similar_items),
                    'indexed_at': datetime.now(timezone.utc).isoformat()
                }
                await retry_with_backoff(
                    lambda: self.vector_service.store_vector(
                        collection_name='duplicate_signatures',
                        vector_id=vector_id,
                        vector=signature_embedding,
                        metadata=dup_metadata
                    ),
                    operation_name="store_duplicate_signature"
                )

                return is_duplicate

            return False

        except Exception as e:
            logger.warning(f"Duplicate checking failed: {e}")
            return False
