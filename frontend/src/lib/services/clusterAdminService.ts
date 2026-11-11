import { apiService } from '$lib/services/apiService';
import type {
	AnalysisDiffDto,
	AnalysisSummaryDto,
	ClusterDetailDto,
	ClusterHealthDto,
	ClusterInsightsDto,
	ClusterLineageDto,
	ClusterListQuery,
	ClusterMemberDto,
	ClusterOverviewDto,
	ClusterQualityDto,
	ClusterSummaryDto,
	MemberListQuery,
	PagedClusterResult
} from '$lib/types/clusterAdmin';

const BASE = '/api/admin/clusters';

/** Throws with the endpoint path + server error on failure so the store
 * can surface an explicit AdminError instead of silently emptying state. */
async function getJson<T>(path: string): Promise<T> {
	const response = await apiService.get<T>(path);
	if (!response.success || !response.data) {
		throw new Error(response.error || `GET ${path} failed`);
	}
	return response.data;
}

async function postJson<T>(path: string, body: unknown = {}): Promise<T> {
	const response = await apiService.post<T>(path, body);
	if (!response.success || !response.data) {
		throw new Error(response.error || `POST ${path} failed`);
	}
	return response.data;
}

export interface MaintenanceRunDto {
	id: number;
	kind: 'Reconcile' | 'Reindex';
	scope: string | null;
	startedAt: string;
	finishedAt: string | null;
	status: 'Running' | 'Succeeded' | 'Failed' | 'Cancelled';
	itemsConsidered: number;
	itemsAffected: number;
	itemsSkipped: number;
	itemsFailed: number;
	notes: string | null;
	errorMessage: string | null;
	triggeredByUserId: string;
}

export function runReconcile(notes?: string): Promise<MaintenanceRunDto> {
	return postJson<MaintenanceRunDto>(`${BASE}/reconcile`, { notes: notes ?? null });
}

export function runReindex(scope: 'stale' | 'all', notes?: string): Promise<MaintenanceRunDto> {
	return postJson<MaintenanceRunDto>(`${BASE}/reindex`, { scope, notes: notes ?? null });
}

export function listMaintenanceRuns(limit = 25): Promise<MaintenanceRunDto[]> {
	return getJson<MaintenanceRunDto[]>(`${BASE}/maintenance/runs?limit=${limit}`);
}

export function getClusterOverview(): Promise<ClusterOverviewDto> {
	return getJson<ClusterOverviewDto>(`${BASE}/overview`);
}

export function listClusters(query: ClusterListQuery): Promise<PagedClusterResult<ClusterSummaryDto>> {
	const params = new URLSearchParams();
	if (query.analysisId != null) params.set('analysisId', String(query.analysisId));
	params.set('page', String(query.page));
	params.set('pageSize', String(query.pageSize));
	params.set('sort', query.sort);
	if (query.filter) params.set('filter', query.filter);
	return getJson(`${BASE}?${params.toString()}`);
}

export function getCluster(
	clusterKey: string,
	analysisId?: number
): Promise<ClusterDetailDto> {
	const qs = analysisId != null ? `?analysisId=${analysisId}` : '';
	return getJson(`${BASE}/${encodeURIComponent(clusterKey)}${qs}`);
}

export function getClusterMembers(
	clusterKey: string,
	query: MemberListQuery,
	analysisId?: number
): Promise<PagedClusterResult<ClusterMemberDto>> {
	const params = new URLSearchParams();
	if (analysisId != null) params.set('analysisId', String(analysisId));
	params.set('page', String(query.page));
	params.set('pageSize', String(query.pageSize));
	params.set('sort', query.sort);
	return getJson(`${BASE}/${encodeURIComponent(clusterKey)}/members?${params.toString()}`);
}

export function getClusterQuality(
	clusterKey: string,
	analysisId?: number
): Promise<ClusterQualityDto> {
	const qs = analysisId != null ? `?analysisId=${analysisId}` : '';
	return getJson(`${BASE}/${encodeURIComponent(clusterKey)}/quality${qs}`);
}

export function getClusterLineage(clusterKey: string): Promise<ClusterLineageDto> {
	return getJson(`${BASE}/${encodeURIComponent(clusterKey)}/history`);
}

export function getClusterInsights(
	clusterKey: string,
	analysisId?: number
): Promise<ClusterInsightsDto> {
	const qs = analysisId != null ? `?analysisId=${analysisId}` : '';
	return getJson(`${BASE}/${encodeURIComponent(clusterKey)}/insights${qs}`);
}

export function getClusterHealth(): Promise<ClusterHealthDto> {
	return getJson(`${BASE}/health`);
}

export function listAnalyses(
	page = 1,
	pageSize = 20
): Promise<PagedClusterResult<AnalysisSummaryDto>> {
	return getJson(`${BASE}/analyses?page=${page}&pageSize=${pageSize}`);
}

export interface RelabelRequest {
	label: string;
	description?: string | null;
	keyThemes?: string | null;
}

