"""Cluster discovery + graph insights / recommendations."""

from datetime import datetime, timezone
from typing import Any, Dict, List, Set
from collections import defaultdict

import structlog

logger = structlog.get_logger(__name__)
class ClustersInsightsMixin:
    async def _build_content_clusters(self):
        """Build content clusters using graph relationships"""
        try:
            logger.info("Building content clusters")

            visited_nodes = set()
            cluster_id = 0

            for node_id in self.knowledge_graph['nodes'].keys():
                if node_id not in visited_nodes:
                    cluster = self._find_connected_cluster(node_id, visited_nodes)
                    if len(cluster) > 1:  # Only create clusters with multiple nodes
                        cluster_name = f"cluster_{cluster_id}"
                        self.knowledge_graph['clusters'][cluster_name] = {
                            'id': cluster_name,
                            'nodes': list(cluster),
                            'size': len(cluster),
                            'center_node': self._find_cluster_center(cluster),
                            'cluster_type': self._determine_cluster_type(cluster),
                            'created_at': datetime.now(timezone.utc).isoformat()
                        }
                        cluster_id += 1
                        self.graph_metrics['clusters_identified'] += 1

            logger.info(f"Built {len(self.knowledge_graph['clusters'])} content clusters")

        except Exception as e:
            logger.error(f"Failed to build content clusters: {e}")

    def _find_connected_cluster(self, start_node: str, visited_nodes: Set[str]) -> Set[str]:
        """Find all nodes connected to the start node"""
        cluster = set()
        queue = [start_node]

        while queue:
            current_node = queue.pop(0)
            if current_node in visited_nodes:
                continue

            visited_nodes.add(current_node)
            cluster.add(current_node)

            # Add connected nodes to queue
            node = self.knowledge_graph['nodes'][current_node]
            for relationship in node.get('relationships', []):
                target = relationship['target']
                if target not in visited_nodes and relationship['weight'] >= 0.6:
                    queue.append(target)

        return cluster

    def _find_cluster_center(self, cluster: Set[str]) -> str:
        """Find the center node of a cluster (most connected)"""
        max_connections = 0
        center_node = list(cluster)[0]

        for node_id in cluster:
            node = self.knowledge_graph['nodes'][node_id]
            connection_count = len([r for r in node.get('relationships', [])
                                 if r['target'] in cluster])
            if connection_count > max_connections:
                max_connections = connection_count
                center_node = node_id

        return center_node

    def _determine_cluster_type(self, cluster: Set[str]) -> str:
        """Determine the primary type of a cluster"""
        type_counts = defaultdict(int)

        for node_id in cluster:
            node = self.knowledge_graph['nodes'][node_id]
            content_type = node['properties']['content_type']
            type_counts[content_type] += 1

        return max(type_counts.items(), key=lambda x: x[1])[0] if type_counts else 'mixed'

    async def _generate_graph_insights(self):
        """Generate insights from the knowledge graph"""
        try:
            insights = {
                'content_distribution': self._analyze_content_distribution(),
                'relationship_patterns': self._analyze_relationship_patterns(),
                'quality_analysis': self._analyze_quality_distribution(),
                'domain_coverage': self._analyze_domain_coverage(),
                'cluster_analysis': self._analyze_clusters(),
                'recommendations': self._generate_recommendations()
            }

            self.knowledge_graph['insights'] = insights

        except Exception as e:
            logger.error(f"Failed to generate graph insights: {e}")

    def _analyze_content_distribution(self) -> Dict[str, Any]:
        """Analyze distribution of content types"""
        distribution = defaultdict(int)
        quality_by_type = defaultdict(list)

        for node in self.knowledge_graph['nodes'].values():
            content_type = node['properties']['content_type']
            distribution[content_type] += 1
            quality_by_type[content_type].append(node['properties']['quality_score'])

        # Calculate average quality per type
        avg_quality = {}
        for content_type, scores in quality_by_type.items():
            avg_quality[content_type] = sum(scores) / len(scores)

        return {
            'type_counts': dict(distribution),
            'average_quality_by_type': avg_quality,
            'total_nodes': len(self.knowledge_graph['nodes'])
        }

    def _analyze_relationship_patterns(self) -> Dict[str, Any]:
        """Analyze relationship patterns in the graph"""
        relationship_types = defaultdict(int)
        avg_weights = defaultdict(list)

        for edge in self.knowledge_graph['edges'].values():
            rel_type = edge['type']
            relationship_types[rel_type] += 1
            avg_weights[rel_type].append(edge['weight'])

        # Calculate average weights
        avg_weight_by_type = {}
        for rel_type, weights in avg_weights.items():
            avg_weight_by_type[rel_type] = sum(weights) / len(weights)

        return {
            'relationship_type_counts': dict(relationship_types),
            'average_weights': avg_weight_by_type,
            'total_relationships': len(self.knowledge_graph['edges'])
        }

    def _analyze_quality_distribution(self) -> Dict[str, Any]:
        """Analyze quality score distribution"""
        scores = [node['properties']['quality_score']
                 for node in self.knowledge_graph['nodes'].values()]

        if not scores:
            return {}

        return {
            'mean_quality': sum(scores) / len(scores),
            'min_quality': min(scores),
            'max_quality': max(scores),
            'high_quality_count': len([s for s in scores if s > 0.7]),
            'low_quality_count': len([s for s in scores if s < 0.3])
        }

    def _analyze_domain_coverage(self) -> Dict[str, Any]:
        """Analyze domain coverage"""
        domains = defaultdict(int)

        for node in self.knowledge_graph['nodes'].values():
            domain = node['properties'].get('domain', 'unknown')
            domains[domain] += 1

        return {
            'unique_domains': len(domains),
            'domain_distribution': dict(domains),
            'top_domains': sorted(domains.items(), key=lambda x: x[1], reverse=True)[:10]
        }

    def _analyze_clusters(self) -> Dict[str, Any]:
        """Analyze cluster characteristics"""
        if not self.knowledge_graph['clusters']:
            return {}

        cluster_sizes = [cluster['size'] for cluster in self.knowledge_graph['clusters'].values()]
        cluster_types = [cluster['cluster_type'] for cluster in self.knowledge_graph['clusters'].values()]

        return {
            'total_clusters': len(self.knowledge_graph['clusters']),
            'average_cluster_size': sum(cluster_sizes) / len(cluster_sizes),
            'largest_cluster_size': max(cluster_sizes),
            'cluster_type_distribution': {t: cluster_types.count(t) for t in set(cluster_types)}
        }

    def _generate_recommendations(self) -> List[str]:
        """Generate actionable recommendations based on graph analysis"""
        recommendations = []

        insights = self.knowledge_graph.get('insights', {})

        # Content quality recommendations
        quality_analysis = insights.get('quality_analysis', {})
        if quality_analysis.get('low_quality_count', 0) > 0.3 * quality_analysis.get('high_quality_count', 1):
            recommendations.append("Consider improving content extraction quality - high ratio of low-quality content detected")

        # Relationship density recommendations
        relationship_patterns = insights.get('relationship_patterns', {})
        total_nodes = len(self.knowledge_graph['nodes'])
        total_edges = relationship_patterns.get('total_relationships', 0)
        if total_nodes > 10 and total_edges / total_nodes < 2:
            recommendations.append("Graph has low relationship density - consider adjusting similarity thresholds")

        # Cluster analysis recommendations
        cluster_analysis = insights.get('cluster_analysis', {})
        if cluster_analysis.get('total_clusters', 0) == 0 and total_nodes > 5:
            recommendations.append("No content clusters detected - content may be too diverse or similarity thresholds too high")

        # Domain coverage recommendations
        domain_coverage = insights.get('domain_coverage', {})
        if domain_coverage.get('unique_domains', 0) == 1:
            recommendations.append("Content limited to single domain - consider expanding crawling scope")

        return recommendations
