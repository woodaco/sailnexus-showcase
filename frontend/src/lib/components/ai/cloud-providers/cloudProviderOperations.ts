import { apiService } from '$lib/services/apiService';
import type {
	LlmProvider,
	LlmProviderTestResult,
	LlmProviderModel,
	CreateLlmProviderRequest,
	UpdateLlmProviderRequest,
	UpsertLlmProviderModelRequest
} from '$lib/types/llmProvider';

/**
 * Thin HTTP wrappers around the /api/llmprovider surface. The dashboard
 * component owns reactive state and notifications; this module owns the
 * request shape and response unwrapping. Each function returns the
 * decoded payload on success or throws on a non-success ApiResponse so
 * the caller can branch with try/catch.
 */

export class CloudProviderOpError extends Error {
	constructor(message: string) {
		super(message);
		this.name = 'CloudProviderOpError';
	}
}

function unwrap<T>(response: { success: boolean; data?: T; error?: string }, fallback: string): T {
	if (response.success && response.data !== undefined) {
		return response.data;
	}
	throw new CloudProviderOpError(response.error || fallback);
}

export async function listProviders(): Promise<LlmProvider[]> {
	const response = await apiService.get<LlmProvider[]>('/api/llmprovider');
	if (response.success && response.data) {
		return Array.isArray(response.data) ? response.data : [];
	}
	return [];
}

export async function createProvider(req: CreateLlmProviderRequest): Promise<LlmProvider> {
	const response = await apiService.post<LlmProvider>('/api/llmprovider', req);
	return unwrap(response, 'Failed to create provider');
}

export async function updateProvider(id: number, req: UpdateLlmProviderRequest): Promise<LlmProvider> {
	const response = await apiService.put<LlmProvider>(`/api/llmprovider/${id}`, req);
	return unwrap(response, 'Failed to update provider');
}

export async function deleteProvider(id: number): Promise<void> {
	const response = await apiService.delete(`/api/llmprovider/${id}`);
	if (!response.success) {
		throw new CloudProviderOpError(response.error || 'Failed to delete provider');
	}
}

export async function testConnection(id: number): Promise<LlmProviderTestResult> {
	const response = await apiService.post<LlmProviderTestResult>(`/api/llmprovider/${id}/test`);
	return unwrap(response, 'Failed to test connection');
}

export async function setAsDefault(id: number): Promise<LlmProvider> {
	const response = await apiService.post<LlmProvider>(`/api/llmprovider/${id}/set-default`);
	return unwrap(response, 'Failed to set default');
}

export async function fetchAvailableModels(id: number): Promise<string[]> {
	const response = await apiService.get<string[]>(`/api/llmprovider/${id}/models/available`);
	return unwrap(response, 'Failed to fetch models');
}

export async function upsertModel(
	providerId: number,
	req: UpsertLlmProviderModelRequest
): Promise<LlmProviderModel> {
	const response = await apiService.post<LlmProviderModel>(`/api/llmprovider/${providerId}/models`, req);
	return unwrap(response, 'Failed to save model');
}

export async function deleteModel(providerId: number, modelId: number): Promise<void> {
	const response = await apiService.delete(`/api/llmprovider/${providerId}/models/${modelId}`);
	if (!response.success) {
		throw new CloudProviderOpError(response.error || 'Failed to delete model');
	}
}
