import { apiService } from '../services/apiService';
import { logger } from '../utils/logger';
import type {
  AdminAnalyticsOverview,
  DataQualityAnalyticsDto,
  DataQualityIssueSummary,
  PerformanceAnalyticsDto,
  ScraperAnalyticsDto
} from '../types/analytics';

// Fleet-wide roll-up of the per-scraper analytics list. The backend returns
// one ScraperAnalyticsDto per scraper; this is a genuine derived aggregate,
// so it keeps its own interface.
export interface ScraperAnalytics {
  totalRuns: number;
  successfulRuns: number;
  failedRuns: number;
  /** Average run duration in seconds across scrapers that have run. */
  averageRunTime: number;
  scraperPerformance: {
    scraperId: number;
    name: string;
    successRate: number;
    avgListingsPerRun: number;
    lastRun: string;
    status: string;
  }[];
}

export type SystemHealthStatus = 'healthy' | 'degraded' | 'critical' | 'unknown';

/**
 * Collapses the backend's five-level health vocabulary (good / degraded /
 * warning / error / critical, plus unknown) onto the badge's four states.
 */
function toHealthStatus(raw: string | undefined): SystemHealthStatus {
  switch ((raw ?? '').toLowerCase()) {
    case 'good': return 'healthy';
    case 'degraded':
    case 'warning': return 'degraded';
    case 'error':
    case 'critical': return 'critical';
    default: return 'unknown';
  }
}

class AdminAnalyticsStore {
  // Backend DTOs, assigned directly — the types in $lib/types/analytics
  // mirror the wire format field-for-field, so there is no mapping layer.
  overview = $state<AdminAnalyticsOverview | null>(null);
  scraperAnalytics = $state<ScraperAnalytics | null>(null);
  qualityAnalytics = $state<DataQualityAnalyticsDto | null>(null);
  performanceAnalytics = $state<PerformanceAnalyticsDto | null>(null);

  loading = $state({
    overview: false,
    scrapers: false,
    quality: false,
    performance: false
  });

  errors = $state({
    overview: null as string | null,
    scrapers: null as string | null,
    quality: null as string | null,
    performance: null as string | null
  });

  lastUpdated = $state({
    overview: null as Date | null,
    scrapers: null as Date | null,
    quality: null as Date | null,
    performance: null as Date | null
  });

  async loadOverview() {
    this.loading.overview = true;
    this.errors.overview = null;

    try {
      const response = await apiService.getAdminOverview();
      if (response.success && response.data) {
        this.overview = response.data;
        this.lastUpdated.overview = new Date();
      } else {
        this.errors.overview = response.error || 'Failed to load overview';
      }
    } catch (error) {
      logger.error('Failed to load admin overview', error);
      this.errors.overview = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.overview = false;
    }
  }

  async loadScraperAnalytics() {
    this.loading.scrapers = true;
    this.errors.scrapers = null;

    try {
      const response = await apiService.getAdminScraperAnalytics();
      if (response.success && response.data) {
        const scrapers = Array.isArray(response.data) ? response.data : [response.data];

        let totalRuns = 0;
        let successfulRuns = 0;
        let failedRuns = 0;
        let totalRunSeconds = 0;
        let runSecondsCount = 0;

        const scraperPerformance = scrapers.map((s: ScraperAnalyticsDto) => {
          totalRuns += s.totalRuns || 0;
          successfulRuns += s.successfulRuns || 0;
          failedRuns += s.failedRuns || 0;

          if (s.responseTime > 0) {
            totalRunSeconds += s.responseTime;
            runSecondsCount++;
          }

          return {
            scraperId: s.scraperConfigurationId,
            name: s.scraperName || 'Unknown',
            successRate: s.totalRuns > 0 ? (s.successfulRuns / s.totalRuns) * 100 : 0,
            avgListingsPerRun: s.throughput || 0,
            lastRun: s.lastRun ?? '',
            status: s.status || 'unknown'
          };
        });

        this.scraperAnalytics = {
          totalRuns,
          successfulRuns,
          failedRuns,
          averageRunTime: runSecondsCount > 0 ? totalRunSeconds / runSecondsCount : 0,
          scraperPerformance
        };
        this.lastUpdated.scrapers = new Date();
      } else {
        this.errors.scrapers = response.error || 'Failed to load scraper analytics';
      }
    } catch (error) {
      logger.error('Failed to load scraper analytics', error);
      this.errors.scrapers = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.scrapers = false;
    }
  }

  async loadQualityAnalytics() {
    this.loading.quality = true;
    this.errors.quality = null;

    try {
      const response = await apiService.getAdminQualityAnalytics();
      if (response.success && response.data) {
        this.qualityAnalytics = response.data;
        this.lastUpdated.quality = new Date();
      } else {
        this.errors.quality = response.error || 'Failed to load quality analytics';
      }
    } catch (error) {
      logger.error('Failed to load quality analytics', error);
      this.errors.quality = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.quality = false;
    }
  }

