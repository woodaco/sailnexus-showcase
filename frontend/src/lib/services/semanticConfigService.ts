/**
 * Pure mappers for the semantic intelligence admin configuration and
 * quality metrics summary.
 *
 * Extracted from semanticStore.svelte.ts (Phase F2). The store keeps
 * its full reactive surface — these helpers just hold the shape-
 * shuffling that turns the snake_case backend payload into the
 * camelCase frontend type, and the rollup arithmetic that turns
 * SemanticPerformanceMetricsDto into a QualityMetrics summary card.
 *
 * Stateless. Never imports from `../stores/*`.
 */
import type { SemanticPerformanceMetricsDto } from '../types/semanticIntelligence';

export interface SemanticConfiguration {
	clusteringAlgorithm: string;
	minClusterSize: number;
	maxClusters: number;
	similarityThreshold: number;
	scheduledClusteringEnabled: boolean;
	recommendationMaxItems: number;
	recommendationPersonalizationWeight: number;
	marketAnalysisScope: string;
	forecastDays: number;
}

export interface QualityMetrics {
	totalAnalyses: number;
	successfulAnalyses: number;
	failedAnalyses: number;
	averageConfidence: number;
	averageProcessingTime: number;
	successRate: number;
}

/**
 * Map the backend snake_case configuration response onto the canonical
 * frontend SemanticConfiguration shape, applying sensible defaults for
 * any field the backend omits (older API revisions).
 */
export function mapSemanticConfiguration(raw: Record<string, unknown>): SemanticConfiguration {
	return {
		clusteringAlgorithm: (raw.clustering_algorithm as string) || 'kmeans',
		minClusterSize: (raw.min_cluster_size as number) || 3,
		maxClusters: (raw.max_clusters as number) || 20,
		similarityThreshold: (raw.similarity_threshold as number) || 0.7,
		scheduledClusteringEnabled: (raw.scheduled_clustering_enabled as boolean) || false,
		recommendationMaxItems: (raw.recommendation_max_items as number) || 10,
		recommendationPersonalizationWeight: (raw.personalization_weight as number) || 0.5,
		marketAnalysisScope: (raw.market_analysis_scope as string) || 'comprehensive',
		forecastDays: (raw.forecast_days as number) || 30,
	};
}

/**
 * Build the snake_case payload the PUT /configuration endpoint expects
 * from a partial frontend SemanticConfiguration.
 */
export function toSemanticConfigurationPayload(
	config: Partial<SemanticConfiguration>
): Record<string, unknown> {
	return {
		clustering_algorithm: config.clusteringAlgorithm,
		min_cluster_size: config.minClusterSize,
		max_clusters: config.maxClusters,
		similarity_threshold: config.similarityThreshold,
		scheduled_clustering_enabled: config.scheduledClusteringEnabled,
		recommendation_max_items: config.recommendationMaxItems,
		personalization_weight: config.recommendationPersonalizationWeight,
		market_analysis_scope: config.marketAnalysisScope,
		forecast_days: config.forecastDays,
	};
}

/**
 * Roll up a raw performance-metrics DTO into the smaller QualityMetrics
 * summary card used by the admin UI. Guards against zero-total divisions
 * so the success-rate is always finite.
 */
export function rollupQualityMetrics(data: SemanticPerformanceMetricsDto): QualityMetrics {
	return {
		totalAnalyses: data.totalAnalyses || 0,
		successfulAnalyses: data.successfulAnalyses || 0,
		failedAnalyses: data.failedAnalyses || 0,
		averageConfidence: data.averageConfidenceScore || 0,
		averageProcessingTime: data.averageProcessingTime || 0,
		successRate:
			(data.totalAnalyses ?? 0) > 0
				? ((data.successfulAnalyses || 0) / (data.totalAnalyses as number)) * 100
				: 0,
	};
}
