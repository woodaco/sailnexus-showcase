/**
 * Tool Calling Configuration Types
 * Configuration for enabling LLM models to search external sources during generation
 * Integrates with managed LLM servers for model selection
 */

export interface ToolCallingConfiguration {
  id: number;

  // Global Settings
  isEnabled: boolean;
  maxIterations: number;
  toolTimeoutSeconds: number;
  rateLimitDelayMs: number;
  maxResultsPerTool: number;

  // Individual Tool Enable/Disable
  webSearchEnabled: boolean;
  forumsSearchEnabled: boolean;
  reviewsSearchEnabled: boolean;
  manufacturerSearchEnabled: boolean;
  historySearchEnabled: boolean;
  marketDataSearchEnabled: boolean;

  // Configurable Sources
  forumDomains: string;
  forumSourcesJson?: string;
  publicationDomains: string;
  publicationSourcesJson?: string;
  marketDomains: string;

  // Search Engine
  searxngBaseUrl: string;

  // Search Behavior
  userAgent: string;
  fetchPageContent: boolean;
  maxPageContentLength: number;

  // Model Settings
  toolCallingModelPatterns: string;
  requireCompatibleModel: boolean;

  // Logging
  detailedLoggingEnabled: boolean;
  logToolArguments: boolean;
  logToolResults: boolean;

  // Audit Fields
  createdAt?: string;
  updatedAt?: string;
  updatedBy?: string;
}

export interface UpdateToolCallingConfigurationRequest {
  // Global Settings
  isEnabled?: boolean;
  maxIterations?: number;
  toolTimeoutSeconds?: number;
  rateLimitDelayMs?: number;
  maxResultsPerTool?: number;

  // Individual Tool Enable/Disable
  webSearchEnabled?: boolean;
  forumsSearchEnabled?: boolean;
  reviewsSearchEnabled?: boolean;
  manufacturerSearchEnabled?: boolean;
  historySearchEnabled?: boolean;
  marketDataSearchEnabled?: boolean;

  // Configurable Sources
  forumDomains?: string;
  forumSourcesJson?: string;
  publicationDomains?: string;
  publicationSourcesJson?: string;
  marketDomains?: string;

  // Search Engine
  searxngBaseUrl?: string;

  // Search Behavior
  userAgent?: string;
  fetchPageContent?: boolean;
  maxPageContentLength?: number;

  // Model Settings
  toolCallingModelPatterns?: string;
  requireCompatibleModel?: boolean;

  // Logging
  detailedLoggingEnabled?: boolean;
  logToolArguments?: boolean;
  logToolResults?: boolean;
}

/**
 * Forum source configuration for detailed source metadata
 */
export interface ForumSourceConfig {
  domain: string;
  name: string;
  focus: string;
}

/**
 * Publication source configuration for detailed source metadata
 */
export interface PublicationSourceConfig {
  domain: string;
  name: string;
  focus: string;
}

/**
 * Tool information for the tools list endpoint
 */
export interface ToolInfo {
  name: string;
  description: string;
  enabled: boolean;
  category?: string;
}

/**
 * Model compatibility information
 */
export interface ModelCompatibility {
  modelName: string;
  supportsToolCalling: boolean;
}

/**
 * Tool execution result
 */
export interface ToolExecutionResult {
  toolName: string;
  success: boolean;
  result?: unknown;
  error?: string;
  executionTimeMs: number;
}

/**
 * Boat research request - matches Python's expected format
 */
export interface BoatResearchRequest {
  boatMake: string;
  boatModel: string;
  year?: number;
  researchQuestion?: string;
  includeForums?: boolean;
  includeReviews?: boolean;
  includeHistory?: boolean;
  includeMarket?: boolean;
  maxIterations?: number;
}

/**
 * Boat research result - matches Python's response format
 */
export interface BoatResearchResult {
  success: boolean;
  boatMake: string;
  boatModel: string;
  year?: number;
  researchQuestion?: string;
  summary?: string;
  sourcesSearched: string[];
  toolCalls: ResearchToolCall[];
  toolResults: ResearchToolResult[];
  iterations: number;
  totalTokens: number;
  error?: string;
  warning?: string;
}

/**
 * Tool call made during research
 */
export interface ResearchToolCall {
  iteration: number;
  toolName: string;
  arguments?: Record<string, unknown>;
}

/**
 * Result from a tool execution during research
 */
export interface ResearchToolResult {
  iteration: number;
  toolName: string;
  success: boolean;
  result?: unknown;
  error?: string;
}

/**
 * Generate with tools request
 */
export interface GenerateWithToolsRequest {
  prompt: string;
  serverName?: string;
  model?: string;
  maxIterations?: number;
  enabledTools?: string[];
}

/**
 * Generate with tools response
 */
export interface GenerateWithToolsResponse {
  success: boolean;
  response?: string;
  toolCalls: ToolCallInfo[];
  iterations: number;
  totalTimeMs: number;
  error?: string;
}

/**
 * Tool call information
 */
export interface ToolCallInfo {
  toolName: string;
  arguments: Record<string, unknown>;
  result?: unknown;
  success: boolean;
  error?: string;
}
