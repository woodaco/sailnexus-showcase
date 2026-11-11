import type {
    PipelineCapture,
    PipelineCaptureListItem,
    CaptureFilterRequest,
    CaptureStats,
    CaptureComparison
} from '$lib/types/extractionPipeline';

import * as captureService from '$lib/services/extractionCaptureService';
import { WindowEvents } from '$lib/constants/signalr';
import { logger } from '$lib/utils/logger';

const log = logger.scoped('ExtractionCaptureStore');

let captures = $state<PipelineCaptureListItem[]>([]);
let selectedCapture = $state<PipelineCapture | null>(null);
let stats = $state<CaptureStats | null>(null);
let comparison = $state<CaptureComparison | null>(null);
let loading = $state(false);
let error = $state<string | null>(null);
let totalCount = $state(0);
let currentPage = $state(1);
let pageSize = $state(20);
let currentFilter = $state<CaptureFilterRequest>({});
let realtimeEnabled = $state(false);

export function getCaptures() {
    return captures;
}

export function getSelectedCapture() {
    return selectedCapture;
}

export function getStats() {
    return stats;
}

export function getComparison() {
    return comparison;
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

let loadGeneration = 0;

export async function loadCaptures(filter: CaptureFilterRequest = {}) {
    const gen = ++loadGeneration;
    loading = true;
    error = null;
    currentFilter = filter;

    try {
        const result = await captureService.getCaptures({
            ...filter,
            page: filter.page !== undefined ? filter.page : currentPage,
            pageSize: filter.pageSize || pageSize
        });
        if (gen !== loadGeneration) return; // stale response
        captures = result.items;
        totalCount = result.totalCount;
        currentPage = result.page;
        pageSize = result.pageSize;
    } catch (e) {
        if (gen !== loadGeneration) return; // stale error
        error = e instanceof Error ? e.message : 'Failed to load captures';
        captures = [];
    } finally {
        if (gen === loadGeneration) loading = false;
    }
}

export async function loadCaptureById(id: number) {
    loading = true;
    error = null;

    try {
        selectedCapture = await captureService.getCaptureById(id);
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to load capture';
        selectedCapture = null;
    } finally {
        loading = false;
    }
}

export async function loadCapturesByRunId(runId: number) {
    loading = true;
    error = null;

    try {
        captures = await captureService.getCapturesByRunId(runId);
        totalCount = captures.length;
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to load captures';
        captures = [];
    } finally {
        loading = false;
    }
}

export async function loadStats(fromDate?: string) {
    loading = true;
    error = null;

    try {
        stats = await captureService.getCaptureStats(fromDate);
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to load stats';
        stats = null;
    } finally {
        loading = false;
    }
}

export async function loadComparison(captureId1: number, captureId2: number) {
    loading = true;
    error = null;

    try {
        comparison = await captureService.compareCaptures(captureId1, captureId2);
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to load comparison';
        comparison = null;
    } finally {
        loading = false;
    }
}

export async function deleteCapture(id: number) {
    try {
        await captureService.deleteCapture(id);
        // Refresh the list
        await loadCaptures(currentFilter);
    } catch (e) {
        error = e instanceof Error ? e.message : 'Failed to delete capture';
    }
}

export function clearSelectedCapture() {
    selectedCapture = null;
}

export function clearComparison() {
    comparison = null;
}

export function clearError() {
    error = null;
}

export function setPage(page: number) {
    currentPage = page;
    loadCaptures({ ...currentFilter, page });
}

export function setPageSize(size: number) {
    pageSize = size;
    currentPage = 1;
    loadCaptures({ ...currentFilter, page: 1, pageSize: size });
}

let refreshInProgress = false;

async function handleCaptureCreated(event: Event) {
    const detail = (event as CustomEvent<{ captureId?: number } | undefined>).detail;
    if (detail?.captureId && !refreshInProgress) {
        refreshInProgress = true;
        try {
            await loadCaptures(currentFilter);
            await loadStats();
        } catch (e) {
            log.error('Failed to refresh captures after live event', e);
        } finally {
            refreshInProgress = false;
        }
    }
}

export function enableRealtime() {
    if (typeof window !== 'undefined' && !realtimeEnabled) {
        window.addEventListener(WindowEvents.extractionCaptureCreated, handleCaptureCreated);
        realtimeEnabled = true;
    }
}

export function disableRealtime() {
    if (typeof window !== 'undefined' && realtimeEnabled) {
        window.removeEventListener(WindowEvents.extractionCaptureCreated, handleCaptureCreated);
        realtimeEnabled = false;
    }
}

export function isRealtimeEnabled() {
    return realtimeEnabled;
}

/**
 * Reset all cached extraction-capture data. Idempotent — safe to call
 * when state is already empty (e.g. on logout).
 */
export function reset(): void {
    captures = [];
    selectedCapture = null;
    stats = null;
    comparison = null;
    loading = false;
    error = null;
    totalCount = 0;
    currentPage = 1;
    pageSize = 20;
    currentFilter = {};
    // Real-time listener is intentionally torn down so the next user does
    // not inherit a stale handler bound while the previous user was logged in.
    disableRealtime();
}

// Aggregate object so authStore.logout can call extractionCaptureStore.reset()
// in the same orchestration pattern as the other stores.
export const extractionCaptureStore = { reset };
