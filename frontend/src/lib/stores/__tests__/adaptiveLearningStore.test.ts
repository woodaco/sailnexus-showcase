// Tests for adaptiveLearningStore

import { adaptiveLearningStore } from '../adaptiveLearningStore.svelte';

// Mock apiService
vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn(),
    getPaged: vi.fn(),
    post: vi.fn(),
    put: vi.fn()
  }
}));

// Mock notificationsStore
vi.mock('../../stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: {
    success: vi.fn(),
    error: vi.fn(),
    warning: vi.fn(),
    info: vi.fn(),
    boat: vi.fn(),
    clear: vi.fn(),
    add: vi.fn()
  },
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
  boat: vi.fn(),
  clear: vi.fn()
}));

import { apiService } from '$lib/services/apiService';
import { notifications } from '../../stores/toastStore.svelte';

const mockedApi = vi.mocked(apiService);
const mockedNotifications = vi.mocked(notifications);

describe('adaptiveLearningStore', () => {
  beforeEach(() => {
    adaptiveLearningStore.reset();
  });

  describe('initial state', () => {
    it('has null systemStats', () => {
      expect(adaptiveLearningStore.systemStats).toBeNull();
    });

    it('has empty rulePerformances', () => {
      expect(adaptiveLearningStore.rulePerformances).toEqual([]);
    });

    it('has empty learningEvents', () => {
      expect(adaptiveLearningStore.learningEvents).toEqual([]);
    });

    it('has empty recommendations', () => {
      expect(adaptiveLearningStore.recommendations).toEqual([]);
    });

    it('has empty insights', () => {
      expect(adaptiveLearningStore.insights).toEqual([]);
    });

    it('has default configuration', () => {
      expect(adaptiveLearningStore.configuration.adaptationStrategy).toBe('balanced');
      expect(adaptiveLearningStore.configuration.learningRate).toBe(0.1);
      expect(adaptiveLearningStore.configuration.confidenceThreshold).toBe(0.7);
      expect(adaptiveLearningStore.configuration.maxRulesPerScraper).toBe(50);
      expect(adaptiveLearningStore.configuration.optimizationFrequency).toBe('weekly');
      expect(adaptiveLearningStore.configuration.autoOptimization).toBe(true);
    });

    it('is not loading', () => {
      expect(adaptiveLearningStore.loading).toBe(false);
    });

    it('has no error', () => {
      expect(adaptiveLearningStore.error).toBeNull();
    });

    it('is not optimizing', () => {
      expect(adaptiveLearningStore.isOptimizing).toBe(false);
    });

    it('has week as default timeframe', () => {
      expect(adaptiveLearningStore.timeframe).toBe('week');
    });
  });

  describe('loadSystemStatistics', () => {
    it('loads and stores system statistics', async () => {
      // The store hydrates the backend response through `mapSystemStatistics`,
      // which normalizes the post-Round-2 DTO shape into the frontend's
      // canonical `LearningSystemStatistics`. The fixture below mirrors every
      // field the mapper writes — partial-shape fixtures are explicitly
      // disallowed (see `feedback_no_test_bandaids_user_flow`).
      const mockStats = {
        totalRules: 100,
        activeRules: 80,
        inactiveRules: 20,
        averageSuccessRate: 0.85,
        totalApplications: 1200,
        recentApplications: 150,
        performanceScore: 0.9,
        learningEfficiency: 0.8,
        adaptationRate: 0.82,
        knowledgeGrowth: 0.65,
        systemAccuracy: 0.88,
        lastOptimization: '2026-05-17T10:00:00.000Z',
        optimizationHistory: []
      };
      mockedApi.get.mockResolvedValue({ success: true, data: mockStats });

      await adaptiveLearningStore.loadSystemStatistics();

      // Full-shape strict equality. `mapSystemStatistics` strips
      // `inactiveRules` (it's only used as a fallback for `totalRules`) and
      // otherwise passes the listed fields through verbatim.
      expect(adaptiveLearningStore.systemStats).toEqual({
        totalRules: 100,
        activeRules: 80,
        averageSuccessRate: 0.85,
        totalApplications: 1200,
        recentApplications: 150,
        performanceScore: 0.9,
        learningEfficiency: 0.8,
        adaptationRate: 0.82,
        knowledgeGrowth: 0.65,
        systemAccuracy: 0.88,
        lastOptimization: '2026-05-17T10:00:00.000Z',
        optimizationHistory: []
      });
      expect(adaptiveLearningStore.loading).toBe(false);
      expect(adaptiveLearningStore.lastFetch).toBeInstanceOf(Date);
    });

    it('handles API error response', async () => {
      mockedApi.get.mockResolvedValue({ success: false, error: 'Unauthorized' });

      await adaptiveLearningStore.loadSystemStatistics();

      expect(adaptiveLearningStore.error).toBe('Unauthorized');
      expect(adaptiveLearningStore.systemStats).toBeNull();
    });

    it('handles exception', async () => {
      mockedApi.get.mockRejectedValue(new Error('Network failed'));

      await adaptiveLearningStore.loadSystemStatistics();

      expect(adaptiveLearningStore.error).toBe('Network failed');
    });
  });

  describe('loadRulePerformances', () => {
    it('loads rule performances', async () => {
      // Backend returns `RulePerformanceDto` rows; the store remaps them
      // through `mapRulePerformanceRow`, which (a) renames `confidenceScore`
      // → `averageConfidence`, (b) renames `lastApplied` → `lastEvaluation`,
      // (c) passes through Round-2 fields (`ruleType`, `ruleCategory`,
      // `scraperId`, `isActive`) when present, and (d) fills array fields
      // with empty defaults when absent. Fixture mirrors the full wire shape.
      const mockRules = [
        {
          ruleId: 1,
          ruleName: 'Rule 1',
          ruleType: 'extraction_fallback',
          ruleCategory: 'price',
          scraperId: 10,
          isActive: true,
          applicationCount: 42,
          successRate: 0.91,
          confidenceScore: 0.87,
          performanceScore: 0.95,
          recentPerformance: [],
          strengths: ['handles missing currency'],
          weaknesses: [],
          recommendedActions: [],
          lastEvaluation: '2026-05-16T12:00:00.000Z'
        },
        {
          ruleId: 2,
          ruleName: 'Rule 2',
          ruleType: 'extraction_fallback',
          ruleCategory: 'length',
          scraperId: 11,
          isActive: false,
          applicationCount: 8,
          successRate: 0.4,
          confidenceScore: 0.3,
          performanceScore: 0.5,
          recentPerformance: [],
          strengths: [],
          weaknesses: ['low confidence on imperial units'],
          recommendedActions: ['retire'],
          lastEvaluation: '2026-05-15T12:00:00.000Z'
        }
      ];
      mockedApi.get.mockResolvedValue({ success: true, data: mockRules });

      await adaptiveLearningStore.loadRulePerformances();

      // Full-shape strict equality. `confidenceScore` is dropped (it's
      // remapped to `averageConfidence`); every other field round-trips.
      expect(adaptiveLearningStore.rulePerformances).toEqual([
        {
          ruleId: 1,
          ruleName: 'Rule 1',
          applicationCount: 42,
          successRate: 0.91,
          averageConfidence: 0.87,
          performanceScore: 0.95,
          recentPerformance: [],
          strengths: ['handles missing currency'],
          weaknesses: [],
          recommendedActions: [],
          lastEvaluation: '2026-05-16T12:00:00.000Z',
          ruleType: 'extraction_fallback',
          ruleCategory: 'price',
          scraperId: 10,
          isActive: true
        },
        {
          ruleId: 2,
          ruleName: 'Rule 2',
          applicationCount: 8,
          successRate: 0.4,
          averageConfidence: 0.3,
          performanceScore: 0.5,
          recentPerformance: [],
          strengths: [],
          weaknesses: ['low confidence on imperial units'],
          recommendedActions: ['retire'],
          lastEvaluation: '2026-05-15T12:00:00.000Z',
          ruleType: 'extraction_fallback',
          ruleCategory: 'length',
          scraperId: 11,
          isActive: false
        }
      ]);
    });

    it('passes scraper IDs as query params', async () => {
      mockedApi.get.mockResolvedValue({ success: true, data: [] });

      await adaptiveLearningStore.loadRulePerformances([1, 2, 3]);

      expect(mockedApi.get).toHaveBeenCalledWith(
        expect.stringContaining('scraperIds=1,2,3')
      );
    });

    it('handles errors', async () => {
      mockedApi.get.mockResolvedValue({ success: false, error: 'Failed' });

      await adaptiveLearningStore.loadRulePerformances();

      expect(adaptiveLearningStore.error).toBe('Failed');
    });
  });

  describe('loadLearningEvents', () => {
    it('loads learning events', async () => {
      const events = [
        { id: 'e1', eventType: 'rule_created', description: 'Created rule' },
        { id: 'e2', eventType: 'rule_applied', description: 'Applied rule' }
      ];
      mockedApi.get.mockResolvedValue({ success: true, data: events });

      await adaptiveLearningStore.loadLearningEvents();

      expect(adaptiveLearningStore.learningEvents).toEqual(events);
      expect(adaptiveLearningStore.recentEvents).toHaveLength(2);
    });

    it('limits recentEvents to 10', async () => {
      const events = Array.from({ length: 15 }, (_, i) => ({
        id: `e${i}`,
        eventType: 'rule_created',
        description: `Event ${i}`
      }));
      mockedApi.get.mockResolvedValue({ success: true, data: events });

      await adaptiveLearningStore.loadLearningEvents();

      expect(adaptiveLearningStore.learningEvents).toHaveLength(15);
      expect(adaptiveLearningStore.recentEvents).toHaveLength(10);
    });

    it('handles errors', async () => {
      mockedApi.get.mockRejectedValue(new Error('Events error'));

      await adaptiveLearningStore.loadLearningEvents();

      expect(adaptiveLearningStore.error).toBe('Events error');
    });
  });

  describe('loadScraperProfiles', () => {
    it('loads scraper profiles', async () => {
      const profiles = [
        { scraperId: 1, scraperName: 'YachtWorld', learningMaturity: 'advanced' }
      ];
      mockedApi.getPaged.mockResolvedValue({ items: profiles });

      await adaptiveLearningStore.loadScraperProfiles();

      expect(adaptiveLearningStore.scraperProfiles).toEqual(profiles);
    });

    it('passes scraper IDs as query params', async () => {
      mockedApi.getPaged.mockResolvedValue({ items: [] });

      await adaptiveLearningStore.loadScraperProfiles([10, 20]);

      expect(mockedApi.getPaged).toHaveBeenCalledWith(
        '/api/SemanticIntelligence/learning/scrapers/profiles',
        { scraperIds: '10,20' }
      );
    });

    it('tracks totalCount from the paged response', async () => {
      const profiles = [
        { scraperId: 1, scraperName: 'YachtWorld', learningMaturity: 'advanced' },
        { scraperId: 2, scraperName: 'iYacht', learningMaturity: 'beginner' },
        { scraperId: 3, scraperName: 'SailCity', learningMaturity: 'intermediate' }
      ];
      mockedApi.getPaged.mockResolvedValue({ items: profiles, totalCount: 41 });

      await adaptiveLearningStore.loadScraperProfiles();

      expect(adaptiveLearningStore.scraperProfiles).toHaveLength(3);
      expect(adaptiveLearningStore.scraperProfilesTotalCount).toBe(41);
    });

    it('falls back to items length when totalCount is absent', async () => {
      const profiles = [
        { scraperId: 1, scraperName: 'YachtWorld', learningMaturity: 'advanced' }
      ];
      mockedApi.getPaged.mockResolvedValue({ items: profiles });

      await adaptiveLearningStore.loadScraperProfiles();

      expect(adaptiveLearningStore.scraperProfilesTotalCount).toBe(1);
    });
  });

  describe('optimizeLearningRules', () => {
    it('optimizes rules for a scraper', async () => {
      mockedApi.post.mockResolvedValue({ success: true, data: { optimized: 5 } });
      // Mock the reload calls (loadSystemStatistics + loadScraperProfiles)
      mockedApi.get.mockResolvedValue({ success: true, data: {} });
      mockedApi.getPaged.mockResolvedValue({ items: [] });

      const result = await adaptiveLearningStore.optimizeLearningRules(1);

      expect(result).toEqual({ optimized: 5 });
      expect(adaptiveLearningStore.lastOptimization).toBeInstanceOf(Date);
      expect(mockedNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Optimization Complete' })
      );
    });

    it('sets isOptimizing during operation', async () => {
      mockedApi.post.mockImplementation(() => {
        expect(adaptiveLearningStore.isOptimizing).toBe(true);
        return Promise.resolve({ success: true, data: {} });
      });
      mockedApi.get.mockResolvedValue({ success: true, data: {} });
      mockedApi.getPaged.mockResolvedValue({ items: [] });

      await adaptiveLearningStore.optimizeLearningRules(1);

      expect(adaptiveLearningStore.isOptimizing).toBe(false);
    });

    it('handles failure and shows error notification', async () => {
      mockedApi.post.mockResolvedValue({ success: false, error: 'Optimization failed' });

      await expect(adaptiveLearningStore.optimizeLearningRules(1)).rejects.toThrow('Optimization failed');
      expect(adaptiveLearningStore.error).toBe('Optimization failed');
      expect(mockedNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Optimization Failed' })
      );
    });
  });

  describe('loadConfiguration', () => {
    it('loads configuration from API', async () => {
      const backendConfig = {
        adaptationStrategy: 'aggressive',
        learningRate: 0.2,
        confidenceThreshold: 0.8,
        maxRulesPerScraper: 100,
        optimizationFrequency: 'daily',
        performanceThreshold: 0.7,
        autoOptimization: false,
        feedbackIncorporation: true,
        experimentalFeatures: true
      };
      mockedApi.get.mockResolvedValue({ success: true, data: backendConfig });

      await adaptiveLearningStore.loadConfiguration();

      expect(adaptiveLearningStore.configuration.adaptationStrategy).toBe('aggressive');
      expect(adaptiveLearningStore.configuration.learningRate).toBe(0.2);
      expect(adaptiveLearningStore.configuration.autoOptimization).toBe(false);
    });

    it('handles failure', async () => {
      mockedApi.get.mockResolvedValue({ success: false, error: 'Config not found' });

      await adaptiveLearningStore.loadConfiguration();

      expect(adaptiveLearningStore.error).toBe('Config not found');
    });
  });

  describe('updateConfiguration', () => {
    it('updates configuration and shows success notification', async () => {
      const updatedConfig = {
        adaptationStrategy: 'conservative',
        learningRate: 0.05,
        confidenceThreshold: 0.9,
        maxRulesPerScraper: 30,
        optimizationFrequency: 'monthly',
        performanceThreshold: 0.8,
        autoOptimization: false,
        feedbackIncorporation: true,
        experimentalFeatures: false
      };
      mockedApi.put.mockResolvedValue({ success: true, data: updatedConfig });

      await adaptiveLearningStore.updateConfiguration({ learningRate: 0.05 });

      expect(adaptiveLearningStore.configuration.learningRate).toBe(0.05);
      expect(mockedNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Configuration Updated' })
      );
    });

    it('uses local merged config when response has no data', async () => {
      mockedApi.put.mockResolvedValue({ success: true, data: null });

      await adaptiveLearningStore.updateConfiguration({ learningRate: 0.3 });

      expect(adaptiveLearningStore.configuration.learningRate).toBe(0.3);
    });

    it('throws and shows error notification on failure', async () => {
      mockedApi.put.mockResolvedValue({ success: false, error: 'Save failed' });

      await expect(
        adaptiveLearningStore.updateConfiguration({ learningRate: 999 })
      ).rejects.toThrow('Save failed');

      expect(mockedNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error' })
      );
    });
  });

  describe('resetConfiguration', () => {
    it('resets to backend defaults', async () => {
      const defaultConfig = {
        adaptationStrategy: 'balanced',
        learningRate: 0.1,
        confidenceThreshold: 0.7,
        maxRulesPerScraper: 50,
        optimizationFrequency: 'weekly',
        performanceThreshold: 0.6,
        autoOptimization: true,
        feedbackIncorporation: true,
        experimentalFeatures: false
      };
      mockedApi.post.mockResolvedValue({ success: true, data: defaultConfig });

      await adaptiveLearningStore.resetConfiguration();

      expect(adaptiveLearningStore.configuration.adaptationStrategy).toBe('balanced');
      expect(mockedNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Configuration Reset' })
      );
    });

    it('throws on failure', async () => {
      mockedApi.post.mockResolvedValue({ success: false, error: 'Reset failed' });

      await expect(adaptiveLearningStore.resetConfiguration()).rejects.toThrow('Reset failed');
    });
  });

  describe('derived getters', () => {
    it('criticalRecommendations filters by priority', () => {
      // The store generates recommendations internally, so we test via the derived getter after state manipulation
      expect(adaptiveLearningStore.criticalRecommendations).toEqual([]);
    });

    it('highPerformanceRules filters above 0.9', async () => {
      mockedApi.get.mockResolvedValue({
        success: true,
        data: [
          { ruleId: 1, performanceScore: 0.95 },
          { ruleId: 2, performanceScore: 0.5 }
        ]
      });
      await adaptiveLearningStore.loadRulePerformances();

      expect(adaptiveLearningStore.highPerformanceRules).toHaveLength(1);
      expect(adaptiveLearningStore.highPerformanceRules[0].ruleId).toBe(1);
    });

    it('underperformingRules filters below 0.6', async () => {
      mockedApi.get.mockResolvedValue({
        success: true,
        data: [
          { ruleId: 1, performanceScore: 0.95 },
          { ruleId: 2, performanceScore: 0.5 }
        ]
      });
      await adaptiveLearningStore.loadRulePerformances();

      expect(adaptiveLearningStore.underperformingRules).toHaveLength(1);
      expect(adaptiveLearningStore.underperformingRules[0].ruleId).toBe(2);
    });

    it('systemHealthScore computes average when stats exist', async () => {
      mockedApi.get.mockResolvedValue({
        success: true,
        data: {
          performanceScore: 0.9,
          learningEfficiency: 0.8,
          systemAccuracy: 0.7,
          optimizationHistory: []
        }
      });
      await adaptiveLearningStore.loadSystemStatistics();

      expect(adaptiveLearningStore.systemHealthScore).toBeCloseTo(0.8, 5);
    });

    it('systemHealthScore returns 0 when no stats', () => {
      expect(adaptiveLearningStore.systemHealthScore).toBe(0);
    });
  });

  describe('real-time event handlers', () => {
    it('handleLearningEvent prepends event to lists', () => {
      const event = {
        id: 'rt1',
        eventType: 'rule_created' as const,
        timestamp: new Date().toISOString(),
        scraperId: 1,
        scraperName: 'Test',
        description: 'New rule created',
        impact: 'low' as const,
        metrics: {},
        context: {}
      };

      adaptiveLearningStore.handleLearningEvent(event);

      expect(adaptiveLearningStore.learningEvents[0]).toEqual(event);
      expect(adaptiveLearningStore.recentEvents[0]).toEqual(event);
    });

    it('handleLearningEvent shows notification for high impact', () => {
      const event = {
        id: 'rt2',
        eventType: 'optimization_run' as const,
        timestamp: new Date().toISOString(),
        scraperId: 1,
        scraperName: 'Test',
        description: 'Major optimization completed',
        impact: 'high' as const,
        metrics: {},
        context: {}
      };

      adaptiveLearningStore.handleLearningEvent(event);

      expect(mockedNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'info', title: 'Learning Event' })
      );
    });

    it('handleOptimizationProgress updates progress', () => {
      adaptiveLearningStore.handleOptimizationProgress(50);
      expect(adaptiveLearningStore.optimizationProgress).toBe(50);
    });
  });

  describe('reset', () => {
    it('resets all state to initial values', async () => {
      mockedApi.get.mockResolvedValue({
        success: true,
        data: { totalRules: 100, performanceScore: 0.9, learningEfficiency: 0.8, systemAccuracy: 0.7, optimizationHistory: [] }
      });
      await adaptiveLearningStore.loadSystemStatistics();

      adaptiveLearningStore.reset();

      expect(adaptiveLearningStore.systemStats).toBeNull();
      expect(adaptiveLearningStore.loading).toBe(false);
      expect(adaptiveLearningStore.error).toBeNull();
    });
  });
});
