import type {
    ExtractionReview,
    ExtractionReviewListItem,
    ExtractionReviewFilter,
    ExtractionReviewStats,
    DomReplayCapture,
    ApproveExtractionRequest,
    RejectExtractionRequest,
    EditExtractionRequest
} from '$lib/types/extractionReview';

import * as reviewService from '$lib/services/extractionReviewService';

let reviews = $state<ExtractionReviewListItem[]>([]);
let selectedReview = $state<ExtractionReview | null>(null);
let domReplay = $state<DomReplayCapture | null>(null);
let stats = $state<ExtractionReviewStats | null>(null);
let loading = $state(false);
let error = $state<string | null>(null);
let totalCount = $state(0);
let currentPage = $state(1);
let pageSize = $state(20);
let currentFilter = $state<ExtractionReviewFilter>({});

let selectedIds = $state<Set<number>>(new Set());

export function getReviews() {
    return reviews;
}

export function getSelectedReview() {
    return selectedReview;
}

export function getDomReplay() {
    return domReplay;
}

export function getStats() {
    return stats;
}

export function isLoading() {
    return loading;
}

export function getError() {
    return error;
}

export function getTotalCount() {
    return totalCount;
}

export function getCurrentPage() {
    return currentPage;
}

export function getPageSize() {
    return pageSize;
}

export function getTotalPages() {
    return Math.ceil(totalCount / pageSize);
}

export function getSelectedIds() {
    return selectedIds;
}

export function isSelected(id: number) {
    return selectedIds.has(id);
}

export async function loadPendingReviews(filter: ExtractionReviewFilter = {}) {
    loading = true;
    error = null;
    currentFilter = { ...filter, status: 'Pending' };

    try {
        const result = await reviewService.getPendingReviews({
            ...filter,
            page: filter.page !== undefined ? filter.page : currentPage,
            pageSize: filter.pageSize || pageSize
        });
        reviews = result?.items ?? [];
        totalCount = result?.totalCount ?? 0;
        currentPage = result?.page ?? 1;
        pageSize = result?.pageSize ?? 20;
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to load pending reviews';
        reviews = [];
    } finally {
        loading = false;
    }
}

export async function loadReviews(filter: ExtractionReviewFilter = {}) {
    loading = true;
    error = null;
    currentFilter = filter;

    try {
        const result = await reviewService.getReviews({
            ...filter,
            page: filter.page !== undefined ? filter.page : currentPage,
            pageSize: filter.pageSize || pageSize
        });
        reviews = result?.items ?? [];
        totalCount = result?.totalCount ?? 0;
        currentPage = result?.page ?? 1;
        pageSize = result?.pageSize ?? 20;
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to load reviews';
        reviews = [];
    } finally {
        loading = false;
    }
}

export async function loadReviewById(id: number) {
    loading = true;
    error = null;

    try {
        selectedReview = await reviewService.getReviewById(id);
        domReplay = null;
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to load review';
        selectedReview = null;
    } finally {
        loading = false;
    }
}

export async function loadStats(fromDate?: string) {
    loading = true;
    error = null;

    try {
        stats = await reviewService.getReviewStats(fromDate);
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to load stats';
        stats = null;
    } finally {
        loading = false;
    }
}

export async function approveReview(id: number, request: ApproveExtractionRequest = {}) {
    loading = true;
    error = null;

    try {
        const result = await reviewService.approveReview(id, request);
        selectedReview = result;

        await loadReviews(currentFilter);
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to approve review';
        throw e;
    } finally {
        loading = false;
    }
}

export async function rejectReview(id: number, request: RejectExtractionRequest) {
    loading = true;
    error = null;

    try {
        const result = await reviewService.rejectReview(id, request);
        selectedReview = result;

        await loadReviews(currentFilter);
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to reject review';
        throw e;
    } finally {
        loading = false;
    }
}

export async function editFields(id: number, request: EditExtractionRequest) {
    loading = true;
    error = null;

    try {
        const result = await reviewService.editReviewFields(id, request);
        selectedReview = result;
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to edit fields';
        throw e;
    } finally {
        loading = false;
    }
}

export async function bulkApprove(notes?: string) {
    if (selectedIds.size === 0) return 0;

    loading = true;
    error = null;

    try {
        const result = await reviewService.bulkApprove(Array.from(selectedIds), notes);
        selectedIds = new Set();

        await loadReviews(currentFilter);

        return result.affectedCount;
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to bulk approve';
        throw e;
    } finally {
        loading = false;
    }
}

export async function bulkReject(notes: string) {
    if (selectedIds.size === 0) return 0;

    loading = true;
    error = null;

    try {
        const result = await reviewService.bulkReject(Array.from(selectedIds), notes);
        selectedIds = new Set();

        await loadReviews(currentFilter);

        return result.affectedCount;
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to bulk reject';
        throw e;
    } finally {
        loading = false;
    }
}

export function toggleSelection(id: number) {
    const newSet = new Set(selectedIds);
    if (newSet.has(id)) {
        newSet.delete(id);
    } else {
        newSet.add(id);
    }
    selectedIds = newSet;
}

export function selectAll() {
    selectedIds = new Set(reviews.map(r => r.id));
}

export function clearSelection() {
    selectedIds = new Set();
}

export function clearSelectedReview() {
    selectedReview = null;
    domReplay = null;
}

export function clearError() {
    error = null;
}

export function setPage(page: number) {
    currentPage = page;
    selectedIds = new Set();
    loadReviews({ ...currentFilter, page });
}

export function setPageSize(size: number) {
    pageSize = size;
    currentPage = 1;
    loadReviews({ ...currentFilter, page: 1, pageSize: size });
}

/**
 * Reset all cached extraction-review data. Idempotent — safe to call
 * when state is already empty (e.g. on logout).
 */
export function reset(): void {
    reviews = [];
    selectedReview = null;
    domReplay = null;
    stats = null;
    loading = false;
    error = null;
    totalCount = 0;
    currentPage = 1;
    pageSize = 20;
    currentFilter = {};
    selectedIds = new Set();
}

// Aggregate object so authStore.logout can call extractionReviewStore.reset()
// in the same orchestration pattern as the other stores.
export const extractionReviewStore = { reset };
