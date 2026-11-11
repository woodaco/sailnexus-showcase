"""Collection schema definitions for the Qdrant integration."""

from typing import Dict

from ._shared import QdrantCollection


class CollectionsDefMixin:
    """Mixin: ``_define_collections`` — collection name → schema mapping."""

    def _define_collections(self, vector_size: int) -> Dict[str, QdrantCollection]:
        """Define all Qdrant collections for coverage.

        Args:
        vector_size: Embedding dimension from the active model (e.g. 768 for nomic-embed-text).
        """
        return {
            # Core content collections
            'sailboat_listings': QdrantCollection(
                name='sailboat_listings',
                vector_size=vector_size,
                description='Main sailboat listing content with semantic embeddings',
                metadata_schema={
                    'url': 'string',
                    'title': 'string',
                    'price': 'float',
                    'year': 'integer',
                    'length': 'float',
                    'location': 'string',
                    'make': 'string',
                    'model': 'string',
                    'boat_type': 'string',
                    'condition': 'string',
                    'quality_score': 'float',
                    'extraction_timestamp': 'string',
                    'source_domain': 'string'
                }
            ),

            # Pattern learning collections
            'extraction_patterns': QdrantCollection(
                name='extraction_patterns',
                vector_size=vector_size,
                description='Learned extraction patterns for different website types',
                metadata_schema={
                    'pattern_type': 'string',
                    'website_domain': 'string',
                    'success_rate': 'float',
                    'extraction_fields': 'string',
                    'site_structure': 'string',
                    'last_used': 'string',
                    'usage_count': 'integer'
                }
            ),

            # Website structure patterns
            'website_structures': QdrantCollection(
                name='website_structures',
                vector_size=vector_size,
                description='Website architecture and structure patterns',
                metadata_schema={
                    'domain': 'string',
                    'site_type': 'string',
                    'navigation_complexity': 'string',
                    'javascript_heavy': 'boolean',
                    'pagination_type': 'string',
                    'content_structure': 'string',
                    'analysis_date': 'string'
                }
            ),

            # Content similarity and clustering
            'content_clusters': QdrantCollection(
                name='content_clusters',
                vector_size=vector_size,
                description='Semantic content clusters for similar listings',
                metadata_schema={
                    'cluster_id': 'string',
                    'cluster_type': 'string',
                    'centroid_features': 'string',
                    'member_count': 'integer',
                    'avg_quality_score': 'float',
                    'price_range': 'string',
                    'boat_category': 'string',
                    'created_at': 'string'
                }
            ),

            # Knowledge graph relationships
            'entity_relationships': QdrantCollection(
                name='entity_relationships',
                vector_size=vector_size,
                description='Semantic relationships between boats, dealers, locations',
                metadata_schema={
                    'entity_type': 'string',
                    'entity_id': 'string',
                    'relationship_type': 'string',
                    'related_entity_id': 'string',
                    'relationship_strength': 'float',
                    'context': 'string',
                    'discovered_at': 'string'
                }
            ),

            # Quality assessment patterns
            'quality_patterns': QdrantCollection(
                name='quality_patterns',
                vector_size=vector_size,
                description='Quality assessment patterns and benchmarks',
                metadata_schema={
                    'quality_dimension': 'string',
                    'quality_score': 'float',
                    'quality_factors': 'string',
                    'content_type': 'string',
                    'validation_rules': 'string',
                    'benchmark_category': 'string',
                    'assessed_at': 'string'
                }
            ),

            # URL and navigation patterns
            'url_patterns': QdrantCollection(
                name='url_patterns',
                vector_size=vector_size,
                description='URL patterns and navigation intelligence',
                metadata_schema={
                    'domain': 'string',
                    'url_pattern': 'string',
                    'url_type': 'string',
                    'priority_score': 'float',
                    'content_quality': 'float',
                    'crawl_frequency': 'integer',
                    'last_crawled': 'string',
                    'discovered_via': 'string'
                }
            ),

            # Duplicate detection vectors
            'duplicate_signatures': QdrantCollection(
                name='duplicate_signatures',
                vector_size=vector_size,
                description='Content signatures for duplicate detection',
                metadata_schema={
                    'content_hash': 'string',
                    'similarity_signature': 'string',
                    'canonical_id': 'string',
                    'duplicate_count': 'integer',
                    'source_urls': 'string',
                    'first_seen': 'string',
                    'last_updated': 'string'
                }
            ),

            # Enrichment patterns
            'enrichment_patterns': QdrantCollection(
                name='enrichment_patterns',
                vector_size=vector_size,
                description='Data enrichment patterns and transformations',
                metadata_schema={
                    'enrichment_type': 'string',
                    'source_field': 'string',
                    'target_field': 'string',
                    'transformation_rule': 'string',
                    'success_rate': 'float',
                    'confidence_threshold': 'float',
                    'applied_count': 'integer',
                    'last_applied': 'string'
                }
            )
        }
