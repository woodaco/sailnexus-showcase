"""Initialization, collection ensure/recreate, and cross-layer wiring."""

from ._shared import QdrantCollection, logger


class SetupMixin:
    """Mixin: ``initialize`` + collection bootstrap + cross-layer linkage."""

    async def initialize(self) -> bool:
        """Initialize complete Qdrant integration across all layers"""
        try:
            logger.info("Initializing Qdrant integration")

            # Ensure vector service is initialized (loads embedding dimension from DB)
            if not await self.vector_service.initialize():
                raise Exception("Vector service initialization failed")

            # Build collection definitions now that the real embedding dimension is known
            dim = self.vector_service.embedding_dimension
            logger.info(f"Building collection definitions with embedding dimension={dim}")
            self.collections = self._define_collections(vector_size=dim)

            # Create/verify all collections (with dimension validation)
            for collection_name, collection_config in self.collections.items():
                success = await self._ensure_collection_exists(collection_config)
                if not success:
                    logger.error(f"Failed to create/verify collection: {collection_name}")
                    return False

            # Initialize all layer services
            await self.pattern_learning.initialize()
            await self.knowledge_graph.initialize()

            # Setup semantic clustering
            await self._initialize_semantic_clustering()

            # Setup cross-layer intelligence
            await self._setup_cross_layer_intelligence()

            self.metrics['collections_managed'] = len(self.collections)

            logger.info(f"Qdrant integration initialized with {len(self.collections)} collections")
            return True

        except Exception as e:
            logger.error(f"Qdrant integration failed: {e}")
            return False

    async def _ensure_collection_exists(self, collection_config: QdrantCollection) -> bool:
        """Ensure collection exists with proper configuration and correct dimensions.

        If the collection exists but has a different vector dimension than expected
        (e.g. model was changed), it is deleted and recreated automatically.
        """
        try:
            existing_collections = await self.vector_service.list_collections()

            if collection_config.name in existing_collections:
                # Validate dimensions match
                info = await self.vector_service.get_collection_info(collection_config.name)
                existing_dim = info.get('vector_size', 0)

                if existing_dim != collection_config.vector_size:
                    points_count = info.get('points_count', 0)
                    logger.warning(
                        f"Dimension mismatch for '{collection_config.name}': "
                        f"existing={existing_dim}, expected={collection_config.vector_size}. "
                        f"Recreating ({points_count} points will be re-embedded on next use)."
                    )
                    # Delete old collection with wrong dimensions
                    if self.vector_service.is_using_qdrant and self.vector_service.qdrant_client:
                        try:
                            await self.vector_service.qdrant_client.delete_collection(collection_config.name)
                        except Exception as del_exc:
                            logger.debug(
                                "Dim-mismatch delete of collection '%s' failed; create_collection will surface the real error: %s",
                                collection_config.name, del_exc,
                            )
                    # Create with correct dimensions
                    success = await self.vector_service.create_collection(
                        collection_name=collection_config.name,
                        vector_size=collection_config.vector_size,
                        distance=collection_config.distance
                    )
                    if success:
                        logger.info(f"Recreated collection '{collection_config.name}' with dimension {collection_config.vector_size}")
                    else:
                        logger.error(f"Failed to recreate collection: {collection_config.name}")
                        return False
                else:
                    logger.debug(f"Collection '{collection_config.name}' exists with correct dimension {existing_dim}")
            else:
                # Create missing collection
                success = await self.vector_service.create_collection(
                    collection_name=collection_config.name,
                    vector_size=collection_config.vector_size,
                    distance=collection_config.distance
                )
                if success:
                    logger.info(f"Created collection: {collection_config.name}")
                else:
                    logger.error(f"Failed to create collection: {collection_config.name}")
                    return False

            # Apply any optimization configurations
            if collection_config.optimization_config:
                await self._optimize_collection(collection_config)

            return True

        except Exception as e:
            logger.error(f"Failed to ensure collection {collection_config.name}: {e}")
            return False

    async def _optimize_collection(self, collection_config: QdrantCollection):
        """Apply optimization configurations to collection"""
        try:
            await self.vector_optimizer.optimize_collection_performance(
                collection_config.name,
                collection_config.optimization_config
            )
        except Exception as e:
            logger.debug(f"Collection optimization failed for {collection_config.name}: {e}")

    async def _initialize_semantic_clustering(self):
        """Initialize semantic clustering capabilities"""
        try:
            # Setup clustering for main content
            await self.similarity_engine.initialize_clustering_system(
                collection_name='sailboat_listings',
                cluster_collection='content_clusters'
            )

            logger.debug("Semantic clustering initialized")

        except Exception as e:
            logger.error(f"Semantic clustering initialization failed: {e}")

    async def _setup_cross_layer_intelligence(self):
        """Setup intelligence sharing between layers"""
        try:
            # Connect pattern learning with website structures
            await self._link_pattern_learning_to_structures()

            # Connect similarity engine with duplicate detection
            await self._link_similarity_to_duplicates()

            # Connect quality patterns with content assessment
            await self._link_quality_patterns()

            logger.debug("Cross-layer intelligence setup complete")

        except Exception as e:
            logger.error(f"Cross-layer intelligence setup failed: {e}")

    async def _link_pattern_learning_to_structures(self):
        """Link pattern learning with website structure analysis"""
        # This creates semantic connections between learned patterns and site structures
        await self.similarity_engine.create_cross_collection_links(
            source_collection='extraction_patterns',
            target_collection='website_structures',
            relationship_type='structure_pattern_match'
        )

    async def _link_similarity_to_duplicates(self):
        """Link similarity engine with duplicate detection system"""
        # This enables semantic duplicate detection using vector similarity
        await self.similarity_engine.setup_duplicate_detection_pipeline(
            content_collection='sailboat_listings',
            duplicate_collection='duplicate_signatures'
        )

    async def _link_quality_patterns(self):
        """Link quality patterns with content assessment"""
        # This enables quality prediction based on learned patterns
        await self.similarity_engine.create_quality_prediction_system(
            content_collection='sailboat_listings',
            pattern_collection='quality_patterns'
        )
