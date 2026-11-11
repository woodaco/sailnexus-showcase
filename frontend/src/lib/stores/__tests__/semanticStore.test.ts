import { vi } from 'vitest';

// Mock apiService before importing the store
const mockApiService = {
  getTopClusters: vi.fn(),
  getRecentAnalyses: vi.fn(),
  getMarketSegments: vi.fn(),
  getMarketForecast: vi.fn(),
  getPersonalizedRecommendations: vi.fn(),
  trackRecommendationInteraction: vi.fn(),
  getLearningStatistics: vi.fn(),
  getLearningConfiguration: vi.fn(),
  getScraperLearningProfiles: vi.fn(),
  getSemanticSystemHealth: vi.fn(),
  getSemanticPerformanceMetrics: vi.fn(),
  getSemanticDashboard: vi.fn(),
  get: vi.fn(),
  put: vi.fn(),
  post: vi.fn(),
};

vi.mock('$lib/services/apiService', () => ({
  apiService: mockApiService,
}));

const mockNotifications = {
  add: vi.fn(),
};

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: mockNotifications.add, remove: vi.fn(), clear: vi.fn(), all: [] },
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

// Import after mocks are set up
const { semanticStore } = await import('../semanticStore.svelte');

describe('semanticStore', () => {
  afterEach(() => {
    semanticStore.reset();
    vi.clearAllMocks();
  });

  // Initial State

  describe('initial state', () => {
    it('has empty clusters array', () => {
      expect(semanticStore.clusters).toEqual([]);
    });

    it('has null selectedCluster', () => {
      expect(semanticStore.selectedCluster).toBeNull();
    });

    it('has empty marketSegments', () => {
      expect(semanticStore.marketSegments).toEqual([]);
    });

    it('has empty recommendations', () => {
      expect(semanticStore.recommendations).toEqual([]);
    });

    it('has null error', () => {
      expect(semanticStore.error).toBeNull();
    });

    it('has all loading flags set to false', () => {
      expect(semanticStore.loading.clusters).toBe(false);
      expect(semanticStore.loading.marketSegments).toBe(false);
      expect(semanticStore.loading.recommendations).toBe(false);
      expect(semanticStore.loading.learningStats).toBe(false);
      expect(semanticStore.loading.systemHealth).toBe(false);
      expect(semanticStore.loading.dashboard).toBe(false);
      expect(semanticStore.loading.configuration).toBe(false);
      expect(semanticStore.loading.diagnostics).toBe(false);
    });

    it('has isLoading as false when no loading flags are set', () => {
      expect(semanticStore.isLoading).toBe(false);
    });

    it('has null lastFetch', () => {
      expect(semanticStore.lastFetch).toBeNull();
    });
  });

  // loadClusters

  describe('loadClusters', () => {
    const mockClusters = [
      { id: 1, clusterId: 'c-1', label: 'Cruisers', size: 10, coherenceScore: 0.85, keyThemes: ['cruising'], createdAt: '2025-01-01', representativeItems: [], centroidFeatures: {} },
      { id: 2, clusterId: 'c-2', label: 'Racers', size: 5, coherenceScore: 0.90, keyThemes: ['racing'], createdAt: '2025-01-02', representativeItems: [], centroidFeatures: {} },
    ];

    it('populates clusters on success', async () => {
      mockApiService.getTopClusters.mockResolvedValue({ success: true, data: { items: mockClusters, totalCount: mockClusters.length } });

      await semanticStore.loadClusters();

      expect(semanticStore.clusters).toEqual(mockClusters);
      expect(semanticStore.error).toBeNull();
      expect(semanticStore.loading.clusters).toBe(false);
    });

    it('passes limit parameter to API', async () => {
      mockApiService.getTopClusters.mockResolvedValue({ success: true, data: [] });

      await semanticStore.loadClusters(25);

      expect(mockApiService.getTopClusters).toHaveBeenCalledWith(25);
    });

    it('uses default limit of 10', async () => {
      mockApiService.getTopClusters.mockResolvedValue({ success: true, data: [] });

      await semanticStore.loadClusters();

      expect(mockApiService.getTopClusters).toHaveBeenCalledWith(10);
    });

    it('sets lastFetch on success', async () => {
      mockApiService.getTopClusters.mockResolvedValue({ success: true, data: { items: mockClusters, totalCount: mockClusters.length } });

      await semanticStore.loadClusters();

      expect(semanticStore.lastFetch).toBeInstanceOf(Date);
    });

    it('sets error when API returns failure', async () => {
      mockApiService.getTopClusters.mockResolvedValue({ success: false, error: 'Server error' });

      await semanticStore.loadClusters();

      expect(semanticStore.error).toBe('Server error');
      expect(semanticStore.clusters).toEqual([]);
    });

    it('sets error when API throws', async () => {
      mockApiService.getTopClusters.mockRejectedValue(new Error('Network failure'));

      await semanticStore.loadClusters();

      expect(semanticStore.error).toBe('Network failure');
      expect(semanticStore.loading.clusters).toBe(false);
    });

    it('uses fallback message when API returns empty error', async () => {
      mockApiService.getTopClusters.mockResolvedValue({ success: false });

      await semanticStore.loadClusters();

      expect(semanticStore.error).toBe('Failed to load clusters');
    });
  });

  // selectCluster

  describe('selectCluster', () => {
    it('sets selectedCluster to given cluster', () => {
      const cluster = { id: 1, clusterId: 'c-1', label: 'Test', size: 5, coherenceScore: 0.8, keyThemes: [], createdAt: '2025-01-01', representativeItems: [], centroidFeatures: {} } as any;

      semanticStore.selectCluster(cluster);

      expect(semanticStore.selectedCluster).toStrictEqual(cluster);
    });

    it('sets selectedCluster to null', () => {
      const cluster = { id: 1 } as any;
      semanticStore.selectCluster(cluster);

      semanticStore.selectCluster(null);

      expect(semanticStore.selectedCluster).toBeNull();
    });
  });

  // loadMarketSegments

  describe('loadMarketSegments', () => {
    const mockSegments = [
      { id: 1, segmentName: 'Budget', segmentType: 'price' },
      { id: 2, segmentName: 'Premium', segmentType: 'price' },
    ];

    it('populates marketSegments on success', async () => {
      mockApiService.getMarketSegments.mockResolvedValue({ success: true, data: { items: mockSegments, totalCount: mockSegments.length } });

      await semanticStore.loadMarketSegments();

      expect(semanticStore.marketSegments).toEqual(mockSegments);
    });

    it('passes segmentType and limit to API', async () => {
      mockApiService.getMarketSegments.mockResolvedValue({ success: true, data: [] });

      await semanticStore.loadMarketSegments('price', 20);

      expect(mockApiService.getMarketSegments).toHaveBeenCalledWith('price', 20);
    });

    it('sets error on failure', async () => {
      mockApiService.getMarketSegments.mockResolvedValue({ success: false, error: 'Segment error' });

      await semanticStore.loadMarketSegments();

      expect(semanticStore.error).toBe('Segment error');
    });

    it('resets loading flag after completion', async () => {
      mockApiService.getMarketSegments.mockResolvedValue({ success: true, data: [] });

      await semanticStore.loadMarketSegments();

      expect(semanticStore.loading.marketSegments).toBe(false);
    });
  });

  // loadMarketForecast

  describe('loadMarketForecast', () => {
    const mockForecasts = [
      { id: 1, forecastDate: '2025-06-01', predictedPrice: 50000 },
    ];

    it('populates marketForecasts on success', async () => {
      mockApiService.getMarketForecast.mockResolvedValue({ success: true, data: { items: mockForecasts, totalCount: mockForecasts.length } });

      await semanticStore.loadMarketForecast('cruiser');

      expect(semanticStore.marketForecasts).toEqual(mockForecasts);
    });

    it('passes category and days to API', async () => {
      mockApiService.getMarketForecast.mockResolvedValue({ success: true, data: [] });

      await semanticStore.loadMarketForecast('racer', 60);

      expect(mockApiService.getMarketForecast).toHaveBeenCalledWith('racer', 60);
    });

    it('uses default 30 days', async () => {
      mockApiService.getMarketForecast.mockResolvedValue({ success: true, data: [] });

      await semanticStore.loadMarketForecast('cruiser');

      expect(mockApiService.getMarketForecast).toHaveBeenCalledWith('cruiser', 30);
    });

    it('handles error from API', async () => {
      mockApiService.getMarketForecast.mockRejectedValue(new Error('Forecast API down'));

      await semanticStore.loadMarketForecast('cruiser');

      expect(semanticStore.error).toBe('Forecast API down');
      expect(semanticStore.loading.marketSegments).toBe(false);
    });
  });

  // loadRecommendations

  describe('loadRecommendations', () => {
    const mockRecs = [
      { id: 1, boatListingId: 100, score: 0.95, reason: 'Great match' },
      { id: 2, boatListingId: 200, score: 0.80, reason: 'Good value' },
    ];

    it('populates recommendations on success', async () => {
      mockApiService.getPersonalizedRecommendations.mockResolvedValue({ success: true, data: { items: mockRecs, totalCount: mockRecs.length } });

      await semanticStore.loadRecommendations();

      expect(semanticStore.recommendations).toEqual(mockRecs);
    });

    it('passes maxRecommendations to API', async () => {
      mockApiService.getPersonalizedRecommendations.mockResolvedValue({ success: true, data: [] });

      await semanticStore.loadRecommendations(5);

      expect(mockApiService.getPersonalizedRecommendations).toHaveBeenCalledWith(5);
    });

    it('defaults to 10 max recommendations', async () => {
      mockApiService.getPersonalizedRecommendations.mockResolvedValue({ success: true, data: [] });

      await semanticStore.loadRecommendations();

      expect(mockApiService.getPersonalizedRecommendations).toHaveBeenCalledWith(10);
    });

    it('sets error on failure', async () => {
      mockApiService.getPersonalizedRecommendations.mockResolvedValue({ success: false, error: 'Auth required' });

      await semanticStore.loadRecommendations();

      expect(semanticStore.error).toBe('Auth required');
    });
  });

  // trackInteraction

  describe('trackInteraction', () => {
    it('returns true on success', async () => {
      mockApiService.trackRecommendationInteraction.mockResolvedValue({ success: true });

      const result = await semanticStore.trackInteraction(1, 'click');

      expect(result).toBe(true);
    });

    it('adds to rejectedItemIds on negative feedback', async () => {
      mockApiService.trackRecommendationInteraction.mockResolvedValue({ success: true });

      await semanticStore.trackInteraction(42, 'dislike');

      expect(semanticStore.rejectedItemIds.has(42)).toBe(true);
    });

    it('removes item from recommendations on negative feedback', async () => {
      // First populate recommendations
      const mockRecs = [
        { id: 10, boatListingId: 100 },
        { id: 20, boatListingId: 200 },
      ];
      mockApiService.getPersonalizedRecommendations.mockResolvedValue({ success: true, data: { items: mockRecs, totalCount: mockRecs.length } });
      await semanticStore.loadRecommendations();

      mockApiService.trackRecommendationInteraction.mockResolvedValue({ success: true });

      await semanticStore.trackInteraction(10, 'not_interested');

      expect(semanticStore.recommendations.find(r => r.id === 10)).toBeUndefined();
      expect(semanticStore.recommendations).toHaveLength(1);
    });

    it('shows success notification for positive feedback', async () => {
      mockApiService.trackRecommendationInteraction.mockResolvedValue({ success: true });

      await semanticStore.trackInteraction(1, 'like');

      expect(mockNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Thanks for the feedback!' })
      );
    });

    it('returns false and shows error notification on failure', async () => {
      mockApiService.trackRecommendationInteraction.mockRejectedValue(new Error('API error'));

      const result = await semanticStore.trackInteraction(1, 'click');

      expect(result).toBe(false);
      expect(mockNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Feedback Error' })
      );
    });
  });

  // isItemRejected

  describe('isItemRejected', () => {
    it('returns false for non-rejected item', () => {
      expect(semanticStore.isItemRejected(999)).toBe(false);
    });

    it('returns true for rejected item', async () => {
      mockApiService.trackRecommendationInteraction.mockResolvedValue({ success: true });
      await semanticStore.trackInteraction(42, 'dislike');

      expect(semanticStore.isItemRejected(42)).toBe(true);
    });
  });

  // Adaptive Learning

  describe('loadLearningStats', () => {
    it('populates learningStats on success', async () => {
      const mockStats = { totalLearningEvents: 100, activeSessions: 5 };
      mockApiService.getLearningStatistics.mockResolvedValue({ success: true, data: mockStats });

      await semanticStore.loadLearningStats();

      expect(semanticStore.learningStats).toEqual(mockStats);
    });

    it('passes date parameters', async () => {
      mockApiService.getLearningStatistics.mockResolvedValue({ success: true, data: {} });

      await semanticStore.loadLearningStats('2025-01-01', '2025-12-31');

      expect(mockApiService.getLearningStatistics).toHaveBeenCalledWith('2025-01-01', '2025-12-31');
    });

    it('sets error on failure', async () => {
      mockApiService.getLearningStatistics.mockResolvedValue({ success: false, error: 'Stats unavailable' });

      await semanticStore.loadLearningStats();

      expect(semanticStore.error).toBe('Stats unavailable');
    });
  });

  describe('loadLearningConfig', () => {
    it('populates learningConfig on success', async () => {
      const mockConfig = { learningRate: 0.01, batchSize: 32 };
      mockApiService.getLearningConfiguration.mockResolvedValue({ success: true, data: mockConfig });

      await semanticStore.loadLearningConfig();

      expect(semanticStore.learningConfig).toEqual(mockConfig);
    });

    it('sets error when API fails', async () => {
      mockApiService.getLearningConfiguration.mockRejectedValue(new Error('Config load error'));

      await semanticStore.loadLearningConfig();

      expect(semanticStore.error).toBe('Config load error');
      expect(semanticStore.loading.learningStats).toBe(false);
    });
  });

  describe('loadScraperProfiles', () => {
    it('populates scraperProfiles on success', async () => {
      const profiles = [{ id: 1, scraperId: 10, profileName: 'test' }];
      mockApiService.getScraperLearningProfiles.mockResolvedValue({ success: true, data: { items: profiles, totalCount: profiles.length } });

      await semanticStore.loadScraperProfiles();

      expect(semanticStore.scraperProfiles).toEqual(profiles);
    });

    it('passes scraperId parameter', async () => {
      mockApiService.getScraperLearningProfiles.mockResolvedValue({ success: true, data: [] });

      await semanticStore.loadScraperProfiles(5);

      expect(mockApiService.getScraperLearningProfiles).toHaveBeenCalledWith(5);
    });
  });

  // System Health

  describe('loadSystemHealth', () => {
    it('populates systemHealth on success', async () => {
      const mockHealth = { status: 'healthy', uptime: 99.9 };
      mockApiService.getSemanticSystemHealth.mockResolvedValue({ success: true, data: mockHealth });

      await semanticStore.loadSystemHealth();

      expect(semanticStore.systemHealth).toEqual(mockHealth);
      expect(semanticStore.loading.systemHealth).toBe(false);
    });

    it('sets error on failure', async () => {
      mockApiService.getSemanticSystemHealth.mockResolvedValue({ success: false, error: 'Health check failed' });

      await semanticStore.loadSystemHealth();

      expect(semanticStore.error).toBe('Health check failed');
    });

    it('sets lastFetch on success', async () => {
      mockApiService.getSemanticSystemHealth.mockResolvedValue({ success: true, data: {} });

      await semanticStore.loadSystemHealth();

      expect(semanticStore.lastFetch).toBeInstanceOf(Date);
    });
  });

  describe('loadPerformanceMetrics', () => {
    it('populates performanceMetrics on success', async () => {
      const metrics = { totalAnalyses: 500, avgResponseTime: 120 };
      mockApiService.getSemanticPerformanceMetrics.mockResolvedValue({ success: true, data: metrics });

      await semanticStore.loadPerformanceMetrics();

      expect(semanticStore.performanceMetrics).toEqual(metrics);
    });

    it('passes date parameters', async () => {
      mockApiService.getSemanticPerformanceMetrics.mockResolvedValue({ success: true, data: {} });

      await semanticStore.loadPerformanceMetrics('2025-01-01', '2025-06-01');

      expect(mockApiService.getSemanticPerformanceMetrics).toHaveBeenCalledWith('2025-01-01', '2025-06-01');
    });
  });

  // Dashboard

  describe('loadDashboard', () => {
    const mockDashboard = {
      generatedAt: '2025-01-01',
      systemOverview: { isAvailable: true },
      topClusters: [{ id: 1, label: 'Cruisers' }],
      recentAnalyses: [{ id: 10 }],
      topMarketSegments: [{ id: 5 }],
      learningStatistics: { totalEvents: 50 },
      performanceMetrics: { avgTime: 100 },
    };

    it('populates dashboard and related state on success', async () => {
      mockApiService.getSemanticDashboard.mockResolvedValue({ success: true, data: mockDashboard });

      await semanticStore.loadDashboard();

      expect(semanticStore.dashboard).toEqual(mockDashboard);
      expect(semanticStore.clusters).toEqual(mockDashboard.topClusters);
      expect(semanticStore.recentAnalyses).toEqual(mockDashboard.recentAnalyses);
      expect(semanticStore.marketSegments).toEqual(mockDashboard.topMarketSegments);
      expect(semanticStore.learningStats).toEqual(mockDashboard.learningStatistics);
      expect(semanticStore.performanceMetrics).toEqual(mockDashboard.performanceMetrics);
    });

    it('passes options to API with defaults', async () => {
      mockApiService.getSemanticDashboard.mockResolvedValue({ success: true, data: { generatedAt: '', systemOverview: {} } });

      await semanticStore.loadDashboard({ fromDate: '2025-01-01' });

      expect(mockApiService.getSemanticDashboard).toHaveBeenCalledWith({
        fromDate: '2025-01-01',
        toDate: undefined,
        includeDetailedMetrics: true,
        includeRecentAnalyses: true,
        includeMarketInsights: true,
        includeLearningStatistics: true,
        maxRecentItems: 10,
      });
    });

    it('sets error on failure', async () => {
      mockApiService.getSemanticDashboard.mockResolvedValue({ success: false, error: 'Dashboard error' });

      await semanticStore.loadDashboard();

      expect(semanticStore.error).toBe('Dashboard error');
      expect(semanticStore.loading.dashboard).toBe(false);
    });

    it('handles dashboard without optional fields', async () => {
      const minimalDashboard = { generatedAt: '2025-01-01', systemOverview: { isAvailable: true } };
      mockApiService.getSemanticDashboard.mockResolvedValue({ success: true, data: minimalDashboard });

      await semanticStore.loadDashboard();

      expect(semanticStore.dashboard).toEqual(minimalDashboard);
      // Clusters should remain empty because topClusters is undefined
      expect(semanticStore.clusters).toEqual([]);
    });
  });

  // Configuration CRUD

  describe('loadConfiguration', () => {
    it('populates configuration with mapped fields', async () => {
      mockApiService.get.mockResolvedValue({
        success: true,
        data: {
          clustering_algorithm: 'dbscan',
          min_cluster_size: 5,
          max_clusters: 30,
          similarity_threshold: 0.8,
          scheduled_clustering_enabled: true,
          recommendation_max_items: 15,
          personalization_weight: 0.7,
          market_analysis_scope: 'focused',
          forecast_days: 60,
        },
      });

      await semanticStore.loadConfiguration();

      expect(semanticStore.configuration).toEqual({
        clusteringAlgorithm: 'dbscan',
        minClusterSize: 5,
        maxClusters: 30,
        similarityThreshold: 0.8,
        scheduledClusteringEnabled: true,
        recommendationMaxItems: 15,
        recommendationPersonalizationWeight: 0.7,
        marketAnalysisScope: 'focused',
        forecastDays: 60,
      });
    });

    it('uses defaults for missing configuration fields', async () => {
      mockApiService.get.mockResolvedValue({ success: true, data: {} });

      await semanticStore.loadConfiguration();

      expect(semanticStore.configuration).toEqual({
        clusteringAlgorithm: 'kmeans',
        minClusterSize: 3,
        maxClusters: 20,
        similarityThreshold: 0.7,
        scheduledClusteringEnabled: false,
        recommendationMaxItems: 10,
        recommendationPersonalizationWeight: 0.5,
        marketAnalysisScope: 'comprehensive',
        forecastDays: 30,
      });
    });

    it('sets error on failure', async () => {
      mockApiService.get.mockResolvedValue({ success: false, error: 'Forbidden' });

      await semanticStore.loadConfiguration();

      expect(semanticStore.error).toBe('Forbidden');
      expect(semanticStore.loading.configuration).toBe(false);
    });
  });

  describe('updateConfiguration', () => {
    it('sends mapped config to API and reloads', async () => {
      mockApiService.put.mockResolvedValue({ success: true });
      mockApiService.get.mockResolvedValue({ success: true, data: { clustering_algorithm: 'dbscan' } });

      await semanticStore.updateConfiguration({ clusteringAlgorithm: 'dbscan', maxClusters: 50 });

      expect(mockApiService.put).toHaveBeenCalledWith(
        '/api/SemanticIntelligence/configuration',
        expect.objectContaining({
          clustering_algorithm: 'dbscan',
          max_clusters: 50,
        })
      );
      // Should reload configuration after update
      expect(mockApiService.get).toHaveBeenCalledWith('/api/SemanticIntelligence/configuration');
    });

    it('sets error if update fails', async () => {
      mockApiService.put.mockResolvedValue({ success: false, error: 'Validation failed' });

      await semanticStore.updateConfiguration({ maxClusters: -1 });

      expect(semanticStore.error).toBe('Validation failed');
    });
  });

  // Diagnostics

  describe('loadDiagnostics', () => {
    it('populates diagnostics on success', async () => {
      const mockDiag = {
        overallHealth: true,
        componentCount: 5,
        healthyComponents: 5,
        databaseConnection: true,
        pythonServiceStatus: 'connected',
        cacheStatus: 'ok',
      };
      mockApiService.get.mockResolvedValue({ success: true, data: mockDiag });

      await semanticStore.loadDiagnostics();

      expect(semanticStore.diagnostics).toEqual(mockDiag);
      expect(semanticStore.loading.diagnostics).toBe(false);
    });

    it('sets error on failure', async () => {
      mockApiService.get.mockResolvedValue({ success: false, error: 'Diagnostics unavailable' });

      await semanticStore.loadDiagnostics();

      expect(semanticStore.error).toBe('Diagnostics unavailable');
    });
  });

  // Batch Operations

  describe('triggerBatchClustering', () => {
    it('returns true on success', async () => {
      mockApiService.post.mockResolvedValue({ success: true, data: { success: true } });

      const result = await semanticStore.triggerBatchClustering();

      expect(result).toBe(true);
      expect(semanticStore.loading.batchOperation).toBe(false);
    });

    it('returns false and sets error on failure', async () => {
      mockApiService.post.mockResolvedValue({ success: false, error: 'Batch failed' });

      const result = await semanticStore.triggerBatchClustering();

      expect(result).toBe(false);
      expect(semanticStore.error).toBe('Batch failed');
    });
  });

  describe('triggerMarketAnalysis', () => {
    it('returns true on success', async () => {
      mockApiService.post.mockResolvedValue({ success: true });

      const result = await semanticStore.triggerMarketAnalysis();

      expect(result).toBe(true);
    });

    it('returns false on failure', async () => {
      mockApiService.post.mockResolvedValue({ success: false, error: 'Analysis error' });

      const result = await semanticStore.triggerMarketAnalysis();

      expect(result).toBe(false);
      expect(semanticStore.error).toBe('Analysis error');
    });
  });

  describe('runMaintenance', () => {
    it('returns true on success', async () => {
      mockApiService.post.mockResolvedValue({ success: true });

      const result = await semanticStore.runMaintenance();

      expect(result).toBe(true);
    });

    it('returns false and sets error on failure', async () => {
      mockApiService.post.mockRejectedValue(new Error('Maintenance error'));

      const result = await semanticStore.runMaintenance();

      expect(result).toBe(false);
      expect(semanticStore.error).toBe('Maintenance error');
    });
  });

  // testPythonService

  describe('testPythonService', () => {
    it('returns connected true with details on success', async () => {
      mockApiService.get.mockResolvedValue({ success: true, data: { version: '1.0' } });

      const result = await semanticStore.testPythonService();

      expect(result).toEqual({ connected: true, details: { version: '1.0' } });
    });

    it('returns connected false on failure', async () => {
      mockApiService.get.mockResolvedValue({ success: false });

      const result = await semanticStore.testPythonService();

      expect(result).toEqual({ connected: false });
    });

    it('returns connected false on exception', async () => {
      mockApiService.get.mockRejectedValue(new Error('Connection refused'));

      const result = await semanticStore.testPythonService();

      expect(result).toEqual({ connected: false });
    });
  });

  // validateSetup

  describe('validateSetup', () => {
    it('returns true when setup is valid', async () => {
      mockApiService.get.mockResolvedValue({ success: true, data: true });

      const result = await semanticStore.validateSetup();

      expect(result).toBe(true);
    });

    it('returns false when setup is invalid', async () => {
      mockApiService.get.mockResolvedValue({ success: true, data: false });

      const result = await semanticStore.validateSetup();

      expect(result).toBe(false);
    });

    it('returns false on exception', async () => {
      mockApiService.get.mockRejectedValue(new Error('Network error'));

      const result = await semanticStore.validateSetup();

      expect(result).toBe(false);
    });
  });

  // Readiness

  describe('loadReadiness', () => {
    it('returns readiness data on success', async () => {
      const readiness = { boatListingsCount: 100, pythonServiceConnected: true, lastAnalysisTime: null, clusterCount: 5, isReady: true, message: 'Ready' };
      mockApiService.get.mockResolvedValue({ success: true, data: readiness });

      const result = await semanticStore.loadReadiness();

      expect(result).toEqual(readiness);
      expect(semanticStore.readiness).toEqual(readiness);
    });

    it('returns null and sets error on failure', async () => {
      mockApiService.get.mockResolvedValue({ success: false, error: 'Not ready' });

      const result = await semanticStore.loadReadiness();

      expect(result).toBeNull();
      expect(semanticStore.error).toBe('Not ready');
    });
  });

  // analyzeAllListings

  describe('analyzeAllListings', () => {
    it('returns result and updates progress on success', async () => {
      const result = { success: true, message: 'Queued 100 listings', listingCount: 100 };
      mockApiService.post.mockResolvedValue({ success: true, data: result });

      const response = await semanticStore.analyzeAllListings(500);

      expect(response).toEqual(result);
      expect(semanticStore.analysisProgress).toEqual({
        phase: 'queued',
        progress: 5,
        message: 'Queued 100 listings',
      });
    });

    it('returns null and sets error on failure', async () => {
      mockApiService.post.mockRejectedValue(new Error('Analysis failed'));

      const response = await semanticStore.analyzeAllListings();

      expect(response).toBeNull();
      expect(semanticStore.error).toBe('Analysis failed');
      expect(semanticStore.analysisProgress?.phase).toBe('error');
    });
  });

  // Utility Methods

  describe('clearError', () => {
    it('sets error to null', async () => {
      mockApiService.getTopClusters.mockResolvedValue({ success: false, error: 'Some error' });
      await semanticStore.loadClusters();
      expect(semanticStore.error).toBe('Some error');

      semanticStore.clearError();

      expect(semanticStore.error).toBeNull();
    });
  });

  describe('reset', () => {
    it('restores all state to initial values', async () => {
      mockApiService.getTopClusters.mockResolvedValue({ success: true, data: [{ id: 1 }] });
      await semanticStore.loadClusters();
      semanticStore.selectCluster({ id: 1 } as any);

      semanticStore.reset();

      expect(semanticStore.clusters).toEqual([]);
      expect(semanticStore.selectedCluster).toBeNull();
      expect(semanticStore.error).toBeNull();
      expect(semanticStore.lastFetch).toBeNull();
    });
  });

  describe('updateAnalysisProgress', () => {
    it('sets analysisProgress', () => {
      semanticStore.updateAnalysisProgress({ phase: 'running', progress: 50, message: 'Halfway' });

      expect(semanticStore.analysisProgress).toEqual({ phase: 'running', progress: 50, message: 'Halfway' });
    });
  });

  describe('clearAnalysisProgress', () => {
    it('sets analysisProgress to null', () => {
      semanticStore.updateAnalysisProgress({ phase: 'done', progress: 100, message: 'Complete' });

      semanticStore.clearAnalysisProgress();

      expect(semanticStore.analysisProgress).toBeNull();
    });
  });
});
