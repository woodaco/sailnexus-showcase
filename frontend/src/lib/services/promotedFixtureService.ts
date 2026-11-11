import { apiService } from '$lib/services/apiService';
import type { PagedResult } from '$lib/types/common';
import type {
    PromotedFixture,
    PromotedFixtureStatus
} from '$lib/types/promotedFixture';

const API_PATH = '/api/admin/promoted-fixtures';

export async function getPromotedFixtures(params: {
    status?: PromotedFixtureStatus;
    site?: string;
    page?: number;
    pageSize?: number;
} = {}): Promise<PagedResult<PromotedFixture>> {
    const queryParams: Record<string, string | number | undefined> = {};
    if (params.status !== undefined) queryParams.status = String(params.status);
    if (params.site) queryParams.site = params.site;
    if (params.page) queryParams.page = params.page;
    if (params.pageSize) queryParams.pageSize = params.pageSize;

    const result = await apiService.getPaged<PromotedFixture>(API_PATH, queryParams);
    return {
        items: result.items ?? [],
        totalCount: result.totalCount ?? 0,
        page: result.page ?? 1,
        pageSize: result.pageSize ?? 0,
        totalPages: result.totalPages ?? 0,
        hasMore: (result.page ?? 1) < (result.totalPages ?? 0)
    };
}

export async function getPromotedFixture(id: number): Promise<PromotedFixture> {
    const response = await apiService.get<PromotedFixture>(`${API_PATH}/${id}`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to load promoted fixture');
    }
    return response.data;
}

export async function invalidatePromotedFixture(id: number, reason?: string): Promise<void> {
    const response = await apiService.post(`${API_PATH}/${id}/invalidate`, { reason });
    if (!response.success) {
        throw new Error(response.error || 'Failed to invalidate promoted fixture');
    }
}

export async function retryPromotedFixture(id: number): Promise<void> {
    const response = await apiService.post(`${API_PATH}/${id}/retry`, {});
    if (!response.success) {
        throw new Error(response.error || 'Failed to retry promoted fixture');
    }
}
