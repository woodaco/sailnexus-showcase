// Service for extraction review moderation API calls

import { apiService } from './apiService';
import { config } from '$lib/config';
import type { PagedResult } from '$lib/types/common';
import type {
    ExtractionReview,
    ExtractionReviewListItem,
    ExtractionReviewFilter,
    ExtractionReviewStats,
    ApproveExtractionRequest,
    RejectExtractionRequest,
    EditExtractionRequest,
    DomReplayCapture,
    ExtractedElement
} from '$lib/types/extractionReview';

const API_PATH = '/api/extraction-reviews';
const CAPTURE_API_PATH = '/api/extraction-captures';

// Review endpoints
function filterToParams(filter: ExtractionReviewFilter): Record<string, string | number | boolean | undefined> {
    const params = buildParams(filter);
    const out: Record<string, string | number | boolean | undefined> = {};
    params.forEach((value, key) => {
        out[key] = value;
    });
    return out;
}

export async function getPendingReviews(filter: ExtractionReviewFilter = {}): Promise<PagedResult<ExtractionReviewListItem>> {
    const result = await apiService.getPaged<ExtractionReviewListItem>(
        `${API_PATH}/pending`,
        filterToParams(filter)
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

export async function getReviews(filter: ExtractionReviewFilter = {}): Promise<PagedResult<ExtractionReviewListItem>> {
    const result = await apiService.getPaged<ExtractionReviewListItem>(
        API_PATH,
        filterToParams(filter)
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

export async function getReviewById(id: number): Promise<ExtractionReview> {
    const response = await apiService.get<ExtractionReview>(`${API_PATH}/${id}`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to fetch review');
    }
    return response.data;
}

export async function getReviewByCaptureId(captureId: number): Promise<ExtractionReview> {
    const response = await apiService.get<ExtractionReview>(`${API_PATH}/by-capture/${captureId}`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to fetch review');
    }
    return response.data;
}

export async function approveReview(id: number, request: ApproveExtractionRequest): Promise<ExtractionReview> {
    const response = await apiService.post<ExtractionReview>(`${API_PATH}/${id}/approve`, request);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to approve review');
    }
    return response.data;
}

export async function rejectReview(id: number, request: RejectExtractionRequest): Promise<ExtractionReview> {
    const response = await apiService.post<ExtractionReview>(`${API_PATH}/${id}/reject`, request);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to reject review');
    }
    return response.data;
}

export async function editReviewFields(id: number, request: EditExtractionRequest): Promise<ExtractionReview> {
    const response = await apiService.post<ExtractionReview>(`${API_PATH}/${id}/edit`, request);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to edit review');
    }
    return response.data;
}

export async function bulkApprove(
    reviewIds: number[],
    notes?: string,
    promoteToFixtures?: boolean
): Promise<{ affectedCount: number }> {
    const response = await apiService.post<{ affectedCount: number }>(`${API_PATH}/bulk-approve`, {
        reviewIds,
        notes,
        promoteToFixtures: promoteToFixtures ?? false
    });
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to bulk approve');
    }
    return response.data;
}

export async function bulkReject(reviewIds: number[], notes: string): Promise<{ affectedCount: number }> {
    const response = await apiService.post<{ affectedCount: number }>(`${API_PATH}/bulk-reject`, {
        reviewIds,
        notes
    });
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to bulk reject');
    }
    return response.data;
}

export async function getReviewStats(fromDate?: string): Promise<ExtractionReviewStats> {
    const endpoint = fromDate ? `${API_PATH}/stats?fromDate=${fromDate}` : `${API_PATH}/stats`;
    const response = await apiService.get<ExtractionReviewStats>(endpoint);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to fetch stats');
    }
    return response.data;
}

// DOM Replay endpoints
export async function getDomReplay(captureId: number): Promise<DomReplayCapture> {
    const response = await apiService.get<DomReplayCapture>(`${CAPTURE_API_PATH}/${captureId}/dom-replay`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to fetch DOM replay');
    }
    return response.data;
}

export async function getScreenshot(captureId: number): Promise<string> {
    const response = await apiService.get<{ screenshotBase64: string }>(`${CAPTURE_API_PATH}/${captureId}/screenshot`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to fetch screenshot');
    }
    return response.data.screenshotBase64;
}

export async function getThumbnail(captureId: number): Promise<string> {
    const response = await apiService.get<{ thumbnailBase64: string }>(`${CAPTURE_API_PATH}/${captureId}/thumbnail`);
    if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to fetch thumbnail');
    }
    return response.data.thumbnailBase64;
}

export async function getDecompressedHtml(captureId: number): Promise<string> {
    // This returns raw HTML, not JSON - use raw fetch with auth headers
    const response = await fetch(`${config.apiUrl}${CAPTURE_API_PATH}/${captureId}/html`, {
        credentials: 'include',
        headers: {
            ...apiService.getAuthHeaders(),
            'Accept': 'text/html'
        }
    });
    if (!response.ok) {
        throw new Error(`Failed to fetch HTML: ${response.status}`);
    }
    return response.text();
}

// The backend returns elements as a `PagedResult<ExtractedElement>` shape.
// The DOM replay viewer needs every element for highlighting, so request a
// large page size and unwrap `.items`. Real-world captures have far fewer
// than 10k tracked nodes.
const ELEMENTS_PAGE_SIZE = 10000;

export async function getExtractedElements(captureId: number): Promise<ExtractedElement[]> {
    const result = await apiService.getPaged<ExtractedElement>(
        `${CAPTURE_API_PATH}/${captureId}/elements`,
        { page: 1, pageSize: ELEMENTS_PAGE_SIZE }
    );
    return result.items ?? [];
}

export async function getFlaggedElements(captureId: number): Promise<ExtractedElement[]> {
    const result = await apiService.getPaged<ExtractedElement>(
        `${CAPTURE_API_PATH}/${captureId}/elements/flagged`,
        { page: 1, pageSize: ELEMENTS_PAGE_SIZE }
    );
    return result.items ?? [];
}

export async function hasDomReplay(captureId: number): Promise<boolean> {
    const response = await apiService.get<{ hasDomReplay: boolean }>(`${CAPTURE_API_PATH}/${captureId}/has-dom-replay`);
    if (!response.success || !response.data) {
        return false;
    }
    return response.data.hasDomReplay;
}

// Helper function to build query params
function buildParams(filter: ExtractionReviewFilter): URLSearchParams {
    const params = new URLSearchParams();

    if (filter.status) params.append('status', filter.status);
    if (filter.qualityLevel) params.append('qualityLevel', filter.qualityLevel);
    if (filter.domain) params.append('domain', filter.domain);
    if (filter.fromDate) params.append('fromDate', filter.fromDate);
    if (filter.toDate) params.append('toDate', filter.toDate);
    if (filter.page) params.append('page', filter.page.toString());
    if (filter.pageSize) params.append('pageSize', filter.pageSize.toString());
    if (filter.sortBy) params.append('sortBy', filter.sortBy);
    if (filter.sortDescending !== undefined) params.append('sortDescending', filter.sortDescending.toString());

    return params;
}
