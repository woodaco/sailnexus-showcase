// Service for fetching extraction pipeline captures from the API
// Uses apiService for proper authentication and error handling

import { apiService } from './apiService';
import type {
    PipelineCapture,
    PipelineCaptureListItem,
    PipelineStep,
    CaptureFilterRequest,
    CapturePagedResult,
    CaptureStats,
    CaptureComparison
} from '$lib/types/extractionPipeline';

const API_PATH = '/api/extraction-captures';

export async function getCaptures(filter: CaptureFilterRequest = {}): Promise<CapturePagedResult> {
    const params: Record<string, string | number | boolean | undefined> = {
        scraperRunId: filter.scraperRunId,
        scraperConfigurationId: filter.scraperConfigurationId,
        domain: filter.domain,
        extractionSuccess: filter.extractionSuccess,
        qualityLevel: filter.qualityLevel,
        fromDate: filter.fromDate,
        toDate: filter.toDate,
        page: filter.page,
        pageSize: filter.pageSize,
        sortBy: filter.sortBy,
        sortDescending: filter.sortDescending
    };

    const result = await apiService.getPaged<PipelineCaptureListItem>(API_PATH, params);
    return {
        items: result.items ?? [],
        totalCount: result.totalCount ?? 0,
        page: result.page ?? 1,
        pageSize: result.pageSize ?? 0
    };
}

export async function getCaptureById(id: number): Promise<PipelineCapture> {
    const response = await apiService.get<PipelineCapture>(`${API_PATH}/${id}`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to fetch capture');
    }
    return response.data;
}

export async function getCapturesByRunId(scraperRunId: number): Promise<PipelineCaptureListItem[]> {
    const response = await apiService.get<PipelineCaptureListItem[]>(`${API_PATH}/by-run/${scraperRunId}`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to fetch captures for run');
    }
    return response.data;
}

export async function getStepDetail(captureId: number, stepNumber: number): Promise<PipelineStep> {
    const response = await apiService.get<PipelineStep>(`${API_PATH}/${captureId}/steps/${stepNumber}`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to fetch step detail');
    }
    return response.data;
}

export async function getCaptureStats(fromDate?: string): Promise<CaptureStats> {
    const endpoint = fromDate ? `${API_PATH}/stats?fromDate=${fromDate}` : `${API_PATH}/stats`;
    const response = await apiService.get<CaptureStats>(endpoint);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to fetch stats');
    }
    return response.data;
}

export async function compareCaptures(captureId1: number, captureId2: number): Promise<CaptureComparison> {
    const response = await apiService.get<CaptureComparison>(`${API_PATH}/compare/${captureId1}/${captureId2}`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to compare captures');
    }
    return response.data;
}

export async function deleteCapture(id: number): Promise<void> {
    const response = await apiService.delete(`${API_PATH}/${id}`);
    if (!response.success) {
        throw new Error(response.error || 'Failed to delete capture');
    }
}

export async function bulkDeleteCaptures(options: {
    olderThan?: string;
    domain?: string;
    onlyFailed?: boolean;
}): Promise<{ deletedCount: number }> {
    const response = await apiService.post<{ deletedCount: number }>(`${API_PATH}/bulk-delete`, {
        olderThan: options.olderThan,
        domain: options.domain,
        onlyFailed: options.onlyFailed
    });
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to bulk delete captures');
    }
    return response.data;
}
