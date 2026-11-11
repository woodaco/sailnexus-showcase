// Model Comparison Lab — API client. Mirrors Controllers/Scrapers/ModelLabController.cs.

import { apiService } from './apiService';
import type { PagedResult } from '$lib/types/common';
import type {
    ModelLabRunRequest,
    ModelLabRunStartResponse,
    ModelLabRun,
    ModelLabRunListItem,
    ModelLabLeaderboardRow,
    ModelLabSourceCapture,
    ModelLabSourceFixture,
    ModelLabModelOption,
    ModelLabBatchRequest,
    ModelLabBatchStartResponse,
    ModelLabBatch,
} from '$lib/types/modelLab';

const API = '/api/model-lab';

export async function startRun(request: ModelLabRunRequest): Promise<ModelLabRunStartResponse> {
    const response = await apiService.post<ModelLabRunStartResponse>(`${API}/runs`, request);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to start Model Lab run');
    }
    return response.data;
}

export async function getRun(id: number): Promise<ModelLabRun> {
    const response = await apiService.get<ModelLabRun>(`${API}/runs/${id}`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to fetch run');
    }
    return response.data;
}

export async function cancelRun(id: number): Promise<void> {
    const response = await apiService.post<void>(`${API}/runs/${id}/cancel`, {});
    if (!response.success) {
        throw new Error(response.error || 'Failed to cancel run');
    }
}

export async function listRuns(filters: {
    page?: number;
    pageSize?: number;
    sourceType?: string;
    templateKey?: string;
    modelId?: string;
    createdAfter?: string;
} = {}): Promise<PagedResult<ModelLabRunListItem>> {
    const result = await apiService.getPaged<ModelLabRunListItem>(`${API}/runs`, filters);
    return {
        items: result.items ?? [],
        totalCount: result.totalCount ?? 0,
        page: result.page ?? 1,
        pageSize: result.pageSize ?? 0,
        totalPages: result.totalPages ?? 0,
        hasMore: (result.page ?? 1) < (result.totalPages ?? 0)
    };
}

export async function getLeaderboard(filters: {
    templateKey?: string;
    minRuns?: number;
} = {}): Promise<ModelLabLeaderboardRow[]> {
    const result = await apiService.getPaged<ModelLabLeaderboardRow>(`${API}/leaderboard`, filters);
    return result.items ?? [];
}

export async function listCaptureSources(filters: {
    page?: number;
    pageSize?: number;
    domain?: string;
} = {}): Promise<PagedResult<ModelLabSourceCapture>> {
    const result = await apiService.getPaged<ModelLabSourceCapture>(
        `${API}/sources/captures`,
        filters
    );
    return {
        items: result.items ?? [],
        totalCount: result.totalCount ?? 0,
        page: result.page ?? 1,
        pageSize: result.pageSize ?? 0,
        totalPages: result.totalPages ?? 0,
        hasMore: (result.page ?? 1) < (result.totalPages ?? 0)
    };
}

export async function listFixtureSources(search?: string): Promise<ModelLabSourceFixture[]> {
    const qs = search && search.trim() ? `?search=${encodeURIComponent(search.trim())}` : '';
    const response = await apiService.get<ModelLabSourceFixture[]>(`${API}/sources/fixtures${qs}`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to list fixture sources');
    }
    return response.data;
}

export async function listModelOptions(capability: string = 'text'): Promise<ModelLabModelOption[]> {
    const result = await apiService.getPaged<ModelLabModelOption>(`${API}/models`, { capability });
    return result.items ?? [];
}

export async function startBatch(request: ModelLabBatchRequest): Promise<ModelLabBatchStartResponse> {
    const response = await apiService.post<ModelLabBatchStartResponse>(`${API}/runs/batch`, request);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to start batch');
    }
    return response.data;
}

export async function getBatch(batchId: number): Promise<ModelLabBatch> {
    const response = await apiService.get<ModelLabBatch>(`${API}/batches/${batchId}`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to fetch batch');
    }
    return response.data;
}
