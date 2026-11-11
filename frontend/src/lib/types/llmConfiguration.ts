// Server URLs are managed via LlmServers for load balancing
export interface LlmConfiguration {
  id: number;
  modelName: string;

  // Vision model settings
  visionModelName: string;
  visionEnabled: boolean;

  // Embedding model settings
  embeddingModelName: string;
  embeddingEnabled: boolean;
  embeddingDimension: number;
  embeddingTimeoutSeconds: number;

  maxTokens: number;
  temperature: number;
  contextWindowSize: number;
  numPredict: number;
  // Nullable override: when null, Python's TokenBudget derives
  // content_tokens = contextWindowSize - numPredict - promptOverhead - safetyMargin.
  // When set, the .NET validator enforces that the override fits the equation
  // and returns 400 with the full equation if it doesn't.
  maxContentTokens: number | null;

  // Timeout settings
  timeoutSeconds: number;
  conditionAnalysisTimeoutSeconds: number;
  marketPredictionTimeoutSeconds: number;
  negotiationStrategyTimeoutSeconds: number;
  authenticityCheckTimeoutSeconds: number;
  naturalLanguageSearchTimeoutSeconds: number;
  dataExtractionTimeoutSeconds: number;
  sailboatDataExtractionTimeoutSeconds: number;
  enrichmentTotalTimeoutSeconds: number;
  boatResearchTimeoutSeconds: number;
  textGenerationTimeoutSeconds: number;
  semanticRecommendationsTimeoutSeconds: number;
  semanticSearchTimeoutSeconds: number;
  semanticInvestmentAnalysisTimeoutSeconds: number;
  semanticTrackingTimeoutSeconds: number;

  topK: number;
  topP: number;
  isEnabled: boolean;
  autoDownloadModels: boolean;

  // Provider settings
  defaultProviderId?: number | null;
  enableCloudFallback: boolean;
  enableCostTracking: boolean;
  serverSelectionStrategy?: string;

  // LLM-guided URL ranking
  enableLlmUrlRanking: boolean;
  maxLlmUrlRankingCallsPerRun: number;
  maxLlmUrlRankingCallsPerDomain: number;
  llmUrlRankingBatchSize: number;

  // URL pattern learning cache thresholds
  urlPatternCacheMinConfidence: number;
  urlPatternCacheMinSupport: number;
  urlPatternStalenessDays: number;
  enableUrlEmbeddingFastPath: boolean;

  // Extraction behavior settings
  extractionMaxRetries: number;
  extractionRetryDelaySeconds: number;
  extractionCircuitBreakerFailureThreshold: number;
  extractionCircuitBreakerRecoverySeconds: number;
  extractionCircuitBreakerSuccessThreshold: number;
  extractionPatternCacheTtlSeconds: number;
  extractionPatternCacheMaxEntries: number;
  extractionPatternMinSimilarity: number;
  extractionBaseConfidence: number;
  sailboatDataQualityThreshold: number;

  createdAt?: string;
  updatedAt?: string;
}

export interface UpdateLlmConfigurationRequest {
  // Vision model settings
  visionEnabled?: boolean;

  // Embedding model settings
  embeddingEnabled?: boolean;
  embeddingDimension?: number;
  embeddingTimeoutSeconds?: number;

  maxTokens?: number;
  temperature?: number;
  contextWindowSize?: number;
  numPredict?: number;
  // Null means "leave the override as-is"; a number sets/updates the override.
  // Clearing an existing override back to null (i.e. derived) requires a reset.
  maxContentTokens?: number | null;

  // Timeout settings
  timeoutSeconds?: number;
  conditionAnalysisTimeoutSeconds?: number;
  marketPredictionTimeoutSeconds?: number;
  negotiationStrategyTimeoutSeconds?: number;
  authenticityCheckTimeoutSeconds?: number;
  naturalLanguageSearchTimeoutSeconds?: number;
  dataExtractionTimeoutSeconds?: number;
  sailboatDataExtractionTimeoutSeconds?: number;
  enrichmentTotalTimeoutSeconds?: number;
  boatResearchTimeoutSeconds?: number;
  textGenerationTimeoutSeconds?: number;
  semanticRecommendationsTimeoutSeconds?: number;
  semanticSearchTimeoutSeconds?: number;
  semanticInvestmentAnalysisTimeoutSeconds?: number;
  semanticTrackingTimeoutSeconds?: number;

  topK?: number;
  topP?: number;
  isEnabled?: boolean;
  autoDownloadModels?: boolean;

  // Provider settings
  defaultProviderId?: number | null;
  enableCloudFallback?: boolean;
  enableCostTracking?: boolean;
  serverSelectionStrategy?: string;

  // LLM-guided URL ranking
  enableLlmUrlRanking?: boolean;
  maxLlmUrlRankingCallsPerRun?: number;
  maxLlmUrlRankingCallsPerDomain?: number;
  llmUrlRankingBatchSize?: number;

  // URL pattern learning cache thresholds
  urlPatternCacheMinConfidence?: number;
  urlPatternCacheMinSupport?: number;
  urlPatternStalenessDays?: number;
  enableUrlEmbeddingFastPath?: boolean;

  // Extraction behavior settings
  extractionMaxRetries?: number;
  extractionRetryDelaySeconds?: number;
  extractionCircuitBreakerFailureThreshold?: number;
  extractionCircuitBreakerRecoverySeconds?: number;
  extractionCircuitBreakerSuccessThreshold?: number;
  extractionPatternCacheTtlSeconds?: number;
  extractionPatternCacheMaxEntries?: number;
  extractionPatternMinSimilarity?: number;
  extractionBaseConfidence?: number;
  sailboatDataQualityThreshold?: number;
}