export async function activateAnalysis(analysisId: number): Promise<void> {
	const response = await apiService.post(`${BASE}/analyses/${analysisId}/activate`, {});
	if (!response.success) {
		throw new Error(response.error || 'Failed to activate analysis');
	}
}

export async function discardAnalysis(analysisId: number): Promise<void> {
	const response = await apiService.post(`${BASE}/analyses/${analysisId}/discard`, {});
	if (!response.success) {
		throw new Error(response.error || 'Failed to discard analysis');
	}
}

export async function compareAnalyses(
	fromAnalysisId: number,
	toAnalysisId: number
): Promise<AnalysisDiffDto> {
	const response = await apiService.post<AnalysisDiffDto>(`${BASE}/analyses/compare`, {
		fromAnalysisId,
		toAnalysisId
	});
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to compare analyses');
	}
	return response.data;
}

export interface MergeRequest {
	intoClusterKey: string;
}

export async function mergeCluster(
	sourceKey: string,
	intoClusterKey: string,
	analysisId?: number
): Promise<ClusterDetailDto> {
	const qs = analysisId != null ? `?analysisId=${analysisId}` : '';
	const response = await apiService.post<ClusterDetailDto>(
		`${BASE}/${encodeURIComponent(sourceKey)}/merge${qs}`,
		{ intoClusterKey }
	);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to merge clusters');
	}
	return response.data;
}

export interface MoveItemsRequest {
	itemIds: number[];
	targetClusterKey: string;
}

export interface MoveItemsResult {
	sourceKey: string;
	targetKey: string;
	movedCount: number;
	sourceSizeAfter: number;
	targetSizeAfter: number;
}

export async function moveClusterItems(
	sourceKey: string,
	itemIds: number[],
	targetClusterKey: string,
	analysisId?: number
): Promise<MoveItemsResult> {
	const qs = analysisId != null ? `?analysisId=${analysisId}` : '';
	const response = await apiService.post<MoveItemsResult>(
		`${BASE}/${encodeURIComponent(sourceKey)}/items/move${qs}`,
		{ itemIds, targetClusterKey }
	);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to move cluster items');
	}
	return response.data;
}

export interface ClusterLabelSuggestion {
	label: string;
	description: string;
	keyThemes: string[];
	confidence: number;
}

export interface ClusterLabelSuggestionsResponse {
	clusterKey: string;
	suggestions: ClusterLabelSuggestion[];
}

export async function suggestClusterLabel(
	clusterKey: string,
	analysisId?: number
): Promise<ClusterLabelSuggestionsResponse> {
	const qs = analysisId != null ? `?analysisId=${analysisId}` : '';
	const response = await apiService.post<ClusterLabelSuggestionsResponse>(
		`${BASE}/${encodeURIComponent(clusterKey)}/suggest-label${qs}`,
		{}
	);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to fetch label suggestions');
	}
	return response.data;
}

export interface SplitRequest {
	algorithm: 'kmeans' | 'hierarchical';
	k: number;
	randomSeed?: number;
}

export interface SplitResult {
	sourceKey: string;
	newClusterKeys: string[];
	totalItemsMoved: number;
}

export async function splitCluster(
	clusterKey: string,
	request: SplitRequest,
	analysisId?: number
): Promise<SplitResult> {
	const qs = analysisId != null ? `?analysisId=${analysisId}` : '';
	const response = await apiService.post<SplitResult>(
		`${BASE}/${encodeURIComponent(clusterKey)}/split${qs}`,
		request
	);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to split cluster');
	}
	return response.data;
}

export interface ResyncResult {
	clusterKey: string;
	centroidUpserted: boolean;
	membersIndexed: number;
	membersFailed: number;
	centroidDimension: number;
}

export async function recomputeClusterCentroid(
	clusterKey: string,
	analysisId?: number
): Promise<ResyncResult> {
	const qs = analysisId != null ? `?analysisId=${analysisId}` : '';
	const response = await apiService.post<ResyncResult>(
		`${BASE}/${encodeURIComponent(clusterKey)}/recompute-centroid${qs}`,
		{}
	);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to recompute centroid');
	}
	return response.data;
}

export async function markClusterItemOutlier(
	clusterKey: string,
	itemId: number,
	isOutlier: boolean,
	analysisId?: number
): Promise<void> {
	const qs = analysisId != null ? `?analysisId=${analysisId}` : '';
	const response = await apiService.post(
		`${BASE}/${encodeURIComponent(clusterKey)}/items/${itemId}/mark-outlier${qs}`,
		{ isOutlier }
	);
	if (!response.success) {
		throw new Error(response.error || 'Failed to update outlier flag');
	}
}

export async function relabelCluster(
	clusterKey: string,
	request: RelabelRequest,
	analysisId?: number
): Promise<ClusterDetailDto> {
	const qs = analysisId != null ? `?analysisId=${analysisId}` : '';
	const response = await apiService.post<ClusterDetailDto>(
		`${BASE}/${encodeURIComponent(clusterKey)}/relabel${qs}`,
		request
	);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to relabel cluster');
	}
	return response.data;
}
