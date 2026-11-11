import { apiService } from '../services/apiService';
import { logger } from '../utils/logger';
import { AlertSubscriptionKind } from '../services/apiService';
import { LocalStorageKeys } from '../constants/localStorage';

/**
 * Browser-side auth-token gate. Several store methods hit endpoints that
 * are [Authorize] server-side (notification preferences, devices, price
 * alerts). When called from a cold layout/component mount before
 * `authStore` is hydrated — or while a session-expired user is being
 * redirected to /login — these requests fired guaranteed-401s that polluted
 * the console on every page mount. Gating at the store boundary stops that
 * noise without coupling each caller to the auth lifecycle.
 */
function hasAuthToken(): boolean {
  if (typeof window === 'undefined') return false;
  return !!localStorage.getItem(LocalStorageKeys.AuthToken);
}

const log = logger.scoped('NotificationManagementStore');
import type { AlertSubscription, CreateAlertSubscriptionRequest, UpdateAlertSubscriptionRequest } from '../services/apiService';
import type {
  NotificationTemplateDto,
  NotificationStats,
  PriceAlertHistoryDto,
  MonitoringSummary
} from '../types/notifications';
import {
  dtoToDevice,
  type NotificationDevice,
} from '../services/notificationManagementService';

/**
 * Notification management/admin store.
 * Manages CRUD for price alerts, templates, devices, and scraper
 * notification preferences.
 *
 * DTO ↔ internal-shape transforms live in
 * `services/notificationManagementService.ts` so the store body
 * focuses on state coordination.
 */

class NotificationManagementStore {
  // Reactive state
  priceAlerts = $state<AlertSubscription[]>([]);
  alertHistory = $state<PriceAlertHistoryDto[]>([]);
  alertHistoryPagination = $state({
    totalCount: 0,
    page: 1,
    pageSize: 50,
    totalPages: 0,
    hasNextPage: false,
    hasPreviousPage: false
  });
  selectedAlertIds = $state<Set<number>>(new Set());
  devices = $state<NotificationDevice[]>([]);
  templates = $state<NotificationTemplateDto[]>([]);
  stats = $state<NotificationStats | null>(null);

  // Bulk-operation progress (T-0197). Updated as each per-item request
  // settles inside bulkDeleteAlerts / bulkToggleAlertStatus so the UI
  // can render a real "Processing X of Y" strip and final per-item
  // success/failure counts. `kind` is null when no bulk op is active.
  bulkProgress = $state<{
    kind: 'delete' | 'toggle' | null;
    total: number;
    completed: number;
    succeeded: number;
    failed: number;
  }>({ kind: null, total: 0, completed: 0, succeeded: 0, failed: 0 });

  /**
   * Epoch ms of the last successful loadPriceAlerts() — used by the
   * /app/alerts page (T-0417) to short-circuit redundant fetches when
   * the user navigates back within the TTL window. Cleared by every
   * write path (create/update/delete/bulk*) so the next read is fresh.
   */
  lastLoadedAt = $state<number | null>(null);
  /** Epoch ms of the last successful loadMonitoringSummary(). */
  lastSummaryLoadedAt = $state<number | null>(null);

  loading = $state({
    alerts: false,
    alertHistory: false,
    bulkOperation: false,
    devices: false,
    templates: false,
    stats: false
  });

  errors = $state({
    alerts: null as string | null,
    alertHistory: null as string | null,
    bulkOperation: null as string | null,
    devices: null as string | null,
    templates: null as string | null,
    stats: null as string | null
  });

  // Price Alerts Management
  async loadPriceAlerts() {
    if (!hasAuthToken()) return;
    this.loading.alerts = true;
    this.errors.alerts = null;

    try {
      const response = await apiService.getAlertSubscriptions();
      if (response.success && response.data) {
        this.priceAlerts = response.data.items ?? [];
        this.lastLoadedAt = Date.now();
      } else {
        this.priceAlerts = [];
        this.errors.alerts = response.error || 'Failed to load alert subscriptions';
      }
    } catch (error) {
      this.priceAlerts = [];
      this.errors.alerts = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.alerts = false;
    }
  }