  async loadPerformanceAnalytics() {
    this.loading.performance = true;
    this.errors.performance = null;

    try {
      const response = await apiService.getAdminPerformanceAnalytics();
      if (response.success && response.data) {
        this.performanceAnalytics = response.data;
        this.lastUpdated.performance = new Date();
      } else {
        this.errors.performance = response.error || 'Failed to load performance analytics';
      }
    } catch (error) {
      logger.error('Failed to load performance analytics', error);
      this.errors.performance = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.performance = false;
    }
  }

  async loadAll() {
    await Promise.all([
      this.loadOverview(),
      this.loadScraperAnalytics(),
      this.loadQualityAnalytics(),
      this.loadPerformanceAnalytics()
    ]);
  }

  async refresh(section: 'overview' | 'scrapers' | 'quality' | 'performance') {
    switch (section) {
      case 'overview':
        await this.loadOverview();
        break;
      case 'scrapers':
        await this.loadScraperAnalytics();
        break;
      case 'quality':
        await this.loadQualityAnalytics();
        break;
      case 'performance':
        await this.loadPerformanceAnalytics();
        break;
    }
  }

  // Computed properties
  get isLoading() {
    return Object.values(this.loading).some(loading => loading);
  }

  get hasErrors() {
    return Object.values(this.errors).some(error => error !== null);
  }

  get systemHealthStatus(): SystemHealthStatus {
    return toHealthStatus(this.overview?.systemHealth);
  }

  /** Failed runs in the last 24 h, from the overview endpoint. */
  get recentErrorsCount(): number {
    return this.overview?.recentErrors ?? 0;
  }

  get overallSuccessRate() {
    if (!this.scraperAnalytics) return 0;
    const { successfulRuns, failedRuns } = this.scraperAnalytics;
    const total = successfulRuns + failedRuns;
    return total > 0 ? (successfulRuns / total) * 100 : 0;
  }

  get topPerformingScrapers() {
    if (!this.scraperAnalytics?.scraperPerformance) return [];
    return [...this.scraperAnalytics.scraperPerformance]
      .sort((a, b) => b.successRate - a.successRate)
      .slice(0, 5);
  }

  /** High-severity quality issues with affected records, largest first. */
  get criticalIssues(): DataQualityIssueSummary[] {
    if (!this.qualityAnalytics?.issues) return [];
    return this.qualityAnalytics.issues
      .filter(issue => issue.severity === 'high')
      .slice(0, 10);
  }

  get performanceStatus() {
    const perf = this.performanceAnalytics;
    if (!perf) return 'unknown';

    if (perf.errorRate > 5 || perf.systemLoad > 80 || perf.memoryUsage > 85) {
      return 'critical';
    } else if (perf.errorRate > 2 || perf.systemLoad > 60 || perf.memoryUsage > 70) {
      return 'warning';
    } else {
      return 'good';
    }
  }

  // Auto-refresh functionality
  private refreshInterval: number | null = null;

  startAutoRefresh(intervalMs: number = 30000) {
    this.stopAutoRefresh();
    this.refreshInterval = window.setInterval(() => {
      this.loadAll();
    }, intervalMs);
  }

  stopAutoRefresh() {
    if (this.refreshInterval) {
      clearInterval(this.refreshInterval);
      this.refreshInterval = null;
    }
  }

  /**
   * Clean up all resources (intervals, etc.).
   * Should be called on logout or when the store is no longer needed.
   */
  destroy() {
    this.stopAutoRefresh();
  }

  /**
   * Reset all cached admin analytics data. Idempotent — safe to call
   * when state is already empty. Used on logout to prevent the
   * previous admin's analytics from leaking into the next session.
   */
  reset() {
    this.stopAutoRefresh();
    this.overview = null;
    this.scraperAnalytics = null;
    this.qualityAnalytics = null;
    this.performanceAnalytics = null;
    this.loading = { overview: false, scrapers: false, quality: false, performance: false };
    this.errors = { overview: null, scrapers: null, quality: null, performance: null };
    this.lastUpdated = { overview: null, scrapers: null, quality: null, performance: null };
  }

  // Export data
  getExportData() {
    return {
      overview: this.overview,
      scraperAnalytics: this.scraperAnalytics,
      qualityAnalytics: this.qualityAnalytics,
      performanceAnalytics: this.performanceAnalytics,
      lastUpdated: this.lastUpdated,
      exportedAt: new Date().toISOString()
    };
  }
}

export const adminAnalyticsStore = new AdminAnalyticsStore();
