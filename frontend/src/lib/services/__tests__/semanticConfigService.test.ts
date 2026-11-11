import {
  mapSemanticConfiguration,
  toSemanticConfigurationPayload,
  rollupQualityMetrics,
  type SemanticConfiguration,
} from '../semanticConfigService';
import type { SemanticPerformanceMetricsDto } from '$lib/types/semanticIntelligence';

describe('mapSemanticConfiguration', () => {
  it('maps the snake_case backend fields onto the camelCase shape', () => {
    const result = mapSemanticConfiguration({
      clustering_algorithm: 'dbscan',
      min_cluster_size: 5,
      max_clusters: 12,
      similarity_threshold: 0.8,
      scheduled_clustering_enabled: true,
      recommendation_max_items: 25,
      personalization_weight: 0.42,
      market_analysis_scope: 'narrow',
      forecast_days: 90,
    });

    expect(result).toEqual<SemanticConfiguration>({
      clusteringAlgorithm: 'dbscan',
      minClusterSize: 5,
      maxClusters: 12,
      similarityThreshold: 0.8,
      scheduledClusteringEnabled: true,
      recommendationMaxItems: 25,
      recommendationPersonalizationWeight: 0.42,
      marketAnalysisScope: 'narrow',
      forecastDays: 90,
    });
  });

  it('applies defaults for every missing field (older API revisions)', () => {
    const result = mapSemanticConfiguration({});
    expect(result).toEqual<SemanticConfiguration>({
      clusteringAlgorithm: 'kmeans',
      minClusterSize: 3,
      maxClusters: 20,
      similarityThreshold: 0.7,
      scheduledClusteringEnabled: false,
      recommendationMaxItems: 10,
      recommendationPersonalizationWeight: 0.5,
      marketAnalysisScope: 'comprehensive',
      forecastDays: 30,
    });
  });

  it('falls back to defaults when numeric fields are 0 (uses ||, not ??)', () => {
    // Documented behavior: || means 0 is treated as missing.
    const result = mapSemanticConfiguration({
      min_cluster_size: 0,
      similarity_threshold: 0,
      forecast_days: 0,
    });
    expect(result.minClusterSize).toBe(3);
    expect(result.similarityThreshold).toBe(0.7);
    expect(result.forecastDays).toBe(30);
  });

  it('falls back to default false when boolean is missing (no specific override)', () => {
    const result = mapSemanticConfiguration({});
    expect(result.scheduledClusteringEnabled).toBe(false);
  });

  it('honors true for the boolean field', () => {
    const result = mapSemanticConfiguration({ scheduled_clustering_enabled: true });
    expect(result.scheduledClusteringEnabled).toBe(true);
  });
});

describe('toSemanticConfigurationPayload', () => {
  it('builds a snake_case payload from a partial frontend config', () => {
    const payload = toSemanticConfigurationPayload({
      clusteringAlgorithm: 'dbscan',
      forecastDays: 14,
    });
    expect(payload).toEqual({
      clustering_algorithm: 'dbscan',
      min_cluster_size: undefined,
      max_clusters: undefined,
      similarity_threshold: undefined,
      scheduled_clustering_enabled: undefined,
      recommendation_max_items: undefined,
      personalization_weight: undefined,
      market_analysis_scope: undefined,
      forecast_days: 14,
    });
  });

  it('round-trips a fully-populated config through the snake_case payload back to camelCase', () => {
    const original: SemanticConfiguration = {
      clusteringAlgorithm: 'kmeans',
      minClusterSize: 4,
      maxClusters: 25,
      similarityThreshold: 0.65,
      scheduledClusteringEnabled: true,
      recommendationMaxItems: 15,
      recommendationPersonalizationWeight: 0.33,
      marketAnalysisScope: 'comprehensive',
      forecastDays: 45,
    };

    const payload = toSemanticConfigurationPayload(original);
    const reconstituted = mapSemanticConfiguration(payload);

    expect(reconstituted).toEqual(original);
  });
});

describe('rollupQualityMetrics', () => {
  function dto(overrides: Partial<SemanticPerformanceMetricsDto> = {}): SemanticPerformanceMetricsDto {
    return {
      totalAnalyses: 0,
      successfulAnalyses: 0,
      failedAnalyses: 0,
      averageConfidenceScore: 0,
      averageProcessingTime: 0,
      ...overrides,
    } as SemanticPerformanceMetricsDto;
  }

  it('rolls up totals + computes successRate as a percentage', () => {
    const result = rollupQualityMetrics(dto({
      totalAnalyses: 200,
      successfulAnalyses: 150,
      failedAnalyses: 50,
      averageConfidenceScore: 0.82,
      averageProcessingTime: 250,
    }));

    expect(result.totalAnalyses).toBe(200);
    expect(result.successfulAnalyses).toBe(150);
    expect(result.failedAnalyses).toBe(50);
    expect(result.averageConfidence).toBe(0.82);
    expect(result.averageProcessingTime).toBe(250);
    expect(result.successRate).toBe(75);
  });

  it('defaults missing numeric fields to 0', () => {
    // Pass a sparse DTO that omits everything.
    const result = rollupQualityMetrics({} as SemanticPerformanceMetricsDto);
    expect(result.totalAnalyses).toBe(0);
    expect(result.successfulAnalyses).toBe(0);
    expect(result.failedAnalyses).toBe(0);
    expect(result.averageConfidence).toBe(0);
    expect(result.averageProcessingTime).toBe(0);
    expect(result.successRate).toBe(0);
  });

  it('returns successRate=0 when totalAnalyses is 0 (no divide-by-zero NaN/Infinity)', () => {
    const result = rollupQualityMetrics(dto({ totalAnalyses: 0, successfulAnalyses: 5 }));
    expect(result.successRate).toBe(0);
    expect(Number.isFinite(result.successRate)).toBe(true);
  });

  it('handles 100% success rate cleanly', () => {
    const result = rollupQualityMetrics(dto({ totalAnalyses: 10, successfulAnalyses: 10 }));
    expect(result.successRate).toBe(100);
  });
});
