/**
 * Types for LLM request/response logging
 */

export interface LlmRequestLogDto {
  id: number;
  requestId: string;
  serverId?: number;
  serverUrl: string;
  serverName?: string;
  requestTimestamp: string;
  model: string;
  operationType: string;
  promptPreview?: string;
  fullPrompt?: string;
  systemPrompt?: string;
  temperature?: number;
  topK?: number;
  topP?: number;
  maxTokens?: number;
  contextWindowSize?: number;
  responsePreview?: string;
  fullResponse?: string;
  responseTimestamp?: string;
  promptTokens?: number;
  completionTokens?: number;
  totalTokens?: number;
  queueWaitMs?: number;
  generationMs?: number;
  totalDurationMs?: number;
  success: boolean;
  errorMessage?: string;
  errorCode?: string;
  retryAttempt: number;
  triedServers?: string[];
}

export interface LlmRequestLogSummaryDto {
  id: number;
  requestId: string;
  serverId?: number;
  serverUrl: string;
  serverName?: string;
  requestTimestamp: string;
  model: string;
  operationType: string;
  promptPreview?: string;
  responsePreview?: string;
  promptTokens?: number;
  completionTokens?: number;
  totalDurationMs?: number;
  success: boolean;
  errorCode?: string;
  retryAttempt: number;
}

export interface LlmRequestLogQueryParams {
  page?: number;
  pageSize?: number;
  serverId?: number;
  model?: string;
  operationType?: string;
  success?: boolean;
  errorCode?: string;
  startDate?: string;
  endDate?: string;
  sortBy?: string;
  sortDescending?: boolean;
}

export interface LlmRequestLogPagedResponse {
  items: LlmRequestLogSummaryDto[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface ModelUsageStats {
  model: string;
  requestCount: number;
  totalPromptTokens: number;
  totalCompletionTokens: number;
  avgDurationMs: number;
  successRate: number;
}

export interface LlmServerStatsDto {
  serverId?: number;
  serverName?: string;
  serverUrl?: string;
  totalRequests: number;
  successfulRequests: number;
  failedRequests: number;
  successRate: number;
  totalPromptTokens: number;
  totalCompletionTokens: number;
  avgPromptTokens: number;
  avgCompletionTokens: number;
  avgQueueWaitMs: number;
  avgGenerationMs: number;
  avgTotalDurationMs: number;
  minDurationMs: number;
  maxDurationMs: number;
  errorsByCode: Record<string, number>;
  modelStats: Record<string, ModelUsageStats>;
  oldestRequest?: string;
  newestRequest?: string;
}

export interface LlmOverallStatsDto {
  totalRequests: number;
  totalSuccessful: number;
  totalFailed: number;
  overallSuccessRate: number;
  totalPromptTokens: number;
  totalCompletionTokens: number;
  avgDurationMs: number;
  activeServers: number;
  serverStats: LlmServerStatsDto[];
  modelStats: Record<string, ModelUsageStats>;
  errorsByCode: Record<string, number>;
  requestsByOperationType: Record<string, number>;
}

export interface LlmServerHealthLogDto {
  id: number;
  serverId: number;
  serverName?: string;
  timestamp: string;
  healthStatus: string;
  cpuPercent?: number;
  memoryPercent?: number;
  gpuMemoryPercent?: number;
  queueDepth: number;
  activeRequests: number;
  loadScore: number;
  responseTimeMs: number;
  successRate: number;
  loadedModels?: string[];
  isModelLoading: boolean;
}
