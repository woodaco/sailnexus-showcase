import { notifications } from './toastStore.svelte';
import { apiService } from '../services/apiService';
import { logger } from '../utils/logger';
import {
  DEFAULT_LEARNING_CONFIGURATION,
  mapLearningConfiguration,
} from '../services/learningConfigService';

const log = logger.scoped('AdaptiveLearningStore');

// Adaptive Learning specific types
export interface LearningSystemStatistics {
  totalRules: number;
  activeRules: number;
  averageSuccessRate: number;
  totalApplications: number;
  recentApplications: number;
  performanceScore: number;
  learningEfficiency: number;
  adaptationRate: number;
  knowledgeGrowth: number;
  systemAccuracy: number;
  lastOptimization: string;
  optimizationHistory: OptimizationEvent[];
}

export interface OptimizationEvent {
  id: string;
  timestamp: string;
  type: 'automatic' | 'manual';
  rulesOptimized: number;
  performanceImprovement: number;
  description: string;
  metrics: Record<string, number>;
}

export interface LearningRulePerformance {
  ruleId: number;
  ruleName: string;
  applicationCount: number;
  successRate: number;
  averageConfidence: number;
  performanceScore: number;
  recentPerformance: PerformanceDataPoint[];
  strengths: string[];
  weaknesses: string[];
  recommendedActions: string[];
  lastEvaluation: string;
}

export interface PerformanceDataPoint {
  timestamp: string;
  successRate: number;
  confidence: number;
  applicationCount: number;
  performanceScore: number;
}

export interface LearningEvent {
  id: string;
  eventType: 'rule_created' | 'rule_applied' | 'rule_updated' | 'rule_deactivated' | 'optimization_run';
  timestamp: string;
  scraperId: number;
  scraperName: string;
  ruleId?: number;
  ruleName?: string;
  description: string;
  impact: 'low' | 'medium' | 'high';
  metrics: Record<string, unknown>;
  context: Record<string, unknown>;
}

export interface LearningRecommendation {
  id: string;
  type: 'rule_optimization' | 'parameter_tuning' | 'data_collection' | 'strategy_change';
  title: string;
  description: string;
  priority: 'low' | 'medium' | 'high' | 'critical';
  confidence: number;
  expectedImprovement: number;
  effort: 'low' | 'medium' | 'high';
  timeline: string;
  steps: string[];
  metrics: string[];
  ruleIds: number[];
  scraperIds: number[];
  generatedAt: string;
}

export interface ScraperLearningProfile {
  scraperId: number;
  scraperName: string;
  totalRules: number;
  activeRules: number;
  averagePerformance: number;
  learningMaturity: 'beginner' | 'intermediate' | 'advanced' | 'expert';
  strengths: string[];
  improvementAreas: string[];
  recentLearnings: LearningEvent[];
  performanceTrends: PerformanceDataPoint[];
  lastOptimization: string;
  nextOptimizationRecommended: string;
}

export interface LearningInsight {
  id: string;
  type: 'pattern' | 'anomaly' | 'opportunity' | 'risk';
  category: string;
  title: string;
  description: string;
  confidence: number;
  impact: string;
  actionable: boolean;
  recommendations: string[];
  dataEvidence: unknown[];
  validFrom: string;
  validTo?: string;
  tags: string[];
}

export interface LearningConfiguration {
  adaptationStrategy: 'conservative' | 'balanced' | 'aggressive';
  learningRate: number;
  confidenceThreshold: number;
  maxRulesPerScraper: number;
  optimizationFrequency: 'daily' | 'weekly' | 'monthly';
  performanceThreshold: number;
  autoOptimization: boolean;
  feedbackIncorporation: boolean;
  experimentalFeatures: boolean;
}

// Store state interface
export interface AdaptiveLearningState {
  // System Statistics and Performance
  systemStats: LearningSystemStatistics | null;
  rulePerformances: LearningRulePerformance[];

  // Learning Events and History
  learningEvents: LearningEvent[];
  recentEvents: LearningEvent[];

  // Recommendations and Insights
  recommendations: LearningRecommendation[];
  insights: LearningInsight[];
  rejectionInsights: unknown | null;

  // Scraper Learning Profiles
  scraperProfiles: ScraperLearningProfile[];
  scraperProfilesTotalCount: number;

  // Configuration
  configuration: LearningConfiguration;

