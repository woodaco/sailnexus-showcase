/**
 * Wire types for /api/marketmap/*. Mirror DTOs/MarketMap/*.cs.
 *
 * Hand-typed (not generated) because the .NET DTOs are records with positional
 * constructors that the existing enum-generator doesn't introspect. Keep these
 * in lockstep with the .NET side; the snapshot test in Tests/Contracts/
 * golden-payloads guards the wire shape.
 */

export type ClusteringAlgorithm =
  | 'KMeans'
  | 'DBSCAN'
  | 'Hierarchical'
  | 'SemanticHybrid'
  | 'MarketBased';

export interface MarketSegmentSamplePoint {
  boatId: number;
  price: number | null;
  lengthFt: number | null;
  year: number | null;
  make: string | null;
  model: string | null;
  imageUrl: string | null;
  similarityScore: number;
}

export interface MarketSegmentSummary {
  id: string;
  label: string;
  description: string | null;
  boatCount: number;
  coherenceScore: number;
  silhouetteScore: number | null;
  algorithmUsed: string;
  centroidPriceP10: number | null;
  centroidPriceP50: number | null;
  centroidPriceP90: number | null;
  averageLength: number | null;
  marketCategory: string | null;
  keyThemes: readonly string[];
  samplePoints: readonly MarketSegmentSamplePoint[];
  lastComputedAt: string;
}

export interface DistributionBucket {
  label: string;
  binStart: number | null;
  binEnd: number | null;
  count: number;
}

export interface SegmentDistributions {
  price: readonly DistributionBucket[];
  year: readonly DistributionBucket[];
  length: readonly DistributionBucket[];
  location: readonly DistributionBucket[];
}

export interface SegmentBoat {
  boatListingId: number;
  title: string;
  make: string | null;
  model: string | null;
  year: number | null;
  price: number | null;
  lengthFt: number | null;
  city: string | null;
  state: string | null;
  latitude: number | null;
  longitude: number | null;
  imageUrl: string | null;
  sourceUrl: string | null;
  similarityScore: number;
  priceResidual: number | null;
  isRepresentative: boolean;
}

export interface SegmentDetail {
  summary: MarketSegmentSummary;
  distributions: SegmentDistributions;
  representatives: readonly SegmentBoat[];
  outliers: readonly SegmentBoat[];
  totalBoats: number;
}

export interface BoatSegment {
  boatListingId: number;
  segmentId: string;
  segmentLabel: string;
  marketCategory: string | null;
  segmentSize: number;
  similarityScore: number;
  priceResidual: number | null;
}

export interface NearestNeighbor {
  boatListingId: number;
  title: string;
  make: string | null;
  model: string | null;
  year: number | null;
  price: number | null;
  lengthFt: number | null;
  imageUrl: string | null;
  similarityScore: number;
  sharedSegmentId: string | null;
  sharedSegmentLabel: string | null;
}

export interface FavoriteSegment {
  segmentId: string;
  segmentLabel: string;
  marketCategory: string | null;
  favoriteCount: number;
  totalBoatsInSegment: number;
  centroidPriceP50: number | null;
}

export interface SegmentSearchQuery {
  searchTerm?: string;
  marketCategory?: string;
  minCoherence?: number;
  minSize?: number;
  minCentroidPrice?: number;
  maxCentroidPrice?: number;
  page?: number;
  pageSize?: number;
}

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

export interface ReclusterResponse {
  analysisId: string;
  auditId: number;
  alreadyRunning: boolean;
}