  async createPriceAlert(alertData: CreateAlertSubscriptionRequest) {
    try {
      const response = await apiService.createAlertSubscription(alertData);
      if (response.success && response.data) {
        await this.loadPriceAlerts(); // Refresh the list
        return { success: true, alert: response.data };
      } else {
        return { success: false, error: response.error || 'Failed to create alert' };
      }
    } catch (error) {
      return { success: false, error: error instanceof Error ? error.message : 'Unknown error' };
    }
  }

  async updatePriceAlert(alertId: number, alertData: UpdateAlertSubscriptionRequest) {
    try {
      const response = await apiService.updateAlertSubscription(alertId, alertData);
      if (response.success && response.data) {
        await this.loadPriceAlerts(); // Refresh the list
        return { success: true, alert: response.data };
      } else {
        return { success: false, error: response.error || 'Failed to update alert' };
      }
    } catch (error) {
      return { success: false, error: error instanceof Error ? error.message : 'Unknown error' };
    }
  }

  async deletePriceAlert(alertId: number) {
    try {
      const response = await apiService.deleteAlertSubscription(alertId);
      if (response.success) {
        this.priceAlerts = this.priceAlerts.filter(alert => alert.id !== alertId);
        return { success: true };
      } else {
        return { success: false, error: response.error || 'Failed to delete alert' };
      }
    } catch (error) {
      return { success: false, error: error instanceof Error ? error.message : 'Unknown error' };
    }
  }

  /**
   * Load alert trigger/match history from GET /api/alert-subscriptions/history.
   * Backs the alerts page's "Match History" view and the CSV export's history
   * section. Pass an alertId to scope to a single subscription.
   */
  async loadAlertHistory(alertId?: number, page = 1, pageSize = 50) {
    this.loading.alertHistory = true;
    this.errors.alertHistory = null;
    try {
      const result = await apiService.getAlertHistory(alertId, page, pageSize);
      const resultPage = result.page ?? page;
      const resultTotalPages = result.totalPages ?? 0;
      this.alertHistory = result.items ?? [];
      this.alertHistoryPagination = {
        totalCount: result.totalCount ?? 0,
        page: resultPage,
        pageSize: result.pageSize ?? pageSize,
        totalPages: resultTotalPages,
        hasNextPage: resultPage < resultTotalPages,
        hasPreviousPage: resultPage > 1
      };
    } catch (error) {
      this.alertHistory = [];
      this.errors.alertHistory =
        error instanceof Error ? error.message : 'Failed to load alert history';
    } finally {
      this.loading.alertHistory = false;
    }
  }

  toggleAlertSelection(alertId: number) {
    const newSet = new Set(this.selectedAlertIds);
    if (newSet.has(alertId)) {
      newSet.delete(alertId);
    } else {
      newSet.add(alertId);
    }
    this.selectedAlertIds = newSet;
  }

  selectAllAlerts() {
    this.selectedAlertIds = new Set(this.priceAlerts.map(a => a.id));
  }

  clearAlertSelection() {
    this.selectedAlertIds = new Set();
  }

  get hasSelectedAlerts() {
    return this.selectedAlertIds.size > 0;
  }

  get selectedAlertCount() {
    return this.selectedAlertIds.size;
  }

  async bulkDeleteAlerts(alertIds?: number[]) {
    const idsToDelete = alertIds ?? Array.from(this.selectedAlertIds);
    if (idsToDelete.length === 0) {
      return { success: false, error: 'No alerts selected' };
    }

    this.loading.bulkOperation = true;
    this.errors.bulkOperation = null;
    this.bulkProgress = {
      kind: 'delete',
      total: idsToDelete.length,
      completed: 0,
      succeeded: 0,
      failed: 0
    };

    try {
      const successIds: number[] = [];
      const failedIds: number[] = [];

      await Promise.all(
        idsToDelete.map(async id => {
          try {
            const res = await apiService.deleteAlertSubscription(id);
            if (res.success) {
              successIds.push(id);
              this.bulkProgress = {
                ...this.bulkProgress,
                completed: this.bulkProgress.completed + 1,
                succeeded: this.bulkProgress.succeeded + 1
              };
            } else {
              failedIds.push(id);
              this.bulkProgress = {
                ...this.bulkProgress,
                completed: this.bulkProgress.completed + 1,
                failed: this.bulkProgress.failed + 1
              };
            }
          } catch (e) {
            log.debug('Bulk delete failed for alert subscription', { id, error: e });
            failedIds.push(id);
            this.bulkProgress = {
              ...this.bulkProgress,
              completed: this.bulkProgress.completed + 1,
              failed: this.bulkProgress.failed + 1
            };
          }
        })
      );

      const deletedSet = new Set(successIds);
      this.priceAlerts = this.priceAlerts.filter(alert => !deletedSet.has(alert.id));
      this.clearAlertSelection();

      return {
        success: failedIds.length === 0,
        result: { successCount: successIds.length, failedIds }
      };
    } catch (error) {
      const errorMsg = error instanceof Error ? error.message : 'Unknown error';
      this.errors.bulkOperation = errorMsg;
      return { success: false, error: errorMsg };
    } finally {
      this.loading.bulkOperation = false;
    }
  }