  // Real-time monitoring
  isOptimizing: boolean;
  optimizationProgress: number;
  optimizationScraperId: number | null;
  optimizationStage: string | null;
  lastOptimization: Date | null;
  liveRuleApplications: number;

  loading: boolean;
  error: string | null;
  // Per-board fetch errors so a failed load surfaces an error state instead
  // of masquerading as an empty board (the shared `error` is overwritten by
  // whichever loader ran last, so these stay tab-scoped).
  recommendationsError: string | null;
  insightsError: string | null;
  lastFetch: Date | null;

  timeframe: 'day' | 'week' | 'month' | 'quarter';
}

// Configuration defaults live in learningConfigService so they can be
// reused by the mapper without dragging the whole store in. Aliased
// here to keep the local references in `initialState` readable.
const initialConfiguration: LearningConfiguration = DEFAULT_LEARNING_CONFIGURATION;

const initialState: AdaptiveLearningState = {
  systemStats: null,
  rulePerformances: [],
  learningEvents: [],
  recentEvents: [],
  recommendations: [],
  insights: [],
  rejectionInsights: null,
  scraperProfiles: [],
  scraperProfilesTotalCount: 0,
  configuration: initialConfiguration,
  isOptimizing: false,
  optimizationProgress: 0,
  optimizationScraperId: null,
  optimizationStage: null,
  lastOptimization: null,
  liveRuleApplications: 0,
  loading: false,
  error: null,
  recommendationsError: null,
  insightsError: null,
  lastFetch: null,
  timeframe: 'week'
};

/**
 * Map the backend `/learning/statistics` response to the frontend's
 * `LearningSystemStatistics` shape. The backend DTO field names diverged
 * from the frontend's expected names over time (e.g. backend
 * `adaptationSuccessRate` → frontend `adaptationRate`); rather than
 * renaming everything across both layers, this mapper bridges them.
 *
 * Missing-field-safe: every read falls back to 0/empty so the perf-tab
 * `.toLocaleString()` / `.toFixed()` calls never crash on a partial
 * payload (the cause of a real Round-2 audit defect).
 */
function mapSystemStatistics(raw: Record<string, unknown> | null | undefined): LearningSystemStatistics {
  const r = raw ?? {};
  const num = (k: string, fallback = 0): number => {
    const v = r[k];
    return typeof v === 'number' && Number.isFinite(v) ? v : fallback;
  };

  const activeRules = num('activeRules');
  const inactiveRules = num('inactiveRules');
  const totalRules = num('totalRules', activeRules + inactiveRules);

  return {
    totalRules,
    activeRules,
    averageSuccessRate: num('averageSuccessRate', num('adaptationSuccessRate')),
    totalApplications: num('totalApplications', num('totalAdaptationsApplied')),
    recentApplications: num('recentApplications', num('totalAdaptationsApplied')),
    performanceScore: num('performanceScore', num('averagePerformanceImprovement')),
    learningEfficiency: num('learningEfficiency'),
    adaptationRate: num('adaptationRate', num('adaptationSuccessRate')),
    knowledgeGrowth: num('knowledgeGrowth', num('averageImprovementRate')),
    systemAccuracy: num('systemAccuracy', num('adaptationSuccessRate')),
    lastOptimization: typeof r['lastOptimization'] === 'string' ? (r['lastOptimization'] as string) : '',
    optimizationHistory: Array.isArray(r['optimizationHistory'])
      ? (r['optimizationHistory'] as OptimizationEvent[])
      : [],
  };
}

/**
 * Map a backend `RulePerformanceDto` row to the frontend's
 * `LearningRulePerformance`. Bridges name drift (`confidenceScore` →
 * `averageConfidence`) and provides safe defaults so per-rule rendering
 * never crashes on partial data.
 */
