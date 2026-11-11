// Type definitions mirroring DTOs/Clusters/ClusterAdminDtos.cs. JSON property
// names match server defaults (camelCase). Keep in sync with the .NET surface.

export interface AnalysisSummaryDto {
	id: number;
	analysisId: string;
	algorithm: string | null;
	createdAt: string;
	isActive: boolean;
	clusterCount: number;
	itemCount: number;
	averageSilhouette: number | null;
	averageCoherence: number | null;
	triggeredByUserId: string | null;
}

export interface ClusterOverviewDto {
	activeAnalysisId: number | null;
	activeAnalysisAlgorithm: string | null;
	activeAnalysisCreatedAt: string | null;
	clusterCount: number;
	itemCount: number;
	outlierClusterCount: number;
	averageSilhouette: number | null;
	averageCoherence: number | null;
	embeddingCoveragePercent: number;
	qdrantSqlDriftCount: number;
	recentAnalyses: AnalysisSummaryDto[];
}

export interface ClusterSummaryDto {
	key: string;
	label: string;
	size: number;
	coherenceScore: number;
	silhouetteScore: number | null;
	algorithmUsed: string | null;
	centroidPriceP50: number | null;
	marketCategory: string | null;
	parentKey: string | null;
	isOutlier: boolean;
	analysisResultId: number;
}

export interface ClusterMemberDto {
	id: number;
	boatListingId: number | null;
	title: string;
	url: string | null;
	price: number | null;
	year: number | null;
	length: number | null;
	make: string | null;
	model: string | null;
	similarityScore: number;
	distanceFromCentroid: number | null;
	priceResidual: number | null;
	isRepresentative: boolean;
	isOutlier: boolean;
}

export interface ClusterDetailDto {
	summary: ClusterSummaryDto;
	description: string | null;
	keyThemes: string | null;
	centroidPriceP10: number | null;
	centroidPriceP90: number | null;
	lineageOriginAnalysisId: number | null;
	createdAt: string;
	representativeItems: ClusterMemberDto[];
	lastOperationAt: string | null;
	lastOperationKind: string | null;
}

export interface HistogramBucketDto {
	min: number;
	max: number;
	count: number;
}

export interface ClusterQualityDto {
	clusterKey: string;
	analysisResultId: number;
	silhouette: number | null;
	coherence: number;
	silhouetteHistogram: HistogramBucketDto[];
	priceResidualHistogram: HistogramBucketDto[];
	distanceDistribution: HistogramBucketDto[];
}

export interface ClusterLineagePointDto {
	analysisId: number;
	analysisCreatedAt: string;
	size: number;
	coherence: number;
	silhouette: number | null;
	parentKey: string | null;
	jaccardWithPrevious: number | null;
}

export interface ClusterLineageDto {
	clusterKey: string;
	history: ClusterLineagePointDto[];
}

export interface DominantFeatureDto {
	feature: string;
	weight: number;
}

export interface ClusterInsightsDto {
	clusterKey: string;
	priceMomentum30dPercent: number | null;
	priceMomentum60dPercent: number | null;
	priceMomentum90dPercent: number | null;
	dominantFeatures: DominantFeatureDto[];
	topDeals: ClusterMemberDto[];
}

export interface ClusterHealthDto {
	embeddingCoveragePercent: number;
	indexedCount: number;
	staleCount: number;
	neverIndexedCount: number;
	qdrantPointCount: number | null;
	sqlClusterItemCount: number;
	driftCount: number;
	lastReconcileAt: string | null;
}

export interface PagedClusterResult<T> {
	items: T[];
	page: number;
	pageSize: number;
	totalCount: number;
}

export interface ClusterListQuery {
	analysisId?: number;
	page: number;
	pageSize: number;
	sort: 'size' | 'coherence' | 'silhouette' | 'priceP50' | 'label';
	filter?: string;
}

export interface MemberListQuery {
	page: number;
	pageSize: number;
	sort: 'similarity' | 'priceResidual' | 'distance';
}

export interface SurvivedClusterDto {
	key: string;
	label: string;
	sizeBefore: number;
	sizeAfter: number;
	sizeDelta: number;
	coherenceBefore: number;
	coherenceAfter: number;
	coherenceDelta: number;
}

export interface AnalysisDiffDto {
	fromAnalysisId: number;
	toAnalysisId: number;
	born: ClusterSummaryDto[];
	died: ClusterSummaryDto[];
	survived: SurvivedClusterDto[];
}

export function defaultClusterListQuery(): ClusterListQuery {
	return { page: 1, pageSize: 25, sort: 'size' };
}

export function defaultMemberListQuery(): MemberListQuery {
	return { page: 1, pageSize: 50, sort: 'similarity' };
}