  /** Reset bulk progress (call from UI after the strip is dismissed). */
  resetBulkProgress() {
    this.bulkProgress = { kind: null, total: 0, completed: 0, succeeded: 0, failed: 0 };
  }

  async bulkToggleAlertStatus(isActive: boolean, alertIds?: number[]) {
    const idsToToggle = alertIds ?? Array.from(this.selectedAlertIds);
    if (idsToToggle.length === 0) {
      return { success: false, error: 'No alerts selected' };
    }

    this.loading.bulkOperation = true;
    this.errors.bulkOperation = null;
    this.bulkProgress = {
      kind: 'toggle',
      total: idsToToggle.length,
      completed: 0,
      succeeded: 0,
      failed: 0
    };

    try {
      const successIds: number[] = [];
      const failedIds: number[] = [];

      await Promise.all(
        idsToToggle.map(async id => {
          try {
            const res = isActive
              ? await apiService.resumeAlertSubscription(id)
              : await apiService.pauseAlertSubscription(id);
            if (res.success) {
              successIds.push(id);
              this.bulkProgress = {
                ...this.bulkProgress,
                completed: this.bulkProgress.completed + 1,
                succeeded: this.bulkProgress.succeeded + 1
              };
            } else {
              failedIds.push(id);
              this.bulkProgress = {
                ...this.bulkProgress,
                completed: this.bulkProgress.completed + 1,
                failed: this.bulkProgress.failed + 1
              };
            }
          } catch (e) {
            log.debug('Bulk pause/resume failed for alert subscription', { id, error: e });
            failedIds.push(id);
            this.bulkProgress = {
              ...this.bulkProgress,
              completed: this.bulkProgress.completed + 1,
              failed: this.bulkProgress.failed + 1
            };
          }
        })
      );

      const updatedSet = new Set(successIds);
      this.priceAlerts = this.priceAlerts.map(alert =>
        updatedSet.has(alert.id) ? { ...alert, isActive } : alert
      );
      this.clearAlertSelection();

      return {
        success: failedIds.length === 0,
        result: { successCount: successIds.length, failedIds }
      };
    } catch (error) {
      const errorMsg = error instanceof Error ? error.message : 'Unknown error';
      this.errors.bulkOperation = errorMsg;
      return { success: false, error: errorMsg };
    } finally {
      this.loading.bulkOperation = false;
    }
  }

  async loadDevices() {
    if (!hasAuthToken()) return;
    this.loading.devices = true;
    this.errors.devices = null;

    try {
      const response = await apiService.getUserDevices();
      if (response.success && response.data) {
        this.devices = (Array.isArray(response.data) ? response.data : []).map(dtoToDevice);
      } else {
        this.devices = [];
        this.errors.devices = response.error || 'Failed to load devices';
      }
    } catch (error) {
      this.devices = [];
      this.errors.devices = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.devices = false;
    }
  }

  async registerDevice(request: { endpoint: string; keys: { p256dh: string; auth: string } }) {
    try {
      const response = await apiService.registerDevice(request);
      if (response.success) {
        await this.loadDevices(); // Refresh the list
        return { success: true };
      } else {
        return { success: false, error: response.error || 'Failed to register device' };
      }
    } catch (error) {
      return { success: false, error: error instanceof Error ? error.message : 'Unknown error' };
    }
  }

