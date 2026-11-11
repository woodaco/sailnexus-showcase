import { apiService } from '$lib/services/apiService';

/** Wire shape of Controllers/Admin/AdminBoatNormalizationController.NormalizationStats. */
export interface NormalizationStats {
	dryRun: boolean;
	listingsScanned: number;
	listingsUpdated: number;
	boatsScanned: number;
	boatsUpdated: number;
}

export type BoatNormalizationRunStatus = 'Pending' | 'Running' | 'Completed' | 'Failed';

export interface BoatNormalizationRunProgress {
	runId: string;
	dryRun: boolean;
	status: BoatNormalizationRunStatus;
	startedAt: string;
	completedAt?: string | null;
	listingsScanned: number;
	listingsUpdated: number;
	boatsScanned: number;
	boatsUpdated: number;
	errorMessage?: string | null;
}

export interface BoatNormalizationRunStarted {
	runId: string;
	hangfireJobId: string;
	progress: BoatNormalizationRunProgress;
}

const API_PATH = '/api/admin/boat-normalization';

export async function previewBoatNormalization(): Promise<NormalizationStats> {
	const response = await apiService.get<NormalizationStats>(`${API_PATH}/preview`);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to preview boat normalization');
	}
	return response.data;
}

/**
 * Enqueue a normalization sweep. Returns immediately with a runId; callers
 * should poll {@link pollBoatNormalizationRun} until the status reaches a
 * terminal state.
 */
export async function startBoatNormalization(): Promise<BoatNormalizationRunStarted> {
	const response = await apiService.post<BoatNormalizationRunStarted>(`${API_PATH}/run`, {});
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to start boat normalization');
	}
	return response.data;
}

/**
 * Fetch the latest progress snapshot for a run. Returns null if the run has
 * expired from Redis (progress is retained for two hours after completion).
 */
export async function pollBoatNormalizationRun(
	runId: string
): Promise<BoatNormalizationRunProgress | null> {
	const response = await apiService.get<BoatNormalizationRunProgress>(
		`${API_PATH}/runs/${encodeURIComponent(runId)}`,
		{ silent: true }
	);
	if (!response.success) return null;
	return response.data ?? null;
}
