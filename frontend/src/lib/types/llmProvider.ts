/**
 * LLM Provider types - Cloud APIs (OpenAI, Anthropic, Azure) and local servers
 */

/**
 * Provider type classification
 */
export type LlmProviderType =
	| 'Local'
	| 'OpenAI'
	| 'Anthropic'
	| 'AzureOpenAI'
	| 'OpenAICompatible';

/**
 * Model capability flags (bitwise)
 */
export enum LlmModelCapability {
	Text = 1,
	Vision = 2,
	Embeddings = 4,
	FunctionCalling = 8,
	JsonMode = 16,
	Streaming = 32
}

/**
 * Model available from an LLM provider
 */
export interface LlmProviderModel {
	id: number;
	providerId: number;
	modelId: string;
	displayName: string;
	capabilities: string; // Comma-separated capabilities
	contextWindowSize?: number;
	maxOutputTokens?: number;
	inputCostPer1k?: number;
	outputCostPer1k?: number;
	isEnabled: boolean;
	isDefaultText: boolean;
	isDefaultVision: boolean;
	isDefaultEmbedding: boolean;
	priority: number;
	embeddingDimension?: number;
	notes?: string;
	createdAt: string;
	updatedAt: string;
}

/**
 * LLM Provider configuration
 */
export interface LlmProvider {
	id: number;
	name: string;
	providerType: string;
	baseUrl?: string;
	hasApiKey: boolean;
	maskedApiKey?: string;
	isEnabled: boolean;
	isDefault: boolean;
	priority: number;
	defaultModelId?: string;

	// Provider-specific settings
	organizationId?: string; // OpenAI
	azureDeploymentName?: string; // Azure OpenAI
	azureApiVersion?: string; // Azure OpenAI

	// Rate limiting
	rateLimitRequestsPerMinute?: number;
	rateLimitTokensPerMinute?: number;

	// Cost tracking
	defaultInputCostPer1k?: number;
	defaultOutputCostPer1k?: number;

	// Retries and timeout
	maxRetries: number;
	timeoutSeconds: number;

	// Metadata
	notes?: string;
	serverCount: number;
	modelCount: number;
	availableModels: LlmProviderModel[];
	createdAt: string;
	updatedAt: string;
}

/**
 * Request to create a new LLM provider
 * Note: API keys are configured via environment variables (.env file), not passed in requests.
 */
export interface CreateLlmProviderRequest {
	name: string;
	providerType: string;
	baseUrl?: string;
	apiKeyConfigKey?: string; // Config key path for custom providers (e.g., "LlmProviders:Custom:ApiKey")
	isEnabled?: boolean;
	isDefault?: boolean;
	priority?: number;
	defaultModelId?: string;
	organizationId?: string;
	azureDeploymentName?: string;
	azureApiVersion?: string;
	rateLimitRequestsPerMinute?: number;
	rateLimitTokensPerMinute?: number;
	defaultInputCostPer1k?: number;
	defaultOutputCostPer1k?: number;
	maxRetries?: number;
	timeoutSeconds?: number;
	notes?: string;
}

/**
 * Request to update an LLM provider
 * Note: API keys are configured via environment variables (.env file), not passed in requests.
 */
export interface UpdateLlmProviderRequest {
	name?: string;
	baseUrl?: string;
	apiKeyConfigKey?: string; // Config key path for custom providers
	isEnabled?: boolean;
	isDefault?: boolean;
	priority?: number;
	defaultModelId?: string;
	organizationId?: string;
	azureDeploymentName?: string;
	azureApiVersion?: string;
	rateLimitRequestsPerMinute?: number;
	rateLimitTokensPerMinute?: number;
	defaultInputCostPer1k?: number;
	defaultOutputCostPer1k?: number;
	maxRetries?: number;
	timeoutSeconds?: number;
	notes?: string;
}

/**
 * Result of testing a provider connection
 */
export interface LlmProviderTestResult {
	success: boolean;
	message?: string;
	responseTimeMs: number;
	availableModels?: string[];
	error?: string;
	errorDetails?: string;
}

/**
 * Request to create/update a model for a provider
 */
export interface UpsertLlmProviderModelRequest {
	modelId: string;
	displayName: string;
	capabilities?: string;
	contextWindowSize?: number;
	maxOutputTokens?: number;
	inputCostPer1k?: number;
	outputCostPer1k?: number;
	isEnabled?: boolean;
	isDefaultText?: boolean;
	isDefaultVision?: boolean;
	isDefaultEmbedding?: boolean;
	priority?: number;
	embeddingDimension?: number;
	notes?: string;
}

/**
 * Default base URLs by provider type
 */
export const DEFAULT_BASE_URLS: Record<LlmProviderType, string> = {
	Local: 'http://localhost:11434',
	OpenAI: 'https://api.openai.com/v1',
	Anthropic: 'https://api.anthropic.com',
	AzureOpenAI: '',
	OpenAICompatible: ''
};

/**
 * Provider type display names
 */
export const PROVIDER_TYPE_LABELS: Record<LlmProviderType, string> = {
	Local: 'Local',
	OpenAI: 'OpenAI',
	Anthropic: 'Anthropic',
	AzureOpenAI: 'Azure OpenAI',
	OpenAICompatible: 'OpenAI Compatible'
};

/**
 * Helper to check if a model has a specific capability
 */
export function hasCapability(capabilities: string, cap: string): boolean {
	return capabilities.toLowerCase().includes(cap.toLowerCase());
}

/**
 * Parse capabilities string into array
 */
export function parseCapabilities(capabilities: string): string[] {
	return capabilities
		.split(',')
		.map((c) => c.trim())
		.filter((c) => c.length > 0);
}
