"""Semantic + domain-specific relationship discovery."""

from datetime import datetime, timezone
from typing import Any, Dict, List, Optional
from collections import defaultdict

import structlog

logger = structlog.get_logger(__name__)
class RelationshipsMixin:
    async def _discover_semantic_relationships(self, content_items: List[Dict[str, Any]]):
        """Discover semantic relationships using vector similarity"""
        try:
            if not self.vector_service:
                logger.warning("Vector service not available for semantic relationships")
                return

            node_ids = list(self.knowledge_graph['nodes'].keys())
            logger.info(f"Discovering semantic relationships between {len(node_ids)} nodes")

            # Compare each node with every other node
            for i, node_id_a in enumerate(node_ids):
                for j, node_id_b in enumerate(node_ids[i+1:], i+1):
                    node_a = self.knowledge_graph['nodes'][node_id_a]
                    node_b = self.knowledge_graph['nodes'][node_id_b]

                    # Skip if no embeddings
                    if not node_a.get('embedding') or not node_b.get('embedding'):
                        continue

                    # Calculate similarity
                    similarity = self._calculate_cosine_similarity(
                        node_a['embedding'], node_b['embedding']
                    )

                    # Create relationships based on similarity thresholds
                    relationship_type = self._determine_relationship_type(node_a, node_b, similarity)

                    if relationship_type:
                        await self._create_relationship(node_id_a, node_id_b, relationship_type, similarity)
                        self.graph_metrics['relationships_discovered'] += 1

            logger.info(f"Discovered {self.graph_metrics['relationships_discovered']} semantic relationships")

        except Exception as e:
            logger.error(f"Failed to discover semantic relationships: {e}")

    def _determine_relationship_type(self, node_a: Dict[str, Any], node_b: Dict[str, Any], similarity: float) -> Optional[str]:
        """Determine relationship type based on node properties and similarity"""
        # High similarity content
        if similarity >= self.relationship_types['similar_content']:
            return 'similar_content'

        # Same boat model (if both are boat listings)
        if (node_a['properties']['content_type'] == 'boat_listing' and
            node_b['properties']['content_type'] == 'boat_listing'):

            # Check for same make/model
            props_a = node_a['properties']
            props_b = node_b['properties']

            if (props_a.get('make') and props_b.get('make') and
                props_a['make'].lower() == props_b['make'].lower() and
                similarity >= self.relationship_types['same_boat_model']):
                return 'same_boat_model'

            # Similar specifications
            if similarity >= self.relationship_types['similar_specifications']:
                return 'similar_specifications'

            # Price comparison (similar price range)
            price_a = props_a.get('price')
            price_b = props_b.get('price')
            if price_a and price_b:
                price_diff = abs(price_a - price_b) / max(price_a, price_b)
                if price_diff < 0.2 and similarity >= self.relationship_types['price_comparison']:
                    return 'price_comparison'

        # Same manufacturer
        if (node_a['properties'].get('make') and node_b['properties'].get('make') and
            node_a['properties']['make'].lower() == node_b['properties']['make'].lower() and
            similarity >= self.relationship_types['same_manufacturer']):
            return 'same_manufacturer'

        # Related content
        if similarity >= self.relationship_types['related_content']:
            return 'related_content'

        return None

    async def _create_relationship(self, node_id_a: str, node_id_b: str, relationship_type: str, similarity: float):
        """Create bidirectional relationship between nodes"""
        try:
            edge_id = f"{node_id_a}_{node_id_b}_{relationship_type}"

            edge_data = {
                'id': edge_id,
                'source': node_id_a,
                'target': node_id_b,
                'type': relationship_type,
                'weight': similarity,
                'created_at': datetime.now(timezone.utc).isoformat(),
                'bidirectional': True
            }

            # Store edge
            self.knowledge_graph['edges'][edge_id] = edge_data

            # Add to node relationships
            self.knowledge_graph['nodes'][node_id_a]['relationships'].append({
                'target': node_id_b,
                'type': relationship_type,
                'weight': similarity
            })

            self.knowledge_graph['nodes'][node_id_b]['relationships'].append({
                'target': node_id_a,
                'type': relationship_type,
                'weight': similarity
            })

            self.graph_metrics['edges_created'] += 1

        except Exception as e:
            logger.error(f"Failed to create relationship: {e}")

    async def _add_domain_specific_relationships(self, content_items: List[Dict[str, Any]]):
        """Add sailboat domain-specific relationships"""
        try:
            logger.info("Adding domain-specific relationships")

            # Group nodes by domain-specific attributes
            nodes_by_domain = defaultdict(list)

            for node_id, node in self.knowledge_graph['nodes'].items():
                props = node['properties']

                # Group by domain
                if props.get('domain'):
                    nodes_by_domain[props['domain']].append(node_id)

                # Group by boat make
                if props.get('make'):
                    nodes_by_domain[f"make_{props['make'].lower()}"].append(node_id)

                # Group by content type
                nodes_by_domain[f"type_{props['content_type']}"].append(node_id)

                # Group by year range
                if props.get('year'):
                    decade = (props['year'] // 10) * 10
                    nodes_by_domain[f"decade_{decade}s"].append(node_id)

                # Group by size category
                if props.get('length'):
                    size_category = self._categorize_boat_size(props['length'])
                    nodes_by_domain[f"size_{size_category}"].append(node_id)

            # Create relationships within groups
            for group_name, node_ids in nodes_by_domain.items():
                if len(node_ids) > 1:
                    await self._create_group_relationships(node_ids, group_name)

        except Exception as e:
            logger.error(f"Failed to add domain-specific relationships: {e}")

    def _categorize_boat_size(self, length: float) -> str:
        """Categorize boat by size"""
        if length < 25:
            return 'small'
        elif length < 35:
            return 'medium'
        elif length < 45:
            return 'large'
        else:
            return 'very_large'

    async def _create_group_relationships(self, node_ids: List[str], group_name: str):
        """Create relationships within a domain group"""
        try:
            relationship_type = 'location_based' if 'domain_' in group_name else 'related_content'
            base_weight = self.relationship_types.get(relationship_type, 0.5)

            # Create connections between nodes in the group
            for i, node_id_a in enumerate(node_ids):
                for node_id_b in node_ids[i+1:]:
                    # Check if relationship already exists
                    existing_edge = self._find_existing_relationship(node_id_a, node_id_b)
                    if not existing_edge:
                        await self._create_relationship(node_id_a, node_id_b, relationship_type, base_weight)

        except Exception as e:
            logger.error(f"Failed to create group relationships for {group_name}: {e}")

    def _find_existing_relationship(self, node_id_a: str, node_id_b: str) -> Optional[str]:
        """Check if relationship already exists between nodes"""
        for edge_id, edge in self.knowledge_graph['edges'].items():
            if ((edge['source'] == node_id_a and edge['target'] == node_id_b) or
                (edge['source'] == node_id_b and edge['target'] == node_id_a)):
                return edge_id
        return None
