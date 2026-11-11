import { apiService } from '$lib/services/apiService';

/** Public read surface for the clustering subsystem. Thin wrappers over
 * /api/clusters/* with explicit error throws so consuming components can
 * render `{:catch}` blocks rather than swallowing failures. */

export interface SegmentDto {
	key: string;
	label: string;
	size: number;
	coherenceScore: number;
	centroidPriceP50: number | null;
	marketCategory: string | null;
	isOutlier: boolean;
}

export interface SegmentListingDto {
	id: number;
	title: string;
	url: string | null;
	price: number | null;
	year: number | null;
	length: number | null;
	make: string | null;
	model: string | null;
	similarityScore: number;
	priceResidual: number | null;
}

export interface DominantFeatureDto {
	feature: string;
	weight: number;
}

export interface SegmentInsightsDto {
	clusterKey: string;
	priceMomentum30dPercent: number | null;
	priceMomentum60dPercent: number | null;
	priceMomentum90dPercent: number | null;
	dominantFeatures: DominantFeatureDto[];
	topDeals: SegmentListingDto[];
}

async function getJson<T>(path: string): Promise<T> {
	const response = await apiService.get<T>(path);
	if (!response.success || !response.data) {
		throw new Error(response.error || `GET ${path} failed`);
	}
	return response.data;
}

export function listSegments(page = 1, pageSize = 25, sort = 'size'): Promise<SegmentDto[]> {
	const params = new URLSearchParams({
		page: String(page),
		pageSize: String(pageSize),
		sort
	});
	return getJson<SegmentDto[]>(`/api/clusters/segments?${params.toString()}`);
}

export function listSegmentListings(
	clusterKey: string,
	page = 1,
	pageSize = 50,
	sort: 'similarity' | 'priceResidual' | 'distance' = 'similarity'
): Promise<SegmentListingDto[]> {
	const params = new URLSearchParams({
		page: String(page),
		pageSize: String(pageSize),
		sort
	});
	return getJson<SegmentListingDto[]>(
		`/api/clusters/${encodeURIComponent(clusterKey)}/listings?${params.toString()}`
	);
}

export function getSegmentInsights(clusterKey: string): Promise<SegmentInsightsDto> {
	return getJson<SegmentInsightsDto>(
		`/api/clusters/${encodeURIComponent(clusterKey)}/insights`
	);
}

export function getSimilarBoats(boatListingId: number, limit = 6): Promise<SegmentListingDto[]> {
	return getJson<SegmentListingDto[]>(
		`/api/clusters/similar/${boatListingId}?limit=${limit}`
	);
}
