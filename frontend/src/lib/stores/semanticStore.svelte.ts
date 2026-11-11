import { apiService } from '../services/apiService';
import { logger } from '../utils/logger';
import { notifications } from './toastStore.svelte';

const log = logger.scoped('SemanticStore');
import {
  mapSemanticConfiguration,
  toSemanticConfigurationPayload,
  rollupQualityMetrics,
  type SemanticConfiguration,
  type QualityMetrics
} from '../services/semanticConfigService';
import type {
  SemanticClusterDto,
  SemanticAnalysisResultDto,
  MarketSegmentDto,
  MarketForecastDto,
  CompetitiveAnalysisDto,
  SemanticRecommendationItemDto,
  AdaptiveLearningStatisticsDto,
  AdaptiveLearningConfigurationDto,
  ScraperLearningProfileDto,
  SemanticIntelligenceHealthDto,
  SemanticIntelligenceDashboardDto,
  SemanticPerformanceMetricsDto
} from '../types/semanticIntelligence';

// Re-export types so existing imports `import { SemanticConfiguration }
// from './semanticStore.svelte'` keep resolving after the extraction.
export type { SemanticConfiguration, QualityMetrics };

export interface SystemDiagnostics {
  overallHealth: boolean;
  componentCount: number;
  healthyComponents: number;
  databaseConnection: boolean;
  pythonServiceStatus: string;
  cacheStatus: string;
  lastMaintenanceRun?: string;
  [key: string]: unknown;
}

export interface SemanticReadiness {
  boatListingsCount: number;
  pythonServiceConnected: boolean;
  lastAnalysisTime: string | null;
  clusterCount: number;
  isReady: boolean;
  message: string;
}

export interface AnalysisProgress {
  phase: string;
  progress: number;
  message: string;
}

export interface AnalyzeAllListingsResult {
  success: boolean;
  message: string;
  listingCount: number;
  jobId?: string;
  analysisTypes?: string[];
}

export interface SemanticState {
  // Clustering
  clusters: SemanticClusterDto[];
  selectedCluster: SemanticClusterDto | null;
  recentAnalyses: SemanticAnalysisResultDto[];

  // Market Intelligence
  marketSegments: MarketSegmentDto[];
  selectedSegment: MarketSegmentDto | null;
  marketForecasts: MarketForecastDto[];
  competitiveAnalysis: CompetitiveAnalysisDto | null;

  // Recommendations
  recommendations: SemanticRecommendationItemDto[];
  rejectedItemIds: Set<number>; // Track rejected recommendation items for visual feedback

  // Adaptive Learning
  learningStats: AdaptiveLearningStatisticsDto | null;
  learningConfig: AdaptiveLearningConfigurationDto | null;
  scraperProfiles: ScraperLearningProfileDto[];

  // System Health
  systemHealth: SemanticIntelligenceHealthDto | null;
  dashboard: SemanticIntelligenceDashboardDto | null;
  performanceMetrics: SemanticPerformanceMetricsDto | null;

  // Admin state
  configuration: SemanticConfiguration | null;
  diagnostics: SystemDiagnostics | null;
  qualityMetrics: QualityMetrics | null;

  // Readiness and Bootstrap state
  readiness: SemanticReadiness | null;
  analysisProgress: AnalysisProgress | null;

  // Common state
  loading: {
    clusters: boolean;
    marketSegments: boolean;
    recommendations: boolean;
    learningStats: boolean;
    systemHealth: boolean;
    dashboard: boolean;
    configuration: boolean;
    diagnostics: boolean;
    batchOperation: boolean;
    readiness: boolean;
    analyzeAll: boolean;
  };
  error: string | null;
  lastFetch: Date | null;
}

