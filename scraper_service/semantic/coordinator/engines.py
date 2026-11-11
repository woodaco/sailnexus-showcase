"""Decision engines + small helpers used by SemanticCoordinator."""

from typing import Any, Dict, List

import structlog

logger = structlog.get_logger(__name__)
from ..semantic_clustering_engine import ClusteringAlgorithm
from .models import DecisionContext, DecisionType, SemanticDecision


class DecisionEnginesMixin:
    # Decision Engine Implementations

    async def _decide_content_classification(
        self,
        context: DecisionContext,
        analysis: Dict[str, Any]
    ) -> SemanticDecision:
        """Decide on content classification strategy"""

        input_data = context.input_data
        content = input_data.get('content', '')


        # Analyze content characteristics
        content_length = len(content)
        has_structured_data = ':' in content or '|' in content
        has_numeric_data = any(c.isdigit() for c in content)

        # Determine classification strategy
        if content_length > 1000 and has_structured_data:
            classification_method = 'llm_enhanced'
            confidence = 0.9
        elif has_numeric_data and content_length > 200:
            classification_method = 'hybrid_analysis'
            confidence = 0.8
        elif content_length > 100:
            classification_method = 'semantic_analysis'
            confidence = 0.7
        else:
            classification_method = 'basic_rules'
            confidence = 0.6

        reasoning = [
            f"Content length: {content_length} characters",
            f"Structured data present: {has_structured_data}",
            f"Numeric data present: {has_numeric_data}",
            f"Selected method: {classification_method}"
        ]

        return SemanticDecision(
            decision_type=DecisionType.CONTENT_CLASSIFICATION,
            recommendation={
                'method': classification_method,
                'priority': 'high' if confidence > 0.8 else 'medium',
                'expected_accuracy': confidence
            },
            confidence_score=confidence,
            reasoning=reasoning,
            expected_impact={
                'accuracy_improvement': 0.1 if classification_method == 'llm_enhanced' else 0.05,
                'processing_time_ms': 500 if classification_method == 'llm_enhanced' else 100
            },
            fallback_options=[
                {'method': 'semantic_analysis', 'confidence': 0.7},
                {'method': 'basic_rules', 'confidence': 0.5}
            ],
            execution_priority=1,
            resource_requirements={
                'cpu_intensive': classification_method == 'llm_enhanced',
                'memory_mb': 50 if classification_method == 'basic_rules' else 200
            }
        )

    async def _decide_clustering_strategy(
        self,
        context: DecisionContext,
        analysis: Dict[str, Any]
    ) -> SemanticDecision:
        """Decide on clustering strategy"""

        input_data = context.input_data
        item_count = input_data.get('item_count', 0)
        content_diversity = input_data.get('content_diversity', 0.5)
        resource_constraints = context.resource_constraints

        # Analyze optimal clustering approach
        if item_count < 20:
            algorithm = ClusteringAlgorithm.HIERARCHICAL
            confidence = 0.8
        elif item_count > 1000:
            algorithm = ClusteringAlgorithm.KMEANS
            confidence = 0.9
        elif content_diversity > 0.7:
            algorithm = ClusteringAlgorithm.DBSCAN
            confidence = 0.8
        else:
            algorithm = ClusteringAlgorithm.SEMANTIC_HYBRID
            confidence = 0.85

        # Consider resource constraints
        if resource_constraints.get('memory_limited'):
            if algorithm in [ClusteringAlgorithm.HIERARCHICAL, ClusteringAlgorithm.DBSCAN]:
                algorithm = ClusteringAlgorithm.KMEANS
                confidence *= 0.9

        reasoning = [
            f"Item count: {item_count}",
            f"Content diversity: {content_diversity}",
            f"Resource constraints: {resource_constraints}",
            f"Selected algorithm: {algorithm.value}"
        ]

        return SemanticDecision(
            decision_type=DecisionType.CLUSTERING_STRATEGY,
            recommendation={
                'algorithm': algorithm.value,
                'min_cluster_size': max(3, item_count // 20),
                'similarity_threshold': 0.8 if content_diversity < 0.5 else 0.7
            },
            confidence_score=confidence,
            reasoning=reasoning,
            expected_impact={
                'clustering_quality': confidence,
                'processing_time_ms': self._estimate_clustering_time(algorithm, item_count)
            },
            fallback_options=[
                {'algorithm': ClusteringAlgorithm.SEMANTIC_HYBRID.value, 'confidence': 0.75}
            ],
            execution_priority=2,
            resource_requirements={
                'cpu_intensive': algorithm != ClusteringAlgorithm.KMEANS,
                'memory_mb': item_count * 2
            }
        )

    async def _decide_quality_threshold(
        self,
        context: DecisionContext,
        analysis: Dict[str, Any]
    ) -> SemanticDecision:
        """Decide on quality threshold for content filtering"""

        input_data = context.input_data
        current_quality_dist = input_data.get('quality_distribution', {})
        business_priorities = context.business_priorities

        # Analyze quality distribution
        avg_quality = current_quality_dist.get('avg_quality', 0.7)
        quality_variance = current_quality_dist.get('variance', 0.1)

        # Consider business priorities
        precision_priority = business_priorities.get('precision_over_recall', 0.7)
        volume_requirements = business_priorities.get('min_items_per_hour', 100)

        # Determine optimal threshold
        if precision_priority > 0.8:
            # High precision needed
            threshold = min(avg_quality + quality_variance, 0.9)
            confidence = 0.9
        elif volume_requirements > 500:
            # High volume needed
            threshold = max(avg_quality - quality_variance, 0.5)
            confidence = 0.8
        else:
            # Balanced approach
            threshold = avg_quality
            confidence = 0.85

        reasoning = [
            f"Average quality: {avg_quality:.2f}",
            f"Quality variance: {quality_variance:.2f}",
            f"Precision priority: {precision_priority}",
            f"Volume requirements: {volume_requirements}",
            f"Recommended threshold: {threshold:.2f}"
        ]

        return SemanticDecision(
            decision_type=DecisionType.QUALITY_THRESHOLD,
            recommendation={
                'threshold': threshold,
                'dynamic_adjustment': True,
                'monitoring_interval_minutes': 15
            },
            confidence_score=confidence,
            reasoning=reasoning,
            expected_impact={
                'precision_change': (threshold - avg_quality) * precision_priority,
                'recall_change': -(threshold - avg_quality) * (1 - precision_priority)
            },
            fallback_options=[
                {'threshold': avg_quality, 'confidence': 0.7}
            ],
            execution_priority=3,
            resource_requirements={'memory_mb': 10}
        )

    async def _decide_resource_allocation(
        self,
        context: DecisionContext,
        analysis: Dict[str, Any]
    ) -> SemanticDecision:
        """Decide on resource allocation across different operations"""

        workload_forecast = context.input_data.get('workload_forecast', {})
        resource_constraints = context.resource_constraints

        total_memory = resource_constraints.get('total_memory_mb', 4000)

        # Analyze current workload
        clustering_load = workload_forecast.get('clustering_items', 0)
        extraction_load = workload_forecast.get('extraction_items', 0)
        quality_check_load = workload_forecast.get('quality_items', 0)

        total_load = clustering_load + extraction_load + quality_check_load

        if total_load == 0:
            # Default allocation
            allocation = {
                'clustering': {'memory_mb': 1000, 'cpu_percent': 25},
                'extraction': {'memory_mb': 2000, 'cpu_percent': 50},
                'quality': {'memory_mb': 1000, 'cpu_percent': 25}
            }
            confidence = 0.6
        else:
            # Dynamic allocation based on workload
            clustering_ratio = clustering_load / total_load
            extraction_ratio = extraction_load / total_load
            quality_ratio = quality_check_load / total_load

            allocation = {
                'clustering': {
                    'memory_mb': int(total_memory * clustering_ratio * 0.8),
                    'cpu_percent': int(100 * clustering_ratio)
                },
                'extraction': {
                    'memory_mb': int(total_memory * extraction_ratio * 0.8),
                    'cpu_percent': int(100 * extraction_ratio)
                },
                'quality': {
                    'memory_mb': int(total_memory * quality_ratio * 0.8),
                    'cpu_percent': int(100 * quality_ratio)
                }
            }
            confidence = 0.85

        reasoning = [
            f"Total workload: {total_load} items",
            f"Clustering load: {clustering_load} ({clustering_load/total_load*100:.1f}%)" if total_load > 0 else "Clustering load: 0",
            f"Extraction load: {extraction_load} ({extraction_load/total_load*100:.1f}%)" if total_load > 0 else "Extraction load: 0",
            f"Quality load: {quality_check_load} ({quality_check_load/total_load*100:.1f}%)" if total_load > 0 else "Quality load: 0"
        ]

        return SemanticDecision(
            decision_type=DecisionType.RESOURCE_ALLOCATION,
            recommendation=allocation,
            confidence_score=confidence,
            reasoning=reasoning,
            expected_impact={
                'throughput_improvement': 0.2 if total_load > 0 else 0,
                'resource_efficiency': confidence
            },
            fallback_options=[
                {'equal_allocation': True, 'confidence': 0.5}
            ],
            execution_priority=1,
            resource_requirements={'immediate_implementation': True}
        )

    async def _decide_extraction_strategy(
        self,
        context: DecisionContext,
        analysis: Dict[str, Any]
    ) -> SemanticDecision:
        """Decide on extraction strategy based on content and context"""

        input_data = context.input_data
        website_structure = input_data.get('website_structure', {})
        content_complexity = input_data.get('content_complexity', 'medium')
        historical_success_rate = input_data.get('historical_success_rate', 0.7)

        # Analyze optimal extraction strategy
        if historical_success_rate > 0.8 and content_complexity == 'low':
            strategy = 'pattern_reuse'
            confidence = 0.9
        elif website_structure.get('javascript_heavy', False):
            strategy = 'dynamic_extraction'
            confidence = 0.8
        elif content_complexity == 'high':
            strategy = 'llm_guided_extraction'
            confidence = 0.85
        else:
            strategy = 'hybrid_extraction'
            confidence = 0.75

        reasoning = [
            f"Historical success rate: {historical_success_rate:.2f}",
            f"Content complexity: {content_complexity}",
            f"JavaScript heavy: {website_structure.get('javascript_heavy', False)}",
            f"Selected strategy: {strategy}"
        ]

        return SemanticDecision(
            decision_type=DecisionType.EXTRACTION_STRATEGY,
            recommendation={
                'strategy': strategy,
                'timeout_seconds': 30 if strategy == 'dynamic_extraction' else 10,
                'retry_attempts': 3 if historical_success_rate < 0.5 else 1
            },
            confidence_score=confidence,
            reasoning=reasoning,
            expected_impact={
                'success_rate_improvement': 0.1 if strategy == 'llm_guided_extraction' else 0.05,
                'processing_time_ms': 2000 if strategy == 'llm_guided_extraction' else 500
            },
            fallback_options=[
                {'strategy': 'hybrid_extraction', 'confidence': 0.7}
            ],
            execution_priority=2,
            resource_requirements={
                'llm_access': strategy == 'llm_guided_extraction',
                'browser_session': strategy == 'dynamic_extraction'
            }
        )

    async def _decide_deduplication_method(
        self,
        context: DecisionContext,
        analysis: Dict[str, Any]
    ) -> SemanticDecision:
        """Decide on deduplication method based on data characteristics"""

        input_data = context.input_data
        data_volume = input_data.get('data_volume', 0)
        duplicate_likelihood = input_data.get('duplicate_likelihood', 0.3)
        accuracy_requirements = input_data.get('accuracy_requirements', 0.8)

        # Choose deduplication method
        if data_volume > 10000:
            method = 'hash_based'
            confidence = 0.8
        elif duplicate_likelihood > 0.7 and accuracy_requirements > 0.9:
            method = 'semantic_similarity'
            confidence = 0.9
        elif duplicate_likelihood > 0.4:
            method = 'hybrid_deduplication'
            confidence = 0.85
        else:
            method = 'basic_field_comparison'
            confidence = 0.7

        reasoning = [
            f"Data volume: {data_volume}",
            f"Duplicate likelihood: {duplicate_likelihood:.2f}",
            f"Accuracy requirements: {accuracy_requirements:.2f}",
            f"Selected method: {method}"
        ]

        return SemanticDecision(
            decision_type=DecisionType.DEDUPLICATION_METHOD,
            recommendation={
                'method': method,
                'similarity_threshold': 0.95 if method == 'semantic_similarity' else 0.8,
                'batch_size': min(1000, data_volume // 10)
            },
            confidence_score=confidence,
            reasoning=reasoning,
            expected_impact={
                'duplicate_detection_rate': confidence,
                'processing_time_ms': 100 if method == 'basic_field_comparison' else 1000
            },
            fallback_options=[
                {'method': 'basic_field_comparison', 'confidence': 0.6}
            ],
            execution_priority=3,
            resource_requirements={
                'vector_service': method in ['semantic_similarity', 'hybrid_deduplication']
            }
        )

    async def _decide_enrichment_priority(
        self,
        context: DecisionContext,
        analysis: Dict[str, Any]
    ) -> SemanticDecision:
        """Decide on data enrichment priorities"""

        input_data = context.input_data
        data_completeness = input_data.get('data_completeness', {})
        business_value_fields = input_data.get('business_value_fields', [])

        # Analyze missing fields and prioritize enrichment
        enrichment_priorities = []

        for field, completeness in data_completeness.items():
            if completeness < 0.8:
                priority_score = 1 - completeness
                if field in business_value_fields:
                    priority_score *= 2  # Double priority for business-critical fields

                enrichment_priorities.append({
                    'field': field,
                    'priority_score': priority_score,
                    'current_completeness': completeness
                })

        # Sort by priority
        enrichment_priorities.sort(key=lambda x: x['priority_score'], reverse=True)

        reasoning = [
            f"Total fields analyzed: {len(data_completeness)}",
            f"Business value fields: {len(business_value_fields)}",
            f"Top priority field: {enrichment_priorities[0]['field'] if enrichment_priorities else 'none'}"
        ]

        confidence = 0.8 if enrichment_priorities else 0.3

        return SemanticDecision(
            decision_type=DecisionType.ENRICHMENT_PRIORITY,
            recommendation={
                'priority_fields': enrichment_priorities[:5],  # Top 5 fields
                'enrichment_methods': self._suggest_enrichment_methods(enrichment_priorities[:5]),
                'batch_processing': len(enrichment_priorities) > 3
            },
            confidence_score=confidence,
            reasoning=reasoning,
            expected_impact={
                'data_completeness_improvement': sum(1 - item['current_completeness'] for item in enrichment_priorities[:5]) / 5 if enrichment_priorities else 0,
                'business_value_increase': len([item for item in enrichment_priorities[:5] if item['field'] in business_value_fields]) * 0.1
            },
            fallback_options=[
                {'random_enrichment': True, 'confidence': 0.2}
            ],
            execution_priority=4,
            resource_requirements={
                'external_apis': True,
                'processing_time_hours': len(enrichment_priorities) * 0.1
            }
        )

    # Helper and utility methods

    def _estimate_clustering_time(self, algorithm: ClusteringAlgorithm, item_count: int) -> float:
        """Estimate clustering processing time"""
        base_times = {
            ClusteringAlgorithm.KMEANS: 0.1,
            ClusteringAlgorithm.DBSCAN: 0.2,
            ClusteringAlgorithm.HIERARCHICAL: 0.3,
            ClusteringAlgorithm.SEMANTIC_HYBRID: 0.25,
            ClusteringAlgorithm.MARKET_BASED: 0.15
        }

        base_time = base_times.get(algorithm, 0.2)
        return base_time * item_count

    def _suggest_enrichment_methods(self, priority_fields: List[Dict[str, Any]]) -> Dict[str, str]:
        """Suggest enrichment methods for priority fields"""
        method_mapping = {
            'price': 'market_analysis',
            'location': 'geocoding_service',
            'specifications': 'manufacturer_database',
            'images': 'image_analysis_api',
            'description': 'llm_enhancement'
        }

        methods = {}
        for field_info in priority_fields:
            field = field_info['field']
            for key, method in method_mapping.items():
                if key in field.lower():
                    methods[field] = method
                    break
            else:
                methods[field] = 'general_enrichment'

        return methods
