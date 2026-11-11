// Model Comparison Lab — Svelte 5 runes store.

import type {
    ModelLabRun,
    ModelLabRunListItem,
    ModelLabLeaderboardRow,
    ModelLabSourceCapture,
    ModelLabSourceFixture,
    ModelLabModelOption,
    ModelLabRunRequest,
} from '$lib/types/modelLab';
import * as svc from '$lib/services/modelLabService';


let currentRun = $state<ModelLabRun | null>(null);
let runProgress = $state<Record<string, { status: string; completed: number; total: number }>>({});
let history = $state<ModelLabRunListItem[]>([]);
let historyTotal = $state(0);
let leaderboard = $state<ModelLabLeaderboardRow[]>([]);
let captureSources = $state<ModelLabSourceCapture[]>([]);
let captureSourcesTotal = $state(0);
let fixtureSources = $state<ModelLabSourceFixture[]>([]);
let modelOptions = $state<ModelLabModelOption[]>([]);
let loading = $state(false);
let error = $state<string | null>(null);


export function getCurrentRun() { return currentRun; }
export function getRunProgress() { return runProgress; }
export function getHistory() { return history; }
export function getHistoryTotal() { return historyTotal; }
export function getLeaderboard() { return leaderboard; }
export function getCaptureSources() { return captureSources; }
export function getCaptureSourcesTotal() { return captureSourcesTotal; }
export function getFixtureSources() { return fixtureSources; }
export function getModelOptions() { return modelOptions; }
export function getLoading() { return loading; }
export function getError() { return error; }


export async function startRun(request: ModelLabRunRequest): Promise<number> {
    loading = true;
    error = null;
    try {
        const response = await svc.startRun(request);
        return response.runId;
    } catch (e) {
        error = e instanceof Error ? e.message : String(e);
        throw e;
    } finally {
        loading = false;
    }
}

export async function loadRun(id: number): Promise<void> {
    loading = true;
    error = null;
    try {
        currentRun = await svc.getRun(id);
    } catch (e) {
        error = e instanceof Error ? e.message : String(e);
    } finally {
        loading = false;
    }
}

export async function cancelCurrentRun(): Promise<void> {
    if (!currentRun) return;
    try {
        await svc.cancelRun(currentRun.id);
        await loadRun(currentRun.id);
    } catch (e) {
        error = e instanceof Error ? e.message : String(e);
    }
}

export async function loadHistory(filters: Parameters<typeof svc.listRuns>[0] = {}): Promise<void> {
    loading = true;
    error = null;
    try {
        const page = await svc.listRuns(filters);
        history = page.items;
        historyTotal = page.totalCount;
    } catch (e) {
        error = e instanceof Error ? e.message : String(e);
    } finally {
        loading = false;
    }
}

export async function loadLeaderboard(filters: Parameters<typeof svc.getLeaderboard>[0] = {}): Promise<void> {
    loading = true;
    error = null;
    try {
        leaderboard = await svc.getLeaderboard(filters);
    } catch (e) {
        error = e instanceof Error ? e.message : String(e);
    } finally {
        loading = false;
    }
}

export async function loadCaptureSources(filters: Parameters<typeof svc.listCaptureSources>[0] = {}): Promise<void> {
    loading = true;
    error = null;
    try {
        const page = await svc.listCaptureSources(filters);
        captureSources = page.items;
        captureSourcesTotal = page.totalCount;
    } catch (e) {
        error = e instanceof Error ? e.message : String(e);
    } finally {
        loading = false;
    }
}

export async function loadFixtureSources(search?: string): Promise<void> {
    loading = true;
    error = null;
    try {
        fixtureSources = await svc.listFixtureSources(search);
    } catch (e) {
        error = e instanceof Error ? e.message : String(e);
    } finally {
        loading = false;
    }
}

export async function loadModelOptions(capability: string = 'text'): Promise<void> {
    loading = true;
    error = null;
    try {
        modelOptions = await svc.listModelOptions(capability);
    } catch (e) {
        error = e instanceof Error ? e.message : String(e);
    } finally {
        loading = false;
    }
}

// SignalR hooks

export function handleModelLabRunStarted(event: { runId: number; runGuid: string; models: unknown[] }): void {
    runProgress = {};
}

export function handleModelLabModelProgress(
    event: { runId: number; modelId: string; status: string; completed: number; total: number }
): void {
    runProgress = {
        ...runProgress,
        [event.modelId]: { status: event.status, completed: event.completed, total: event.total },
    };
}

export function handleModelLabRunComplete(event: { runId: number; status: string }): void {
    if (currentRun && currentRun.id === event.runId) {
        // Refresh the run to pull final results
        void loadRun(event.runId);
    }
}

export function clearCurrentRun(): void {
    currentRun = null;
    runProgress = {};
}

/**
 * Reset all cached model-lab data. Idempotent — safe to call when
 * state is already empty (e.g. on logout).
 */
export function reset(): void {
    currentRun = null;
    runProgress = {};
    history = [];
    historyTotal = 0;
    leaderboard = [];
    captureSources = [];
    captureSourcesTotal = 0;
    fixtureSources = [];
    modelOptions = [];
    loading = false;
    error = null;
}

// Aggregate object so authStore.logout can call modelLabStore.reset() in the
// same orchestration pattern as the other stores.
export const modelLabStore = { reset };