const initialState: SemanticState = {
  // Clustering
  clusters: [],
  selectedCluster: null,
  recentAnalyses: [],

  // Market Intelligence
  marketSegments: [],
  selectedSegment: null,
  marketForecasts: [],
  competitiveAnalysis: null,

  // Recommendations
  recommendations: [],
  rejectedItemIds: new Set<number>(),

  // Adaptive Learning
  learningStats: null,
  learningConfig: null,
  scraperProfiles: [],

  // System Health
  systemHealth: null,
  dashboard: null,
  performanceMetrics: null,

  // Admin state
  configuration: null,
  diagnostics: null,
  qualityMetrics: null,

  // Readiness and Bootstrap state
  readiness: null,
  analysisProgress: null,

  // Common state
  loading: {
    clusters: false,
    marketSegments: false,
    recommendations: false,
    learningStats: false,
    systemHealth: false,
    dashboard: false,
    configuration: false,
    diagnostics: false,
    batchOperation: false,
    readiness: false,
    analyzeAll: false
  },
  error: null,
  lastFetch: null
};

function createSemanticStore() {
  let state = $state(initialState);

  return {
    get clusters() { return state.clusters; },
    get selectedCluster() { return state.selectedCluster; },
    get recentAnalyses() { return state.recentAnalyses; },
    get marketSegments() { return state.marketSegments; },
    get selectedSegment() { return state.selectedSegment; },
    get marketForecasts() { return state.marketForecasts; },
    get competitiveAnalysis() { return state.competitiveAnalysis; },
    get recommendations() { return state.recommendations; },
    get rejectedItemIds() { return state.rejectedItemIds; },
    get learningStats() { return state.learningStats; },
    get learningConfig() { return state.learningConfig; },
    get scraperProfiles() { return state.scraperProfiles; },
    get systemHealth() { return state.systemHealth; },
    get dashboard() { return state.dashboard; },
    get performanceMetrics() { return state.performanceMetrics; },
    get configuration() { return state.configuration; },
    get diagnostics() { return state.diagnostics; },
    get qualityMetrics() { return state.qualityMetrics; },
    get readiness() { return state.readiness; },
    get analysisProgress() { return state.analysisProgress; },
    get loading() { return state.loading; },
    get error() { return state.error; },
    get lastFetch() { return state.lastFetch; },
    get isLoading() {
      return Object.values(state.loading).some(v => v);
    },

    // Clustering Actions
    async loadClusters(limit: number = 10) {
      state.loading.clusters = true;
      state.error = null;
      try {
        const response = await apiService.getTopClusters(limit);
        if (response.success && response.data) {
          state.clusters = response.data.items ?? [];
          state.lastFetch = new Date();
        } else {
          throw new Error(response.error || 'Failed to load clusters');
        }
      } catch (err) {
        log.error('Failed to load clusters', err);
        state.error = err instanceof Error ? err.message : 'Failed to load clusters';
      } finally {
        state.loading.clusters = false;
      }
    },

    async loadRecentAnalyses(limit: number = 20) {
      state.loading.clusters = true;
      state.error = null;
      try {
        const response = await apiService.getRecentAnalyses(limit);
        if (response.success && response.data) {
          state.recentAnalyses = response.data.items ?? [];
        } else {
          throw new Error(response.error || 'Failed to load recent analyses');
        }
      } catch (err) {
        log.error('Failed to load recent analyses', err);
        state.error = err instanceof Error ? err.message : 'Failed to load recent analyses';
      } finally {
        state.loading.clusters = false;
      }
    },

    selectCluster(cluster: SemanticClusterDto | null) {
      state.selectedCluster = cluster;
    },

    // Market Intelligence Actions
    async loadMarketSegments(segmentType?: string, limit: number = 50) {
      state.loading.marketSegments = true;
      state.error = null;
      try {
        const response = await apiService.getMarketSegments(segmentType, limit);
        if (response.success && response.data) {
          state.marketSegments = response.data.items ?? [];
          state.lastFetch = new Date();
        } else {
          throw new Error(response.error || 'Failed to load market segments');
        }
      } catch (err) {
        log.error('Failed to load market segments', err);
        state.error = err instanceof Error ? err.message : 'Failed to load market segments';
      } finally {
        state.loading.marketSegments = false;
      }
    },

    async loadMarketForecast(category: string, days: number = 30) {
      state.loading.marketSegments = true;
      state.error = null;
      try {
        const response = await apiService.getMarketForecast(category, days);
        if (response.success && response.data) {
          state.marketForecasts = response.data.items ?? [];
        } else {
          throw new Error(response.error || 'Failed to load market forecast');
        }
      } catch (err) {
        log.error('Failed to load market forecast', err);
        state.error = err instanceof Error ? err.message : 'Failed to load market forecast';
      } finally {
        state.loading.marketSegments = false;
      }
    },

    async loadCompetitiveAnalysis(competitorIds: string[] = []) {
      state.loading.marketSegments = true;
      state.error = null;
      try {
        const response = await apiService.getCompetitiveAnalysis(competitorIds);
        if (response.success && response.data) {
          state.competitiveAnalysis = response.data;
        } else {
          throw new Error(response.error || 'Failed to load competitive analysis');
        }
      } catch (err) {
        state.error = err instanceof Error ? err.message : 'Failed to load competitive analysis';
      } finally {
        state.loading.marketSegments = false;
      }
    },

    selectSegment(segment: MarketSegmentDto | null) {
      state.selectedSegment = segment;
    },

    // Recommendations Actions
    async loadRecommendations(maxRecommendations: number = 10) {
      state.loading.recommendations = true;
      state.error = null;
      try {
        const response = await apiService.getPersonalizedRecommendations(maxRecommendations);
        if (response.success && response.data) {
          state.recommendations = response.data.items ?? [];
          state.lastFetch = new Date();
        } else {
          throw new Error(response.error || 'Failed to load recommendations');
        }
      } catch (err) {
        log.error('Failed to load recommendations', err);
        state.error = err instanceof Error ? err.message : 'Failed to load recommendations';
      } finally {
        state.loading.recommendations = false;
      }
    },

    async trackInteraction(recommendationItemId: number, interactionType: string): Promise<boolean> {
      try {
        await apiService.trackRecommendationInteraction(recommendationItemId, interactionType);

        // Track rejections/dislikes for visual feedback
        const isNegativeFeedback = ['dislike', 'negative_feedback', 'not_interested'].includes(interactionType.toLowerCase());
        if (isNegativeFeedback) {
          // Add to rejected set for visual state update
          state.rejectedItemIds = new Set([...state.rejectedItemIds, recommendationItemId]);

          notifications.add({
            type: 'success',
            title: 'Feedback Recorded',
            message: 'We\'ll show you fewer recommendations like this.',
            duration: 3000
          });

          // Remove the item from recommendations array for immediate UI update
          state.recommendations = state.recommendations.filter(r => r.id !== recommendationItemId);
        } else if (['like', 'positive_feedback'].includes(interactionType.toLowerCase())) {
          // Show positive feedback acknowledgment
          notifications.add({
            type: 'success',
            title: 'Thanks for the feedback!',
            message: 'We\'ll show you more recommendations like this.',
            duration: 3000
          });
        }

        return true;
      } catch (err) {
        // Show error notification instead of silently swallowing
        const errorMessage = err instanceof Error ? err.message : 'Failed to record feedback';
        notifications.add({
          type: 'error',
          title: 'Feedback Error',
          message: errorMessage + '. Please try again.',
          duration: 5000
        });
        return false;
      }
    },

    // Check if a recommendation item has been rejected
    isItemRejected(recommendationItemId: number): boolean {
      return state.rejectedItemIds.has(recommendationItemId);
    },

    // Undo a rejection (for undo functionality)
    async undoRejection(recommendationItemId: number): Promise<boolean> {
      try {
        const newSet = new Set(state.rejectedItemIds);
        newSet.delete(recommendationItemId);
        state.rejectedItemIds = newSet;

        // Track the undo as a neutral interaction to cancel the rejection
        await apiService.trackRecommendationInteraction(recommendationItemId, 'undo_rejection');

        notifications.add({
          type: 'info',
          title: 'Rejection Undone',
          message: 'This recommendation can appear again.',
          duration: 3000
        });

        // Reload recommendations to potentially re-include the item
        await this.loadRecommendations();

        return true;
      } catch (err) {
        const errorMessage = err instanceof Error ? err.message : 'Failed to undo rejection';
        notifications.add({
          type: 'error',
          title: 'Undo Error',
          message: errorMessage,
          duration: 5000
        });
        return false;
      }
    },

    // Adaptive Learning Actions
    async loadLearningStats(fromDate?: string, toDate?: string) {
      state.loading.learningStats = true;
      state.error = null;
      try {
        const response = await apiService.getLearningStatistics(fromDate, toDate);
        if (response.success && response.data) {
          state.learningStats = response.data;
          state.lastFetch = new Date();
        } else {
          throw new Error(response.error || 'Failed to load learning statistics');
        }
      } catch (err) {
        log.error('Failed to load learning statistics', err);
        state.error = err instanceof Error ? err.message : 'Failed to load learning statistics';
      } finally {
        state.loading.learningStats = false;
      }
    },

    async loadLearningConfig() {
      state.loading.learningStats = true;
      state.error = null;
      try {
        const response = await apiService.getLearningConfiguration();
        if (response.success && response.data) {
          state.learningConfig = response.data;
        } else {
          throw new Error(response.error || 'Failed to load learning configuration');
        }
      } catch (err) {
        log.error('Failed to load learning configuration', err);
        state.error = err instanceof Error ? err.message : 'Failed to load learning configuration';
      } finally {
        state.loading.learningStats = false;
      }
    },

    async loadScraperProfiles(scraperId?: number) {
      state.loading.learningStats = true;
      state.error = null;
      try {
        const response = await apiService.getScraperLearningProfiles(scraperId);
        if (response.success && response.data) {
          state.scraperProfiles = response.data.items ?? [];
        } else {
          throw new Error(response.error || 'Failed to load scraper profiles');
        }
      } catch (err) {
        log.error('Failed to load scraper profiles', err);
        state.error = err instanceof Error ? err.message : 'Failed to load scraper profiles';
      } finally {
        state.loading.learningStats = false;
      }
    },

    // System Health Actions
    async loadSystemHealth() {
      state.loading.systemHealth = true;
      state.error = null;
      try {
        const response = await apiService.getSemanticSystemHealth();
        if (response.success && response.data) {
          state.systemHealth = response.data;
          state.lastFetch = new Date();
        } else {
          throw new Error(response.error || 'Failed to load system health');
        }
      } catch (err) {
        log.error('Failed to load system health', err);
        state.error = err instanceof Error ? err.message : 'Failed to load system health';
      } finally {
        state.loading.systemHealth = false;
      }
    },

    async loadPerformanceMetrics(fromDate?: string, toDate?: string) {
      state.loading.systemHealth = true;
      state.error = null;
      try {
        const response = await apiService.getSemanticPerformanceMetrics(fromDate, toDate);
        if (response.success && response.data) {
          state.performanceMetrics = response.data;
        } else {
          throw new Error(response.error || 'Failed to load performance metrics');
        }
      } catch (err) {
        log.error('Failed to load performance metrics', err);
        state.error = err instanceof Error ? err.message : 'Failed to load performance metrics';
      } finally {
        state.loading.systemHealth = false;
      }
    },

    // Dashboard Actions
    async loadDashboard(options?: {
      fromDate?: string;
      toDate?: string;
      includeDetailedMetrics?: boolean;
      includeRecentAnalyses?: boolean;
      includeMarketInsights?: boolean;
      includeLearningStatistics?: boolean;
      maxRecentItems?: number;
    }) {
      state.loading.dashboard = true;
      state.error = null;
      try {
        const response = await apiService.getSemanticDashboard({
          fromDate: options?.fromDate,
          toDate: options?.toDate,
          includeDetailedMetrics: options?.includeDetailedMetrics ?? true,
          includeRecentAnalyses: options?.includeRecentAnalyses ?? true,
          includeMarketInsights: options?.includeMarketInsights ?? true,
          includeLearningStatistics: options?.includeLearningStatistics ?? true,
          maxRecentItems: options?.maxRecentItems ?? 10
        });
        if (response.success && response.data) {
          state.dashboard = response.data;

          // Populate related state from dashboard data
          if (response.data.topClusters) {
            state.clusters = response.data.topClusters;
          }
          if (response.data.recentAnalyses) {
            state.recentAnalyses = response.data.recentAnalyses;
          }
          if (response.data.topMarketSegments) {
            state.marketSegments = response.data.topMarketSegments;
          }
          if (response.data.learningStatistics) {
            state.learningStats = response.data.learningStatistics;
          }
          if (response.data.performanceMetrics) {
            state.performanceMetrics = response.data.performanceMetrics;
          }

          state.lastFetch = new Date();
        } else {
          throw new Error(response.error || 'Failed to load dashboard');
        }
      } catch (err) {
        log.error('Failed to load semantic dashboard', err);
        state.error = err instanceof Error ? err.message : 'Failed to load dashboard';
      } finally {
        state.loading.dashboard = false;
      }
    },

    // Admin Configuration Actions
    async loadConfiguration() {
      state.loading.configuration = true;
      state.error = null;
      try {
        const response = await apiService.get<Record<string, unknown>>('/api/SemanticIntelligence/configuration');
        if (response.success && response.data) {
          state.configuration = mapSemanticConfiguration(response.data);
          state.lastFetch = new Date();
        } else {
          throw new Error(response.error || 'Failed to load configuration');
        }
      } catch (err) {
        state.error = err instanceof Error ? err.message : 'Failed to load configuration';
      } finally {
        state.loading.configuration = false;
      }
    },

    async updateConfiguration(config: Partial<SemanticConfiguration>) {
      state.loading.configuration = true;
      state.error = null;
      try {
        const response = await apiService.put<boolean>(
          '/api/SemanticIntelligence/configuration',
          toSemanticConfigurationPayload(config)
        );
        if (response.success) {
          // Reload configuration to get updated values
          await this.loadConfiguration();
        } else {
          throw new Error(response.error || 'Failed to update configuration');
        }
      } catch (err) {
        state.error = err instanceof Error ? err.message : 'Failed to update configuration';
      } finally {
        state.loading.configuration = false;
      }
    },

    // Batch Operations
    async triggerBatchClustering() {
      state.loading.batchOperation = true;
      state.error = null;
      try {
        const response = await apiService.post<{ success: boolean; message?: string }>('/api/SemanticIntelligence/clustering/boats', {
          boatListings: []
        });
        if (!response.success) {
          throw new Error(response.error || 'Failed to trigger batch clustering');
        }
        return true;
      } catch (err) {
        state.error = err instanceof Error ? err.message : 'Failed to trigger batch clustering';
        return false;
      } finally {
        state.loading.batchOperation = false;
      }
    },

    async triggerMarketAnalysis() {
      state.loading.batchOperation = true;
      state.error = null;
      try {
        const response = await apiService.post<unknown>('/api/SemanticIntelligence/market-intelligence/generate-insights', {
          scraperId: 0,
          analysisScope: 'comprehensive'
        });
        if (!response.success) {
          throw new Error(response.error || 'Failed to trigger market analysis');
        }
        return true;
      } catch (err) {
        state.error = err instanceof Error ? err.message : 'Failed to trigger market analysis';
        return false;
      } finally {
        state.loading.batchOperation = false;
      }
    },

    // Diagnostics
    async loadDiagnostics() {
      state.loading.diagnostics = true;
      state.error = null;
      try {
        const response = await apiService.get<SystemDiagnostics>('/api/SemanticIntelligence/diagnostics');
        if (response.success && response.data) {
          state.diagnostics = response.data;
          state.lastFetch = new Date();
        } else {
          throw new Error(response.error || 'Failed to load diagnostics');
        }
      } catch (err) {
        state.error = err instanceof Error ? err.message : 'Failed to load diagnostics';
      } finally {
        state.loading.diagnostics = false;
      }
    },

    async runMaintenance() {
      state.loading.batchOperation = true;
      state.error = null;
      try {
        const response = await apiService.post<boolean>('/api/SemanticIntelligence/maintenance');
        if (!response.success) {
          throw new Error(response.error || 'Failed to run maintenance');
        }
        return true;
      } catch (err) {
        state.error = err instanceof Error ? err.message : 'Failed to run maintenance';
        return false;
      } finally {
        state.loading.batchOperation = false;
      }
    },

    async testPythonService(): Promise<{ connected: boolean; details?: Record<string, unknown> }> {
      state.loading.diagnostics = true;
      try {
        const response = await apiService.get<Record<string, unknown>>('/api/SemanticIntelligence/health/python-service/details');
        if (response.success && response.data) {
          return {
            connected: true,
            details: response.data
          };
        }
        return { connected: false };
      } catch (e) {
        log.debug('Python service health check failed', { error: e });
        return { connected: false };
      } finally {
        state.loading.diagnostics = false;
      }
    },

    async validateSetup(): Promise<boolean> {
      try {
        const response = await apiService.get<boolean>('/api/SemanticIntelligence/validate-setup');
        return response.success && response.data === true;
      } catch (e) {
        log.debug('Semantic setup validation failed', { error: e });
        return false;
      }
    },

    // Quality Metrics
    async loadQualityMetrics(fromDate?: string, toDate?: string) {
      state.loading.systemHealth = true;
      state.error = null;
      try {
        const response = await apiService.getSemanticPerformanceMetrics(fromDate, toDate);
        if (response.success && response.data) {
          const data = response.data;
          state.qualityMetrics = rollupQualityMetrics(data);
          state.performanceMetrics = data;
        } else {
          throw new Error(response.error || 'Failed to load quality metrics');
        }
      } catch (err) {
        state.error = err instanceof Error ? err.message : 'Failed to load quality metrics';
      } finally {
        state.loading.systemHealth = false;
      }
    },

    // Readiness and Bootstrap Operations
    async loadReadiness(): Promise<SemanticReadiness | null> {
      state.loading.readiness = true;
      state.error = null;
      try {
        const response = await apiService.get<SemanticReadiness>('/api/SemanticIntelligence/readiness');
        if (response.success && response.data) {
          state.readiness = response.data;
          return response.data;
        } else {
          throw new Error(response.error || 'Failed to load readiness status');
        }
      } catch (err) {
        state.error = err instanceof Error ? err.message : 'Failed to load readiness status';
        return null;
      } finally {
        state.loading.readiness = false;
      }
    },

    async analyzeAllListings(maxListings: number = 1000): Promise<AnalyzeAllListingsResult | null> {
      state.loading.analyzeAll = true;
      state.error = null;
      state.analysisProgress = { phase: 'starting', progress: 0, message: 'Initiating analysis...' };
      try {
        const response = await apiService.post<AnalyzeAllListingsResult>('/api/SemanticIntelligence/analyze-all-listings', {
          maxListings,
          analysisTypes: ['clustering', 'market-analysis', 'recommendations']
        });
        if (response.success && response.data) {
          state.analysisProgress = {
            phase: 'queued',
            progress: 5,
            message: response.data.message ?? 'Analysis queued'
          };
          return response.data;
        } else {
          throw new Error(response.error || 'Failed to trigger analysis');
        }
      } catch (err) {
        state.error = err instanceof Error ? err.message : 'Failed to trigger analysis';
        state.analysisProgress = {
          phase: 'error',
          progress: 0,
          message: state.error
        };
        return null;
      } finally {
        state.loading.analyzeAll = false;
      }
    },

    updateAnalysisProgress(progress: AnalysisProgress) {
      state.analysisProgress = progress;
    },

    clearAnalysisProgress() {
      state.analysisProgress = null;
    },

    reset() {
      Object.assign(state, initialState);
    },

    clearError() {
      state.error = null;
    }
  };
}

export const semanticStore = createSemanticStore();

// Clean accessors
export const getClusters = () => semanticStore.clusters;
export const getSelectedCluster = () => semanticStore.selectedCluster;
export const getMarketSegments = () => semanticStore.marketSegments;
export const getRecommendations = () => semanticStore.recommendations;
export const getLearningStats = () => semanticStore.learningStats;
export const getSystemHealth = () => semanticStore.systemHealth;
export const getDashboard = () => semanticStore.dashboard;
export const getSemanticLoading = () => semanticStore.loading;
export const getSemanticError = () => semanticStore.error;
