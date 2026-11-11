/**
 * Market Map store — Svelte 5 runes.
 *
 * Carved out from the 800-line semanticStore so the new /app/market-map page
 * has a focused state surface and the existing admin pages keep consuming the
 * legacy store. Single-responsibility: this store knows about segments,
 * favorites, neighbors, and the live-progress channel — nothing else.
 */

import { apiService } from '../services/apiService';
import { logger } from '../utils/logger';
import type {
  MarketSegmentSummary,
  SegmentDetail,
  SegmentBoat,
  BoatSegment,
  NearestNeighbor,
  FavoriteSegment,
  SegmentSearchQuery,
  ReclusterRequest,
  ReclusterResponse,
} from '../types/marketMap';

const log = logger.scoped('MarketMapStore');

export type LiveProgressPhase = 'idle' | 'starting' | 'running' | 'completed' | 'error';

export interface LiveProgress {
  phase: LiveProgressPhase;
  percent: number;
  message: string;
  updatedAt: Date;
}

interface MarketMapState {
  segments: MarketSegmentSummary[];
  segmentsTotalCount: number;
  selectedSegmentId: string | null;
  selectedSegment: SegmentDetail | null;
  favoriteSegments: FavoriteSegment[];
  favoriteOutliers: SegmentBoat[];
  boatSegment: BoatSegment | null;
  neighbors: NearestNeighbor[];
  liveProgress: LiveProgress;
  loading: {
    segments: boolean;
    segmentDetail: boolean;
    favorites: boolean;
    favoriteOutliers: boolean;
    boatSegment: boolean;
    neighbors: boolean;
    recluster: boolean;
  };
  error: string | null;
  lastFetch: Date | null;
}

const initialState: MarketMapState = {
  segments: [],
  segmentsTotalCount: 0,
  selectedSegmentId: null,
  selectedSegment: null,
  favoriteSegments: [],
  favoriteOutliers: [],
  boatSegment: null,
  neighbors: [],
  liveProgress: { phase: 'idle', percent: 0, message: '', updatedAt: new Date() },
  loading: {
    segments: false,
    segmentDetail: false,
    favorites: false,
    favoriteOutliers: false,
    boatSegment: false,
    neighbors: false,
    recluster: false,
  },
  error: null,
  lastFetch: null,
};

