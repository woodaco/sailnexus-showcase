/**
 * Health status of an LLM server
 */
export type LlmServerHealthStatus =
  | 'Unknown'
  | 'Healthy'
  | 'Degraded'
  | 'Unhealthy'
  | 'Offline'
  | 'Maintenance';

/**
 * Individual model type flag
 */
export type LlmModelTypeFlag = 'TextGeneration' | 'Embedding' | 'Vision' | 'ToolCalling';

/**
 * Model type classification — single flag or comma-separated flags from [Flags] enum
 * e.g. "TextGeneration", "TextGeneration, Vision", "Unknown"
 */
export type LlmModelType = 'Unknown' | string;

/**
 * Model list mode for whitelist/blacklist
 */
export type LlmModelListMode =
  | 'None'
  | 'Whitelist'
  | 'Blacklist';

/**
 * Server type for payload formatting
 */
export type LlmServerType = 'OpenAICompatible' | 'Ollama' | 'LMStudio' | 'VLLM';

/**
 * Model configuration for an LLM server.
 *
 * Tuning overrides (context window, num_predict, max_tokens, temperature,
 * top_k, top_p) live on THIS row — not on LlmServer — because they are
 * properties of a specific model on a specific server. Two models on the
 * same Ollama instance can have very different native contexts and
 * sampling sweet spots, so the server-level override was a lie about
 * runtime behavior.
 */
export interface LlmServerModelConfig {
  id: number;
  serverId: number;
  modelName: string;
  modelType: LlmModelType;
  listMode: LlmModelListMode;
  isEnabled: boolean;
  priority: number;
  notes?: string;

  // Per-model tuning overrides. Null / undefined = inherit the global
  // LlmConfiguration default. The scraper resolver walks this row first,
  // then falls back to the operation-type default, then global.
  contextWindowOverride?: number | null;
  numPredictOverride?: number | null;
  maxTokensOverride?: number | null;
  temperatureOverride?: number | null;
  topKOverride?: number | null;
  topPOverride?: number | null;

  createdAt: string;
  updatedAt: string;
}

/**
 * Represents an LLM server for load balancing
 */
export interface LlmServer {
  id: number;
  name: string;
  url: string;
  priority: number;
  weight: number;
  maxConcurrentRequests: number;
  // System-level readiness flag — written by the orchestrator / reconciler /
  // health monitor. Admins do NOT toggle this directly; they toggle
  // `operatorEnabled`.
  isEnabled: boolean;
  // Admin intent — written exclusively via the Local Servers toggle. For
  // managed servers, disabling here also stops the container.
  operatorEnabled: boolean;

  // Health and status
  healthStatus: LlmServerHealthStatus;
  lastHealthCheck?: string;
  lastResponseTimeMs?: number;
  lastCpuPercent?: number;
  lastMemoryPercent?: number;
  lastGpuMemoryPercent?: number;

  // Queue and load metrics
  currentQueueDepth: number;
  currentActiveRequests: number;
  consecutiveFailures: number;

  // Statistics
  totalRequestsProcessed: number;
  totalSuccessfulRequests: number;
  totalFailedRequests: number;
  averageResponseTimeMs: number;

  // Computed metrics (from backend)
  loadScore: number;
  successRate: number;

  // Additional info
  loadedModels?: string;
  tags?: string;
  notes?: string;

  // Server type
  serverType?: LlmServerType;

  // Context window (auto-detected from server)
  detectedContextWindow?: number;
  contextWindowSource?: string;

  // Per-server parameter overrides (nullable — null = inherit global).
  // Only truly server-scoped knobs live here now; tuning moved to
  // LlmServerModelConfig where it actually belongs.
  timeoutSecondsOverride?: number | null;

  // Model management
  useModelWhitelist: boolean;
  useModelBlacklist: boolean;
  modelConfigs: LlmServerModelConfig[];

  // Timestamps
  createdAt: string;
  updatedAt?: string;
}

