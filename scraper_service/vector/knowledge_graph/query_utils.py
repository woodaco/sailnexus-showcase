"""Optimization, hashing, query API, and metrics for KnowledgeGraphBuilder."""

import json
import hashlib
import numpy as np
from typing import Any, Dict, List
from collections import defaultdict

import structlog

logger = structlog.get_logger(__name__)
class QueryUtilsMixin:
    def _optimize_graph_structure(self):
        """Optimize graph structure for performance"""
        try:
            # Remove low-weight edges to reduce noise
            edges_to_remove = []
            for edge_id, edge in self.knowledge_graph['edges'].items():
                if edge['weight'] < 0.3:
                    edges_to_remove.append(edge_id)

            for edge_id in edges_to_remove:
                self._remove_edge(edge_id)

            logger.info(f"Removed {len(edges_to_remove)} low-weight edges for optimization")

        except Exception as e:
            logger.error(f"Failed to optimize graph structure: {e}")

    def _remove_edge(self, edge_id: str):
        """Remove edge and update node relationships"""
        if edge_id in self.knowledge_graph['edges']:
            edge = self.knowledge_graph['edges'][edge_id]
            source_id = edge['source']
            target_id = edge['target']

            # Remove from node relationships
            if source_id in self.knowledge_graph['nodes']:
                self.knowledge_graph['nodes'][source_id]['relationships'] = [
                    r for r in self.knowledge_graph['nodes'][source_id]['relationships']
                    if r['target'] != target_id
                ]

            if target_id in self.knowledge_graph['nodes']:
                self.knowledge_graph['nodes'][target_id]['relationships'] = [
                    r for r in self.knowledge_graph['nodes'][target_id]['relationships']
                    if r['target'] != source_id
                ]

            # Remove edge
            del self.knowledge_graph['edges'][edge_id]
            self.graph_metrics['edges_created'] -= 1

    def _calculate_cosine_similarity(self, embedding1: List[float], embedding2: List[float]) -> float:
        """Calculate cosine similarity between embeddings"""
        try:
            vec1 = np.array(embedding1)
            vec2 = np.array(embedding2)

            dot_product = np.dot(vec1, vec2)
            norm1 = np.linalg.norm(vec1)
            norm2 = np.linalg.norm(vec2)

            if norm1 == 0 or norm2 == 0:
                return 0.0

            return float(dot_product / (norm1 * norm2))

        except Exception as e:
            logger.debug(f"Error calculating cosine similarity: {e}")
            return 0.0

    def _generate_node_id(self, item: Dict[str, Any], index: int) -> str:
        """Generate unique node ID"""
        url = item.get('url', '')
        if url:
            return hashlib.md5(url.encode()).hexdigest()[:12]
        else:
            content = json.dumps(item, default=str, sort_keys=True)
            return hashlib.md5(f"{content}_{index}".encode()).hexdigest()[:12]

    def _hash_content(self, content: str) -> str:
        """Generate content hash"""
        return hashlib.md5(content.encode()).hexdigest()

    def _reset_graph(self):
        """Reset graph for new build"""
        self.knowledge_graph = {
            'nodes': {},
            'edges': {},
            'clusters': {},
            'insights': {}
        }
        self.graph_metrics = {
            'nodes_created': 0,
            'edges_created': 0,
            'clusters_identified': 0,
            'relationships_discovered': 0
        }

    def _generate_graph_summary(self) -> Dict[str, Any]:
        """Generate graph summary"""
        return {
            'total_nodes': len(self.knowledge_graph['nodes']),
            'total_edges': len(self.knowledge_graph['edges']),
            'total_clusters': len(self.knowledge_graph['clusters']),
            'graph_density': (len(self.knowledge_graph['edges']) * 2) / max(1, len(self.knowledge_graph['nodes']) * (len(self.knowledge_graph['nodes']) - 1)),
            'average_node_degree': (len(self.knowledge_graph['edges']) * 2) / max(1, len(self.knowledge_graph['nodes'])),
            'relationship_types': list(set(edge['type'] for edge in self.knowledge_graph['edges'].values())),
            'content_types': list(set(node['properties']['content_type'] for node in self.knowledge_graph['nodes'].values()))
        }

    async def query_knowledge_graph(
        self,
        query_type: str,
        parameters: Dict[str, Any] = None
    ) -> Dict[str, Any]:
        """Query the knowledge graph for specific information"""
        try:
            parameters = parameters or {}

            if query_type == 'find_similar_boats':
                return await self._find_similar_boats(parameters)
            elif query_type == 'get_boat_price_range':
                return self._get_boat_price_range(parameters)
            elif query_type == 'find_related_content':
                return self._find_related_content(parameters)
            elif query_type == 'get_cluster_info':
                return self._get_cluster_info(parameters)
            else:
                return {'error': f'Unknown query type: {query_type}'}

        except Exception as e:
            logger.error(f"Failed to query knowledge graph: {e}")
            return {'error': str(e)}

    async def _find_similar_boats(self, parameters: Dict[str, Any]) -> Dict[str, Any]:
        """Find boats similar to given criteria"""
        target_make = parameters.get('make', '').lower()
        target_length = parameters.get('length')
        target_year = parameters.get('year')

        similar_boats = []

        for node_id, node in self.knowledge_graph['nodes'].items():
            if node['properties']['content_type'] != 'boat_listing':
                continue

            props = node['properties']
            similarity_score = 0.0

            # Make similarity
            if target_make and props.get('make', '').lower() == target_make:
                similarity_score += 0.4

            # Length similarity
            if target_length and props.get('length'):
                length_diff = abs(props['length'] - target_length) / target_length
                if length_diff < 0.2:
                    similarity_score += 0.3

            # Year similarity
            if target_year and props.get('year'):
                year_diff = abs(props['year'] - target_year)
                if year_diff <= 5:
                    similarity_score += 0.3

            if similarity_score >= 0.5:
                similar_boats.append({
                    'node_id': node_id,
                    'similarity_score': similarity_score,
                    'properties': props
                })

        return {
            'similar_boats': sorted(similar_boats, key=lambda x: x['similarity_score'], reverse=True),
            'count': len(similar_boats)
        }

    def _get_boat_price_range(self, parameters: Dict[str, Any]) -> Dict[str, Any]:
        """Get price range information for boats"""
        boat_make = parameters.get('make', '').lower()

        prices = []
        for node in self.knowledge_graph['nodes'].values():
            if (node['properties']['content_type'] == 'boat_listing' and
                node['properties'].get('price')):

                if not boat_make or node['properties'].get('make', '').lower() == boat_make:
                    prices.append(node['properties']['price'])

        if not prices:
            return {'error': 'No price data found'}

        return {
            'min_price': min(prices),
            'max_price': max(prices),
            'avg_price': sum(prices) / len(prices),
            'price_count': len(prices)
        }

    def _find_related_content(self, parameters: Dict[str, Any]) -> Dict[str, Any]:
        """Find content related to a specific node"""
        node_id = parameters.get('node_id')
        if not node_id or node_id not in self.knowledge_graph['nodes']:
            return {'error': 'Node not found'}

        node = self.knowledge_graph['nodes'][node_id]
        related_content = []

        for relationship in node.get('relationships', []):
            target_id = relationship['target']
            if target_id in self.knowledge_graph['nodes']:
                related_content.append({
                    'node_id': target_id,
                    'relationship_type': relationship['type'],
                    'weight': relationship['weight'],
                    'properties': self.knowledge_graph['nodes'][target_id]['properties']
                })

        return {
            'related_content': sorted(related_content, key=lambda x: x['weight'], reverse=True),
            'count': len(related_content)
        }

    def _get_cluster_info(self, parameters: Dict[str, Any]) -> Dict[str, Any]:
        """Get information about content clusters"""
        cluster_type = parameters.get('cluster_type')

        clusters = []
        for cluster_id, cluster in self.knowledge_graph['clusters'].items():
            if not cluster_type or cluster['cluster_type'] == cluster_type:
                clusters.append({
                    'cluster_id': cluster_id,
                    'size': cluster['size'],
                    'type': cluster['cluster_type'],
                    'center_node': cluster['center_node']
                })

        return {
            'clusters': sorted(clusters, key=lambda x: x['size'], reverse=True),
            'count': len(clusters)
        }

    def get_graph_metrics(self) -> Dict[str, Any]:
        """Get graph metrics"""
        return {
            **self.graph_metrics,
            'graph_summary': self._generate_graph_summary(),
            'relationship_distribution': self._get_relationship_distribution(),
            'quality_distribution': self._get_quality_distribution()
        }

    def _get_relationship_distribution(self) -> Dict[str, int]:
        """Get distribution of relationship types"""
        distribution = defaultdict(int)
        for edge in self.knowledge_graph['edges'].values():
            distribution[edge['type']] += 1
        return dict(distribution)

    def _get_quality_distribution(self) -> Dict[str, int]:
        """Get distribution of content quality"""
        distribution = {'high': 0, 'medium': 0, 'low': 0}

        for node in self.knowledge_graph['nodes'].values():
            quality = node['properties']['quality_score']
            if quality >= 0.7:
                distribution['high'] += 1
            elif quality >= 0.4:
                distribution['medium'] += 1
            else:
                distribution['low'] += 1

        return distribution

    async def cleanup(self) -> bool:
        """Clean up knowledge graph builder resources"""
        try:
            # Reset the graph
            self._reset_graph()

            # Clear relationship types configuration
            self.relationship_types.clear()
            self.relationship_types = {
                'similar_content': 0.8,
                'related_content': 0.6,
                'same_boat_model': 0.9,
                'same_manufacturer': 0.7,
                'similar_specifications': 0.75,
                'price_comparison': 0.65,
                'location_based': 0.5,
                'temporal_relationship': 0.4
            }

            logger.info("Knowledge graph builder cleaned up successfully")
            return True

        except Exception as e:
            logger.error(f"Error during knowledge graph builder cleanup: {e}")
            return False