  async removeDevice(endpoint: string) {
    try {
      const response = await apiService.removeDeviceByEndpoint(endpoint);
      if (response.success) {
        this.devices = this.devices.filter(device => device.endpoint !== endpoint);
        return { success: true };
      } else {
        return { success: false, error: response.error || 'Failed to remove device' };
      }
    } catch (error) {
      return { success: false, error: error instanceof Error ? error.message : 'Unknown error' };
    }
  }

  async testDeviceNotification(deviceId: number) {
    try {
      const response = await apiService.testDeviceNotification(deviceId);
      if (response.success) {
        return { success: true, message: 'Test notification sent' };
      } else {
        return { success: false, error: response.error || 'Failed to send test notification' };
      }
    } catch (error) {
      return { success: false, error: error instanceof Error ? error.message : 'Unknown error' };
    }
  }

  async loadAll() {
    await Promise.all([
      this.loadPriceAlerts(),
      this.loadDevices()
    ]);
  }

  // Utility methods
  get activePriceAlerts() {
    return this.priceAlerts.filter(alert => alert.isActive);
  }

  get activeDevices() {
    return this.devices.filter(device => device.isActive);
  }

  //
  // Kind buckets match the AlertSubscriptionKind enum:
  //   Watched boats:   BoatWatch (1)
  //   Saved searches:  SavedSearchWatch (2)
  //   Market watch:    MarketWatch (5) + DreamBoatWatch (6)
  //   Smart discovery: SimilarBoatWatch (3) + DealWatch (4)
  //
  // invisible on /app/alerts. System (0) subscriptions are excluded from
  get watchedBoats() {
    return this.priceAlerts.filter(a => a.kind === AlertSubscriptionKind.BoatWatch);
  }

  get savedSearchAlerts() {
    return this.priceAlerts.filter(a => a.kind === AlertSubscriptionKind.SavedSearchWatch);
  }

  /**
   * Dream-boat subscriptions — make/model watches the user has flagged as
   * aspirational. Split from MarketWatch in the alert pipeline completion
   * round (MarketWatch has its own section + creation flow now).
   */
  get trackedModelAlerts() {
    return this.priceAlerts.filter(a => a.kind === AlertSubscriptionKind.DreamBoatWatch);
  }

  /**
   * MarketWatch subscriptions — fire on rolling-window price + inventory
   * deltas for a chosen market segment. Pro-tier.
   */
  get marketWatchAlerts() {
    return this.priceAlerts.filter(a => a.kind === AlertSubscriptionKind.MarketWatch);
  }

  get smartDiscoveryAlerts() {
    return this.priceAlerts.filter(a =>
      a.kind === AlertSubscriptionKind.SimilarBoatWatch ||
      a.kind === AlertSubscriptionKind.DealWatch
    );
  }

  // Monitoring summary
  monitoringSummary = $state<MonitoringSummary | null>(null);

  async loadMonitoringSummary() {
    const response = await apiService.getMonitoringSummary();
    this.monitoringSummary = response.success && response.data
      ? response.data
      : null;
    if (response.success) {
      this.lastSummaryLoadedAt = Date.now();
    }
  }

  /** Reset TTL so the next load* call re-fetches. */
  invalidate() {
    this.lastLoadedAt = null;
    this.lastSummaryLoadedAt = null;
  }

  /**
   * Reset all cached notification-management data. Idempotent — safe to
   * call when state is already empty. Used on logout to prevent the
   * previous user's price alerts / preferences / devices from leaking
   * into the next session.
   */
  reset() {
    this.priceAlerts = [];
    this.alertHistory = [];
    this.alertHistoryPagination = {
      totalCount: 0,
      page: 1,
      pageSize: 50,
      totalPages: 0,
      hasNextPage: false,
      hasPreviousPage: false
    };
    this.selectedAlertIds = new Set();
    this.devices = [];
    this.templates = [];
    this.stats = null;
    this.monitoringSummary = null;
    this.bulkProgress = { kind: null, total: 0, completed: 0, succeeded: 0, failed: 0 };
    this.lastLoadedAt = null;
    this.lastSummaryLoadedAt = null;
    this.loading = {
      alerts: false,
      alertHistory: false,
      bulkOperation: false,
      devices: false,
      templates: false,
      stats: false
    };
    this.errors = {
      alerts: null,
      alertHistory: null,
      bulkOperation: null,
      devices: null,
      templates: null,
      stats: null
    };
  }
}

export const notificationManagementStore = new NotificationManagementStore();