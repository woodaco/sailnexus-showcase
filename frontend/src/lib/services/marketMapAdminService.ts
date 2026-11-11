import { apiService } from '$lib/services/apiService';
import type { PagedResult } from '$lib/types/common';

/** Mirrors DTOs/MarketMap/ClusteringAlgorithmDto.cs. Case must match for JSON binding. */
export type ClusteringAlgorithm =
	| 'KMeans'
	| 'DBSCAN'
	| 'Hierarchical'
	| 'SemanticHybrid'
	| 'MarketBased';

/** Body of POST /api/marketmap/recluster. */
export interface ReclusterRequest {
	algorithm: ClusteringAlgorithm;
	minClusterSize: number;
	maxClusters: number;
	similarityThreshold: number;
	semanticWeight: number;
	marketWeight: number;
	enableOutlierDetection: boolean;
	randomSeed: number;
	maxListings: number;
}

/** Response from POST /api/marketmap/recluster. */
export interface ReclusterResponse {
	analysisId: string;
	auditId: number;
	alreadyRunning: boolean;
}

/** Minimal projection of MarketSegmentSummaryDto used by the admin overview. */
export interface MarketSegmentSummary {
	id: string;
	label: string;
	boatCount: number;
	coherenceScore: number;
	silhouetteScore: number | null;
	algorithmUsed: string;
	centroidPriceP50: number | null;
	marketCategory: string | null;
	lastComputedAt: string;
}

export function defaultReclusterRequest(): ReclusterRequest {
	return {
		algorithm: 'SemanticHybrid',
		minClusterSize: 3,
		maxClusters: 50,
		similarityThreshold: 0.75,
		semanticWeight: 0.7,
		marketWeight: 0.3,
		enableOutlierDetection: true,
		randomSeed: 42,
		maxListings: 0
	};
}

export async function getMarketSegments(
	page = 1,
	pageSize = 50
): Promise<PagedResult<MarketSegmentSummary>> {
	const result = await apiService.getPaged<MarketSegmentSummary>(
		'/api/marketmap/segments',
		{ page, pageSize }
	);
	return {
		items: result.items ?? [],
		totalCount: result.totalCount ?? 0,
		page: result.page ?? page,
		pageSize: result.pageSize ?? pageSize,
		totalPages: result.totalPages ?? 0,
		hasMore: (result.page ?? page) < (result.totalPages ?? 0)
	};
}

export async function triggerRecluster(req: ReclusterRequest): Promise<ReclusterResponse> {
	const response = await apiService.post<ReclusterResponse>('/api/marketmap/recluster', req);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to trigger recluster');
	}
	return response.data;
}
