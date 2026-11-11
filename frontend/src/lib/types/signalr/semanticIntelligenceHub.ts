// Auto-derived from Constants/SignalRMethods.cs (SemanticIntelligence).
// Single source of truth for SemanticIntelligenceHub broadcast payloads.

export interface SemanticConfigurationUpdatedPayload {
  configurationId: string;
  changes?: Record<string, unknown>;
  timestamp: string;
}

export interface SemanticHubAnalysisLifecyclePayload {
  analysisId: string;
  scraperId?: number;
  message?: string;
  timestamp: string;
}

export interface SemanticAnalysisErrorPayload {
  analysisId?: string;
  error: string;
  details?: Record<string, unknown>;
  timestamp: string;
}

export interface SemanticAnalysisProgressPayload {
  analysisId: string;
  progress: number;
  stage?: string;
  itemsProcessed?: number;
  itemsTotal?: number;
  timestamp: string;
}

export interface SemanticClusteringUpdatePayload {
  analysisId?: string;
  clusters: unknown[];
  timestamp: string;
}

export interface SemanticMarketIntelligenceUpdatePayload {
  segment?: string;
  data: Record<string, unknown>;
  timestamp: string;
}

export interface SemanticInsightPayload {
  insightId: string;
  type: string;
  message: string;
  data?: Record<string, unknown>;
  timestamp: string;
}

export interface LearningOptimizationCompletedPayload {
  jobId: string;
  metrics?: Record<string, number>;
  durationMs?: number;
  timestamp: string;
}

export interface InsightGeneratedPayload {
  insightId: string;
  category: string;
  data: Record<string, unknown>;
  timestamp: string;
}

export interface SystemHealthUpdatePayload {
  component: string;
  status: string;
  details?: Record<string, unknown>;
  timestamp: string;
}

export interface PerformanceMetricsPayload {
  metrics: Record<string, number>;
  timestamp: string;
}

export interface TrendAnalysisPayload {
  segment?: string;
  trends: unknown[];
  timestamp: string;
}

export interface MarketTrendDetectedPayload {
  trendId: string;
  segment?: string;
  direction: 'up' | 'down' | 'stable';
  confidence: number;
  timestamp: string;
}

export interface LearningEventPayload {
  eventType: string;
  details?: Record<string, unknown>;
  timestamp: string;
}

export interface SemanticIntelligenceHubEvents {
  ConfigurationUpdated: SemanticConfigurationUpdatedPayload;
  AnalysisStarted: SemanticHubAnalysisLifecyclePayload;
  AnalysisFinished: SemanticHubAnalysisLifecyclePayload;
  AnalysisCompleted: SemanticHubAnalysisLifecyclePayload;
  AnalysisError: SemanticAnalysisErrorPayload;
  AnalysisProgressUpdate: SemanticAnalysisProgressPayload;
  ClusteringUpdate: SemanticClusteringUpdatePayload;
  MarketIntelligenceUpdate: SemanticMarketIntelligenceUpdatePayload;
  SemanticInsight: SemanticInsightPayload;
  LearningOptimizationCompleted: LearningOptimizationCompletedPayload;
  InsightGenerated: InsightGeneratedPayload;
  SystemHealthUpdate: SystemHealthUpdatePayload;
  PerformanceMetrics: PerformanceMetricsPayload;
  TrendAnalysis: TrendAnalysisPayload;
  MarketTrendDetected: MarketTrendDetectedPayload;
  LearningEventOccurred: LearningEventPayload;
  AdaptiveLearningEvent: LearningEventPayload;
  SemanticSystemHealthUpdate: SystemHealthUpdatePayload;
}