/**
 * Per-server parameter overrides. Only truly server-scoped (hardware /
 * network) knobs live here; model tuning moved to LlmServerModelConfig.
 */
export interface LlmServerOverrides {
  timeoutSecondsOverride?: number | null;
}

/**
 * Per-model tuning overrides. One of these per (server, model) row.
 * Every field is nullable — null = clear the override (inherit global).
 */
export interface UpdateModelConfigTuningRequest {
  contextWindowOverride?: number | null;
  numPredictOverride?: number | null;
  maxTokensOverride?: number | null;
  temperatureOverride?: number | null;
  topKOverride?: number | null;
  topPOverride?: number | null;
  /**
   * When true, every override on the model row is cleared, regardless of
   * the values above. Use for "Reset to global defaults" actions.
   */
  clearOverrides?: boolean;
}

/**
 * Request to create a new LLM server
 */
export interface CreateLlmServerRequest extends LlmServerOverrides {
  name: string;
  url: string;
  priority?: number;
  weight?: number;
  maxConcurrentRequests?: number;
  isEnabled?: boolean;
  tags?: string;
  notes?: string;
  serverType?: LlmServerType;
}

/**
 * Request to update an existing LLM server
 */
export interface UpdateLlmServerRequest extends LlmServerOverrides {
  name?: string;
  url?: string;
  priority?: number;
  weight?: number;
  maxConcurrentRequests?: number;
  isEnabled?: boolean;
  tags?: string;
  notes?: string;
  serverType?: LlmServerType;
}

/**
 * Response from testing an LLM server connection
 * Matches ServerTestResult record from LlmServerDto.cs
 */
export interface LlmServerTestResult {
  isHealthy: boolean;
  responseTimeMs: number;
  errorMessage?: string;
  loadedModels?: string[];
  serverVersion?: string;
  testedAt: string;
}

/**
 * A discovered LLM server from network scan
 */
export interface DiscoveredServer {
  name: string;
  url: string;
  ip: string;
  hostname?: string;
  serverVersion?: string;
  availableModels: string[];
  responseTimeMs: number;
  priority: number;
  weight: number;
  tags: string;
}

/**
 * Response from server discovery operation
 */
export interface DiscoverServersResponse {
  success: boolean;
  servers: DiscoveredServer[];
  networksScanned: string[];
  scanDurationMs: number;
  error?: string;
}

/**
 * Detected model type from auto-configuration discovery.
 * Can be a single type or comma-separated flags (e.g. "TextGeneration, Vision").
 */
export type LlmModelTypeDetected = string;

/**
 * A model discovered on an LLM server (from /api/llmserver/discover-models)
 */
export interface DiscoveredModel {
  name: string;
  serverName: string;
  serverUrl: string;
  serverId: number;
  detectedType: LlmModelTypeDetected;
  sizeBytes: number;
  family?: string;
  parameterSize?: string;
  embeddingDimension?: number;
}

/**
 * Request to create a model configuration
 */
export interface CreateModelConfigRequest {
  modelName: string;
  modelType?: LlmModelType;
  listMode?: LlmModelListMode;
  isEnabled?: boolean;
  priority?: number;
  notes?: string;
}

/**
 * Request to update a model configuration
 */
export interface UpdateModelConfigRequest {
  modelName?: string;
  modelType?: LlmModelType;
  listMode?: LlmModelListMode;
  isEnabled?: boolean;
  priority?: number;
  notes?: string;
}

/**
 * Request to update server list mode settings
 */
export interface UpdateServerListModeRequest {
  useModelWhitelist?: boolean;
  useModelBlacklist?: boolean;
}

/**
 * Response from model sync operation
 */
export interface ModelSyncResult {
  success: boolean;
  modelsAdded: number;
  modelsUpdated: number;
  modelsRemoved: number;
  models: LlmServerModelConfig[];
  error?: string;
}