function mapRulePerformanceRow(raw: Record<string, unknown>): LearningRulePerformance {
  const r = raw ?? {};
  const num = (k: string, fallback = 0): number => {
    const v = r[k];
    return typeof v === 'number' && Number.isFinite(v) ? v : fallback;
  };
  const str = (k: string, fallback = ''): string => {
    const v = r[k];
    return typeof v === 'string' ? v : fallback;
  };
  return {
    ruleId: num('ruleId'),
    ruleName: str('ruleName'),
    applicationCount: num('applicationCount'),
    successRate: num('successRate'),
    averageConfidence: num('averageConfidence', num('confidenceScore')),
    performanceScore: num('performanceScore'),
    recentPerformance: Array.isArray(r['recentPerformance']) ? (r['recentPerformance'] as PerformanceDataPoint[]) : [],
    strengths: Array.isArray(r['strengths']) ? (r['strengths'] as string[]) : [],
    weaknesses: Array.isArray(r['weaknesses']) ? (r['weaknesses'] as string[]) : [],
    recommendedActions: Array.isArray(r['recommendedActions']) ? (r['recommendedActions'] as string[]) : [],
    lastEvaluation: str('lastEvaluation', str('lastApplied')),
    // Round-2 additions — preserve passthrough so RulesTab can render them.
    ...(typeof r['ruleType'] === 'string' ? { ruleType: r['ruleType'] } : {}),
    ...(typeof r['ruleCategory'] === 'string' ? { ruleCategory: r['ruleCategory'] } : {}),
    ...(typeof r['scraperId'] === 'number' ? { scraperId: r['scraperId'] } : {}),
    ...(typeof r['isActive'] === 'boolean' ? { isActive: r['isActive'] } : {}),
  } as LearningRulePerformance;
}