function createMarketMapStore() {
  let state = $state<MarketMapState>(structuredClone(initialState));

  return {
    get segments() { return state.segments; },
    get segmentsTotalCount() { return state.segmentsTotalCount; },
    get selectedSegmentId() { return state.selectedSegmentId; },
    get selectedSegment() { return state.selectedSegment; },
    get favoriteSegments() { return state.favoriteSegments; },
    get favoriteOutliers() { return state.favoriteOutliers; },
    get boatSegment() { return state.boatSegment; },
    get neighbors() { return state.neighbors; },
    get liveProgress() { return state.liveProgress; },
    get loading() { return state.loading; },
    get error() { return state.error; },
    get lastFetch() { return state.lastFetch; },
    get isLoadingAny() {
      return Object.values(state.loading).some(Boolean);
    },

    async loadSegments(query: SegmentSearchQuery = {}, signal?: AbortSignal) {
      state.loading.segments = true;
      state.error = null;
      try {
        const response = await apiService.getMarketMapSegments(query);
        if (signal?.aborted) return;
        if (response.success && response.data) {
          state.segments = response.data.items ?? [];
          state.segmentsTotalCount = response.data.totalCount ?? state.segments.length;
          state.lastFetch = new Date();
        } else {
          throw new Error(response.error || 'Failed to load segments');
        }
      } catch (err) {
        if (signal?.aborted) return;
        log.error('loadSegments failed', err);
        state.error = err instanceof Error ? err.message : 'Failed to load segments';
      } finally {
        if (!signal?.aborted) state.loading.segments = false;
      }
    },

    async loadSegmentDetail(segmentId: string, signal?: AbortSignal) {
      state.loading.segmentDetail = true;
      state.selectedSegmentId = segmentId;
      try {
        const response = await apiService.getMarketSegmentDetail(segmentId);
        if (signal?.aborted) return;
        if (response.success && response.data) {
          state.selectedSegment = response.data;
        } else if (response.success && !response.data) {
          state.selectedSegment = null;
        } else {
          throw new Error(response.error || 'Failed to load segment detail');
        }
      } catch (err) {
        if (signal?.aborted) return;
        log.error('loadSegmentDetail failed', err);
        state.error = err instanceof Error ? err.message : 'Failed to load segment detail';
      } finally {
        if (!signal?.aborted) state.loading.segmentDetail = false;
      }
    },

    clearSegmentDetail() {
      state.selectedSegment = null;
      state.selectedSegmentId = null;
    },

    async loadFavoriteSegments(signal?: AbortSignal) {
      state.loading.favorites = true;
      try {
        const response = await apiService.getFavoriteMarketSegments();
        if (signal?.aborted) return;
        if (response.success && response.data) {
          state.favoriteSegments = response.data;
        }
      } catch (err) {
        if (signal?.aborted) return;
        log.error('loadFavoriteSegments failed', err);
      } finally {
        if (!signal?.aborted) state.loading.favorites = false;
      }
    },

    async loadFavoriteOutliers(limit = 3, signal?: AbortSignal) {
      state.loading.favoriteOutliers = true;
      try {
        const response = await apiService.getFavoriteMarketOutliers(limit);
        if (signal?.aborted) return;
        if (response.success && response.data) {
          state.favoriteOutliers = response.data;
        }
      } catch (err) {
        if (signal?.aborted) return;
        log.error('loadFavoriteOutliers failed', err);
      } finally {
        if (!signal?.aborted) state.loading.favoriteOutliers = false;
      }
    },

    async loadBoatSegment(boatId: number, signal?: AbortSignal) {
      state.loading.boatSegment = true;
      try {
        const response = await apiService.getBoatMarketSegment(boatId);
        if (signal?.aborted) return;
        state.boatSegment = response.success && response.data ? response.data : null;
      } catch (err) {
        if (signal?.aborted) return;
        log.error('loadBoatSegment failed', err);
      } finally {
        if (!signal?.aborted) state.loading.boatSegment = false;
      }
    },

    async loadNeighbors(boatId: number, limit = 10, signal?: AbortSignal) {
      state.loading.neighbors = true;
      try {
        const response = await apiService.getMarketMapNeighbors(boatId, limit);
        if (signal?.aborted) return;
        if (response.success && response.data) {
          state.neighbors = response.data;
        }
      } catch (err) {
        if (signal?.aborted) return;
        log.error('loadNeighbors failed', err);
      } finally {
        if (!signal?.aborted) state.loading.neighbors = false;
      }
    },

    async triggerRecluster(request: ReclusterRequest): Promise<ReclusterResponse | null> {
      state.loading.recluster = true;
      try {
        const response = await apiService.triggerMarketMapRecluster(request);
        if (response.success && response.data) {
          state.liveProgress = {
            phase: 'starting',
            percent: 0,
            message: response.data.alreadyRunning ? 'Recluster already in flight' : 'Recluster queued',
            updatedAt: new Date(),
          };
          return response.data;
        }
        throw new Error(response.error || 'Failed to trigger recluster');
      } catch (err) {
        log.error('triggerRecluster failed', err);
        state.error = err instanceof Error ? err.message : 'Failed to trigger recluster';
        return null;
      } finally {
        state.loading.recluster = false;
      }
    },

    // Called from the SignalR subscription on /app/market-map.
    onProgressUpdate(payload: { phase?: string; progress?: number; message?: string }) {
      const phase = (['idle', 'starting', 'running', 'completed', 'error'] as const)
        .find((p) => p === payload.phase) ?? 'running';
      state.liveProgress = {
        phase,
        percent: typeof payload.progress === 'number' ? payload.progress : state.liveProgress.percent,
        message: payload.message ?? state.liveProgress.message,
        updatedAt: new Date(),
      };
    },

    onAnalysisCompleted() {
      state.liveProgress = {
        phase: 'completed',
        percent: 100,
        message: 'Market map updated',
        updatedAt: new Date(),
      };
    },

    onAnalysisError(message: string) {
      state.liveProgress = {
        phase: 'error',
        percent: 0,
        message,
        updatedAt: new Date(),
      };
    },

    reset() {
      state = structuredClone(initialState);
    },
  };
}

export const marketMapStore = createMarketMapStore();