function createAdaptiveLearningStore() {
  let state = $state(initialState);

  return {
    get systemStats() { return state.systemStats; },
    get rulePerformances() { return state.rulePerformances; },
    get learningEvents() { return state.learningEvents; },
    get recentEvents() { return state.recentEvents; },
    get recommendations() { return state.recommendations; },
    get insights() { return state.insights; },
    get rejectionInsights() { return state.rejectionInsights; },
    get scraperProfiles() { return state.scraperProfiles; },
    get scraperProfilesTotalCount() { return state.scraperProfilesTotalCount; },
    get configuration() { return state.configuration; },
    get isOptimizing() { return state.isOptimizing; },
    get optimizationProgress() { return state.optimizationProgress; },
    get optimizationScraperId() { return state.optimizationScraperId; },
    get optimizationStage() { return state.optimizationStage; },
    get lastOptimization() { return state.lastOptimization; },
    get liveRuleApplications() { return state.liveRuleApplications; },
    get loading() { return state.loading; },
    get error() { return state.error; },
    get recommendationsError() { return state.recommendationsError; },
    get insightsError() { return state.insightsError; },
    get lastFetch() { return state.lastFetch; },
    get timeframe() { return state.timeframe; },

    // Derived getters
    get criticalRecommendations() {
      return state.recommendations.filter(r => r.priority === 'critical');
    },
    get highPerformanceRules() {
      return state.rulePerformances.filter(r => r.performanceScore > 0.9);
    },
    get underperformingRules() {
      return state.rulePerformances.filter(r => r.performanceScore < 0.6);
    },
    get recentOptimizations() {
      return state.systemStats?.optimizationHistory?.slice(0, 5) || [];
    },
    get systemHealthScore() {
      if (!state.systemStats) return 0;
      const { performanceScore, learningEfficiency, systemAccuracy } = state.systemStats;
      return (performanceScore + learningEfficiency + systemAccuracy) / 3;
    },

    // Actions - System Statistics and Performance
    async loadSystemStatistics() {
      state.loading = true;
      state.error = null;

      try {
        const response = await apiService.get('/api/SemanticIntelligence/learning/statistics');
        
        if (!response.success || !response.data) {
          throw new Error(response.error || 'Failed to load system statistics');
        }

        state.systemStats = mapSystemStatistics(response.data as Record<string, unknown>);
        state.lastFetch = new Date();
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to load system statistics';
        state.error = errorMessage;
        log.error('Failed to load system statistics', error);
      } finally {
        state.loading = false;
      }
    },

    async loadRulePerformances(scraperIds: number[] = []) {
      state.loading = true;
      state.error = null;

      try {
        const queryParams = scraperIds.length > 0 ? `?scraperIds=${scraperIds.join(',')}` : '';
        const response = await apiService.get(`/api/SemanticIntelligence/learning/rules/performance${queryParams}`);
        
        if (!response.success || !response.data) {
          throw new Error(response.error || 'Failed to load rule performances');
        }

        // Backend returns a PagedResult<RulePerformanceDto>. Map snake-mismatched
        // fields (confidenceScore → averageConfidence) and fill missing fields
        // with safe defaults so template rendering never crashes on undefined.
        const raw = response.data as unknown;
        const rows = Array.isArray(raw)
          ? (raw as Record<string, unknown>[])
          : (((raw as { items?: Record<string, unknown>[] })?.items) ?? []);
        state.rulePerformances = rows.map(mapRulePerformanceRow);
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to load rule performances';
        state.error = errorMessage;
        log.error('Failed to load rule performances', error);
      } finally {
        state.loading = false;
      }
    },

    // Actions - Learning Events
    async loadLearningEvents(filters: {
      scraperIds?: number[];
      eventTypes?: string[];
      fromDate?: Date;
      toDate?: Date;
      limit?: number;
    } = {}) {
      state.loading = true;
      state.error = null;

      try {
        const queryParams = new URLSearchParams();
        if (filters.scraperIds?.length) queryParams.append('scraperIds', filters.scraperIds.join(','));
        if (filters.eventTypes?.length) queryParams.append('eventTypes', filters.eventTypes.join(','));
        if (filters.fromDate) queryParams.append('fromDate', filters.fromDate.toISOString());
        if (filters.toDate) queryParams.append('toDate', filters.toDate.toISOString());
        if (filters.limit) queryParams.append('limit', filters.limit.toString());

        const response = await apiService.get(`/api/SemanticIntelligence/learning/events?${queryParams}`);
        
        if (!response.success || !response.data) {
          throw new Error(response.error || 'Failed to load learning events');
        }

        // Backend returns a PagedResult<LearningEventDto> — pull items off it.
        // Tolerate the legacy raw-array shape for safety.
        const raw = response.data as unknown;
        const events: LearningEvent[] = Array.isArray(raw)
          ? (raw as LearningEvent[])
          : ((raw as { items?: LearningEvent[] })?.items ?? []);
        state.learningEvents = events;
        state.recentEvents = events.slice(0, 10);
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to load learning events';
        state.error = errorMessage;
        log.error('Failed to load learning events', error);
      } finally {
        state.loading = false;
      }
    },

    // Actions - Scraper Profiles
    async loadScraperProfiles(scraperIds: number[] = []) {
      state.loading = true;
      state.error = null;

      try {
        const paged = await apiService.getPaged<ScraperLearningProfile>(
          '/api/SemanticIntelligence/learning/scrapers/profiles',
          scraperIds.length > 0 ? { scraperIds: scraperIds.join(',') } : undefined
        );

        state.scraperProfiles = paged.items ?? [];
        state.scraperProfilesTotalCount = paged.totalCount ?? state.scraperProfiles.length;
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to load scraper profiles';
        state.error = errorMessage;
        log.error('Failed to load scraper profiles', error);
      } finally {
        state.loading = false;
      }
    },

    // Actions - Optimization
    async optimizeLearningRules(scraperId: number) {
      state.isOptimizing = true;
      state.optimizationProgress = 0;
      state.error = null;

      try {
        const response = await apiService.post(`/api/SemanticIntelligence/learning/scrapers/${scraperId}/optimize`);
        
        if (!response.success) {
          throw new Error(response.error || 'Failed to optimize learning rules');
        }

        state.lastOptimization = new Date();
        state.optimizationProgress = 100;

        notifications.add({
          type: 'success',
          title: 'Optimization Complete',
          message: `Learning rules optimized for scraper ${scraperId}`,
          duration: 4000
        });

        // Reload data to reflect changes
        await this.loadSystemStatistics();
        await this.loadScraperProfiles([scraperId]);

        return response.data;
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to optimize learning rules';
        state.error = errorMessage;
        notifications.add({
          type: 'error',
          title: 'Optimization Failed',
          message: errorMessage
        });
        throw error;
      } finally {
        state.isOptimizing = false;
        state.optimizationProgress = 0;
      }
    },

    // Actions - Recommendations and Insights
    async generateLearningRecommendations(scraperIds: number[] = []) {
      state.loading = true;
      state.error = null;
      state.recommendationsError = null;

      try {
        const queryParams = new URLSearchParams();
        if (scraperIds.length > 0) queryParams.append('scraperIds', scraperIds.join(','));

        const response = await apiService.get(`/api/SemanticIntelligence/learning/recommendations?${queryParams}`);

        if (!response.success || !response.data) {
          throw new Error(response.error || 'Failed to generate recommendations');
        }

        // Backend may evolve toward { items: [...] } envelope; map either.
        const raw = response.data as unknown;
        state.recommendations = (Array.isArray(raw)
          ? (raw as LearningRecommendation[])
          : (((raw as { items?: LearningRecommendation[] })?.items) ?? []));

        // Also load insights from backend
        await this.generateLearningInsights();

        return state.recommendations;
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to generate recommendations';
        state.error = errorMessage;
        state.recommendationsError = errorMessage;
        log.warn('Recommendation endpoint unavailable; surfacing error', { error: errorMessage });
        state.recommendations = [];
      } finally {
        state.loading = false;
      }
    },

    async generateLearningInsights() {
      state.insightsError = null;
      try {
        const response = await apiService.get('/api/SemanticIntelligence/learning/insights');

        if (!response.success || !response.data) {
          throw new Error(response.error || 'Failed to generate insights');
        }

        const raw = response.data as unknown;
        state.insights = (Array.isArray(raw)
          ? (raw as LearningInsight[])
          : (((raw as { items?: LearningInsight[] })?.items) ?? []));
        return state.insights;
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to load insights';
        state.insightsError = errorMessage;
        log.warn('Insights endpoint unavailable; surfacing error', { error: errorMessage });
        state.insights = [];
        return [];
      }
    },

    /**
     * Persisted dismiss — calls the backend with reason + category so the
     * card stays hidden for this admin (30-day TTL configurable via the
     * `DismissalTtlDays` knob on AdaptiveLearningConfiguration). The SignalR
     * `LearningRecommendationsRefreshed` event then triggers a re-fetch
     * automatically, so we don't need to splice locally first.
     */
    async dismissRecommendationWithReason(recId: string, reason: string, category: string) {
      try {
        const res = await apiService.post(
          `/api/SemanticIntelligence/learning/recommendations/${encodeURIComponent(recId)}/dismiss`,
          { reason, category }
        );
        if (!res.success) throw new Error(res.error || 'Dismiss failed');
        // Optimistically remove locally so the card disappears before the
        // SignalR refresh debounces in.
        state.recommendations = state.recommendations.filter(r => r.id !== recId);
      } catch (error) {
        notifications.add({
          type: 'error',
          title: 'Dismiss failed',
          message: error instanceof Error ? error.message : String(error),
          duration: 5000,
        });
      }
    },

    /** Same shape, against the insights endpoint. */
    async dismissInsightWithReason(insightId: string, reason: string, category: string) {
      try {
        const res = await apiService.post(
          `/api/SemanticIntelligence/learning/insights/${encodeURIComponent(insightId)}/dismiss`,
          { reason, category }
        );
        if (!res.success) throw new Error(res.error || 'Dismiss failed');
        state.insights = state.insights.filter(i => i.id !== insightId);
      } catch (error) {
        notifications.add({
          type: 'error',
          title: 'Dismiss failed',
          message: error instanceof Error ? error.message : String(error),
          duration: 5000,
        });
      }
    },

    async loadRejectionInsights(): Promise<void> {
      state.loading = true;
      state.error = null;
      try {
        const response = await apiService.get('/api/SemanticIntelligence/learning/rejection-insights');
        if (!response.success) {
          throw new Error(response.error || 'Failed to load rejection insights');
        }
        state.rejectionInsights = response.data ?? null;
      } catch (error) {
        state.error = error instanceof Error ? error.message : 'Failed to load rejection insights';
        notifications.add({ type: 'error', title: 'Load Failed', message: state.error, duration: 5000 });
      } finally {
        state.loading = false;
      }
    },

    // Configuration Management
    async loadConfiguration() {
      state.loading = true;
      state.error = null;

      try {
        const response = await apiService.get('/api/SemanticIntelligence/learning/configuration');

        if (!response.success || !response.data) {
          throw new Error(response.error || 'Failed to load configuration');
        }

        state.configuration = mapLearningConfiguration(response.data as Record<string, unknown>);
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to load configuration';
        state.error = errorMessage;
        log.error('Failed to load adaptive learning configuration', error);
      } finally {
        state.loading = false;
      }
    },

    async updateConfiguration(newConfig: Partial<LearningConfiguration>) {
      state.loading = true;
      state.error = null;

      try {
        const updatedConfig = { ...state.configuration, ...newConfig };

        // Save to backend using the learning configuration endpoint
        const response = await apiService.put('/api/SemanticIntelligence/learning/configuration', updatedConfig);

        if (!response.success) {
          throw new Error(response.error || 'Failed to update configuration');
        }

        // Update local state with response data if available — the
        // mapper keeps the user-supplied edits as defaults so any
        // server-corrected fields cleanly overlay them.
        state.configuration = response.data
          ? mapLearningConfiguration(response.data as Record<string, unknown>, updatedConfig)
          : updatedConfig;

        notifications.add({
          type: 'success',
          title: 'Configuration Updated',
          message: 'Learning system configuration has been saved to database',
          duration: 3000
        });

        return state.configuration;
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to update configuration';
        state.error = errorMessage;
        notifications.add({
          type: 'error',
          title: 'Configuration Update Failed',
          message: errorMessage
        });
        throw error;
      } finally {
        state.loading = false;
      }
    },

    async resetConfiguration() {
      state.loading = true;
      state.error = null;

      try {
        const response = await apiService.post('/api/SemanticIntelligence/learning/configuration/reset');

        if (!response.success) {
          throw new Error(response.error || 'Failed to reset configuration');
        }

        state.configuration = response.data
          ? mapLearningConfiguration(response.data as Record<string, unknown>)
          : initialConfiguration;

        notifications.add({
          type: 'success',
          title: 'Configuration Reset',
          message: 'Learning system configuration has been reset to defaults',
          duration: 3000
        });

        return state.configuration;
      } catch (error) {
        const errorMessage = error instanceof Error ? error.message : 'Failed to reset configuration';
        state.error = errorMessage;
        notifications.add({
          type: 'error',
          title: 'Reset Failed',
          message: errorMessage
        });
        throw error;
      } finally {
        state.loading = false;
      }
    },

    handleOptimizationProgress(progress: number) {
      state.optimizationProgress = progress;
    },

    handleLearningEvent(event: LearningEvent) {
      state.learningEvents = [event, ...state.learningEvents.slice(0, 99)]; // Keep last 100
      state.recentEvents = [event, ...state.recentEvents.slice(0, 9)]; // Keep last 10
      
      // Show notification for important events
      if (event.impact === 'high') {
        notifications.add({
          type: 'info',
          title: 'Learning Event',
          message: event.description,
          duration: 4000
        });
      }
    },

    // Utility actions — `reset()` is consumed by authStore.resetAllCachedStores
    // on logout/impersonation switches, so it must stay.
    reset() {
      Object.assign(state, initialState);
    },

    /**
     * Wire window-level SignalR fan-outs (dispatched by signalrService) into
     * the store. Call once on app boot (the +layout.svelte of the admin
     * section is the natural spot). Safe to call multiple times — the
     * listeners check a module-level flag to avoid double-binding.
     */
    initSignalRBridge() {
      if (typeof window === 'undefined') return;
      if ((window as unknown as { __adaptiveLearningSignalRBound?: boolean }).__adaptiveLearningSignalRBound) return;
      (window as unknown as { __adaptiveLearningSignalRBound?: boolean }).__adaptiveLearningSignalRBound = true;

      const upsertRule = (incoming: Record<string, unknown>) => {
        const id = (incoming.id as number | undefined) ?? null;
        if (id === null) return;
        const i = state.rulePerformances.findIndex(r => r.ruleId === id);
        const mapped: LearningRulePerformance = {
          ruleId: id,
          ruleName: String(incoming.ruleName ?? ''),
          applicationCount: Number(incoming.applicationCount ?? 0),
          successRate: Number(incoming.successRate ?? 0),
          averageConfidence: Number(incoming.confidenceScore ?? 0),
          performanceScore: Number(incoming.performanceScore ?? 0),
          recentPerformance: [],
          strengths: [],
          weaknesses: [],
          recommendedActions: [],
          lastEvaluation: String(incoming.updatedAt ?? new Date().toISOString()),
        };
        if (i >= 0) state.rulePerformances[i] = mapped;
        else state.rulePerformances.push(mapped);
      };

      const removeRule = (ruleId: number) => {
        state.rulePerformances = state.rulePerformances.filter(r => r.ruleId !== ruleId);
      };

      window.addEventListener('learningRuleCreated', (e: Event) => {
        const detail = (e as CustomEvent).detail as Record<string, unknown> | undefined;
        if (detail) upsertRule(detail);
      });
      window.addEventListener('learningRuleUpdated', (e: Event) => {
        const detail = (e as CustomEvent).detail as Record<string, unknown> | undefined;
        if (detail) upsertRule(detail);
      });
      window.addEventListener('learningRuleDeactivated', (e: Event) => {
        const detail = (e as CustomEvent).detail as Record<string, unknown> | undefined;
        const id = detail?.ruleId as number | undefined;
        if (typeof id === 'number') removeRule(id);
      });
      window.addEventListener('learningRuleApplied', () => {
        state.liveRuleApplications = (state.liveRuleApplications || 0) + 1;
      });
      window.addEventListener('learningOptimizationStarted', (e: Event) => {
        const detail = (e as CustomEvent).detail as { scraperId?: number } | undefined;
        state.isOptimizing = true;
        state.optimizationProgress = 0;
        state.optimizationScraperId = detail?.scraperId ?? null;
        state.optimizationStage = 'started';
      });
      window.addEventListener('learningOptimizationProgress', (e: Event) => {
        const detail = (e as CustomEvent).detail as { scraperId?: number; percent?: number; stage?: string } | undefined;
        if (typeof detail?.percent === 'number') state.optimizationProgress = detail.percent;
        if (typeof detail?.stage === 'string') state.optimizationStage = detail.stage;
        if (typeof detail?.scraperId === 'number') state.optimizationScraperId = detail.scraperId;
      });
      window.addEventListener('learningOptimizationFinished', (e: Event) => {
        const detail = (e as CustomEvent).detail as { scraperId?: number } | undefined;
        state.isOptimizing = false;
        state.optimizationProgress = 100;
        state.optimizationStage = 'finished';
        state.lastOptimization = new Date();
        // After an optimization finishes, refresh the rule performance list
        // so the admin sees deactivations + adjustments immediately.
        if (typeof detail?.scraperId === 'number') {
          // Fire-and-forget — failures here would already surface as toasts
          // from loadRulePerformances itself.
          void (this as unknown as { loadRulePerformances: (ids?: number[]) => Promise<unknown> })
            .loadRulePerformances([detail.scraperId]);
        }
      });
      window.addEventListener('learningConfigurationChanged', (e: Event) => {
        const detail = (e as CustomEvent).detail as Record<string, unknown> | undefined;
        if (detail) state.configuration = mapLearningConfiguration(detail);
      });

      // Recommendations + Insights live refresh (Addition C). Debounce
      // a bit so rapid bursts (e.g. one stream batch yielding 5 rule_proposed
      // envelopes in a row) collapse into a single re-fetch.
      let recDebounce: ReturnType<typeof setTimeout> | null = null;
      let insightDebounce: ReturnType<typeof setTimeout> | null = null;
      window.addEventListener('learningRecommendationsRefreshed', () => {
        if (recDebounce) clearTimeout(recDebounce);
        recDebounce = setTimeout(() => {
          void (this as unknown as { generateLearningRecommendations: () => Promise<unknown> })
            .generateLearningRecommendations();
        }, 300);
      });
      window.addEventListener('learningInsightsRefreshed', () => {
        if (insightDebounce) clearTimeout(insightDebounce);
        insightDebounce = setTimeout(() => {
          void (this as unknown as { generateLearningInsights: () => Promise<unknown> })
            .generateLearningInsights();
        }, 300);
      });
    }
  };
}

export const adaptiveLearningStore = createAdaptiveLearningStore();

// Derived getters for easier access
export const getSystemStats = () => adaptiveLearningStore.systemStats;
export const getRulePerformances = () => adaptiveLearningStore.rulePerformances;
export const getLearningEvents = () => adaptiveLearningStore.learningEvents;
export const getLearningRecommendations = () => adaptiveLearningStore.recommendations;
export const getLearningInsights = () => adaptiveLearningStore.insights;
export const getCriticalRecommendations = () => adaptiveLearningStore.criticalRecommendations;
export const getHighPerformanceRules = () => adaptiveLearningStore.highPerformanceRules;
export const getUnderperformingRules = () => adaptiveLearningStore.underperformingRules;
export const getSystemHealthScore = () => adaptiveLearningStore.systemHealthScore;
export const getAdaptiveLearningLoading = () => adaptiveLearningStore.loading;
export const getAdaptiveLearningError = () => adaptiveLearningStore.error;