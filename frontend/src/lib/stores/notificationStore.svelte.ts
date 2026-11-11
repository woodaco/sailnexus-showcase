import { apiService } from '../services/apiService';
import { hasStatusCode } from '../utils/errorUtils';
import { notifications } from './toastStore.svelte';
import { logger } from '../utils/logger';
import { LocalStorageKeys } from '../constants/localStorage';

const log = logger.scoped('NotificationStore');

/**
 * Persistent in-app notification inbox store.
 * Manages server-side notifications fetched via API, mark-as-read,
 * notification settings, and SignalR real-time updates.
 * For ephemeral toast messages, use toastStore instead.
 */

/**
 * Mirror of backend NotificationEventDto (DTOs/Notifications/NotificationEventDto.cs).
 * Read-only row from /api/notifications.
 */
export interface NotificationEventInboxDto {
  id: number;
  kind: string;
  severity: 'Info' | 'Notable' | 'Urgent' | string;
  title: string;
  body: string;
  createdUtc: string;
  readAt: string | null;
  deepLinkUrl: string;
}

/**
 * Mirror of backend MarkReadResultDto
 * (DTOs/Notifications/NotificationEventDto.cs). Returned by
 * POST /api/notifications/{id}/mark-read.
 */
export interface MarkReadResultDto {
  id: number;
  readAt: string;
  alreadyRead: boolean;
}

/**
 * Mirror of backend MarkAllReadResultDto. Returned by
 * POST /api/notifications/mark-all-read.
 */
export interface MarkAllReadResultDto {
  markedCount: number;
  markedAt: string;
}

export interface InAppNotification {
  id: number | string;
  userId: string;
  type: string;
  severity: string;
  title: string;
  message: string;
  actionUrl?: string;
  createdAt: string;
  isRead: boolean;
  readAt?: string;
  category?: string;
  icon?: string;
  data?: Record<string, unknown>;
}

export interface NotificationSettings {
  userId: string;
  emailPreferences: ChannelPreferences;
  pushPreferences: ChannelPreferences;
  emailFrequency: 'Immediate' | 'Hourly' | 'Daily' | 'Weekly' | 'Never';
  quietHoursStart: string; // HH:mm format
  quietHoursEnd: string; // HH:mm format
  timeZone: string;
  // User-facing notification categories. Turning one off gates DELIVERY of the
  // mapped alert kinds server-side (per-kind suppression the dispatcher honors).
  priceAlerts: boolean;
  newListings: boolean;
  marketUpdates: boolean;
}

export interface ChannelPreferences {
  enabled: boolean;
}

// The backend /api/notifications/preferences endpoint speaks a flat
// NotificationPreferencesDto / UpdateNotificationPreferencesRequest. The UI binds the
// NotificationSettings shape above. These two mappers are the single bridge between them, so
// the channel/digest/quiet-hours preferences actually round-trip instead of being cast across
// mismatched shapes and dropped.
type FlatPrefsDto = {
  userId?: string | number;
  emailEnabled?: boolean;
  pushEnabled?: boolean;
  emailFrequency?: string;
  emailDigestFrequency?: string;
  quietHoursStart?: string;
  quietHoursEnd?: string;
  timeZone?: string;
  priceAlerts?: boolean;
  newListings?: boolean;
  marketUpdates?: boolean;
};

function digestToEmailFrequency(raw?: string): NotificationSettings['emailFrequency'] {
  switch ((raw ?? '').toLowerCase()) {
    case 'daily': return 'Daily';
    case 'weekly': return 'Weekly';
    case 'hourly': return 'Hourly';
    case 'never': return 'Never';
    default: return 'Immediate';
  }
}

function emailFrequencyToDigest(f?: NotificationSettings['emailFrequency']): string | undefined {
  switch (f) {
    case 'Daily': return 'daily';
    case 'Weekly': return 'weekly';
    case 'Hourly': return 'daily'; // backend digest accepts immediate|daily|weekly only
    case 'Immediate': return 'immediate';
    default: return undefined; // 'Never' has no digest cadence; leave untouched
  }
}

// "22:00:00" -> "22:00" for <input type=time>; tolerate already-short values.
function toHhMm(t?: string): string | undefined {
  if (typeof t !== 'string' || t.length < 4) return undefined;
  return t.slice(0, 5);
}

// "22:00" -> "22:00:00" so the backend TimeSpan binder parses it.
function toTimeSpan(t?: string): string | undefined {
  if (typeof t !== 'string' || !/^\d{1,2}:\d{2}$/.test(t)) return undefined;
  return `${t.padStart(5, '0')}:00`;
}

function mapDtoToSettings(dto: FlatPrefsDto): NotificationSettings {
  return {
    userId: String(dto.userId ?? ''),
    emailPreferences: { enabled: !!dto.emailEnabled },
    pushPreferences: { enabled: !!dto.pushEnabled },
    emailFrequency: digestToEmailFrequency(dto.emailDigestFrequency ?? dto.emailFrequency),
    quietHoursStart: toHhMm(dto.quietHoursStart) ?? '22:00',
    quietHoursEnd: toHhMm(dto.quietHoursEnd) ?? '08:00',
    timeZone: dto.timeZone ?? 'UTC',
    // Categories default ON (backend default) when absent.
    priceAlerts: dto.priceAlerts ?? true,
    newListings: dto.newListings ?? true,
    marketUpdates: dto.marketUpdates ?? true,
  };
}

function mapSettingsToRequest(s: Partial<NotificationSettings>): Record<string, unknown> {
  const req: Record<string, unknown> = {};
  if (s.emailPreferences) req.emailEnabled = s.emailPreferences.enabled;
  if (s.pushPreferences) req.pushEnabled = s.pushPreferences.enabled;
  const digest = emailFrequencyToDigest(s.emailFrequency);
  if (digest) req.emailDigestFrequency = digest;
  const qs = toTimeSpan(s.quietHoursStart);
  if (qs) req.quietHoursStart = qs;
  const qe = toTimeSpan(s.quietHoursEnd);
  if (qe) req.quietHoursEnd = qe;
  if (s.timeZone) req.timeZone = s.timeZone;
  // Category toggles → backend XEnabled flags (gate delivery server-side).
  if (s.priceAlerts !== undefined) req.priceAlertsEnabled = s.priceAlerts;
  if (s.newListings !== undefined) req.newListingsEnabled = s.newListings;
  if (s.marketUpdates !== undefined) req.marketTrendsEnabled = s.marketUpdates;
  return req;
}

/**
 * TTL window for the in-app notification inbox + preferences fetch.
 * `initialize()` is called from several entry points (post-login,
 * post-token-refresh, post-page-mount on /app/notifications). The TTL
 * guard collapses redundant initial loads within this window into a
 * no-op or the same in-flight promise.
 */
const NOTIFICATIONS_LOAD_TTL_MS = 30_000;

class NotificationStore {
  private _notifications = $state<InAppNotification[]>([]);
  private _settings = $state<NotificationSettings | null>(null);
  private _isLoading = $state(false);
  private _lastLoadedAt: number | null = null;
  private _inflightLoad: Promise<void> | null = null;

  // Inbox pagination — backs the /app/notifications history feed's "Load more".
  private _inboxPage = $state(1);
  private _inboxHasMore = $state(false);
  private _inboxLoadingMore = $state(false);
  private _inboxTotal = $state(0);

  /** True when more inbox pages exist beyond what's loaded. */
  get inboxHasMore() { return this._inboxHasMore; }
  /** True while a loadMoreInbox() request is in flight. */
  get inboxLoadingMore() { return this._inboxLoadingMore; }
  /** Total inbox count (all pages) reported by the server. */
  get inboxTotal() { return this._inboxTotal; }

  constructor() {
    // Don't automatically load data on construction
    // Data will be loaded when user authenticates
  }

  get lastLoadedAt(): number | null {
    return this._lastLoadedAt;
  }

  get notifications() {
    return this._notifications;
  }

  get settings() {
    return this._settings;
  }

  get isLoading() {
    return this._isLoading;
  }

  get unreadCount() {
    if (!Array.isArray(this._notifications)) {
      return 0;
    }
    return this._notifications.filter(n => !n.isRead).length;
  }

  // Method to add notification (called by SignalR service)
  add(notification: InAppNotification) {
    if (!Array.isArray(this._notifications)) {
      this._notifications = [];
    }
    // Add notification to the beginning of the array
    this._notifications = [notification, ...this._notifications];
    
    // Escalate by severity. The inbox/alert pipeline emits the canonical
    // Info | Notable | Urgent set (NotificationSeverity.cs); legacy admin/
    // scraper pushes still send High | Critical. Honor both so an Urgent
    // notification actually toasts, sounds, and raises a browser notification
    // (previously it matched none of these and was silently demoted to a
    // plain inbox row).
    const sev = notification.severity;
    const isElevated = sev === 'Notable' || sev === 'Urgent' || sev === 'High' || sev === 'Critical';
    const isCritical = sev === 'Urgent' || sev === 'Critical';

    if (isElevated) {
      this.showToast(notification);
    }

    if (isCritical) {
      this.playNotificationSound();
    }

    if (isCritical && 'Notification' in window && Notification.permission === 'granted') {
      new Notification(notification.title, {
        body: notification.message,
        icon: '/favicon.ico',
        tag: `notification-${notification.id}`,
        silent: false
      });
    }
  }

  // Method to mark notification as read (called by SignalR service)
  markNotificationAsRead(notificationId: number) {
    if (Array.isArray(this._notifications)) {
      const notification = this._notifications.find(n => n.id === notificationId);
      if (notification) {
        notification.isRead = true;
        notification.readAt = new Date().toISOString();
      }
    }
  }

  /**
   * Persist a mark-as-read against the server and reflect it locally on
   * success. Backed by POST /api/notifications/{id}/mark-read
   * (NotificationEventsController.MarkRead → ApiResponse<MarkReadResultDto>).
   * On success the local row's isRead/readAt are updated from the
   * server-confirmed ReadAt timestamp. Returns whether the call succeeded.
   */
  async markRead(notificationId: number): Promise<boolean> {
    try {
      const response = await apiService.post<MarkReadResultDto>(
        `/api/notifications/${notificationId}/mark-read`
      );
      if (response.success && Array.isArray(this._notifications)) {
        const notification = this._notifications.find(n => n.id === notificationId);
        if (notification) {
          notification.isRead = true;
          notification.readAt = response.data?.readAt ?? new Date().toISOString();
        }
      }
      return response.success;
    } catch (error) {
      log.error('Failed to mark notification as read', error);
      return false;
    }
  }

  /**
   * Mark every unread notification as read in a single request. Backed by
   * POST /api/notifications/mark-all-read (NotificationEventsController.
   * MarkAllRead → ApiResponse<MarkAllReadResultDto>). Replaces the dropdown's
   * previous fan-out of one mark-read POST per unread row.
   */
  async markAllRead(): Promise<boolean> {
    try {
      const response = await apiService.post<MarkAllReadResultDto>(
        '/api/notifications/mark-all-read'
      );
      if (response.success && Array.isArray(this._notifications)) {
        const now = response.data?.markedAt ?? new Date().toISOString();
        for (const n of this._notifications) {
          if (!n.isRead) {
            n.isRead = true;
            n.readAt = now;
          }
        }
      }
      return response.success;
    } catch (error) {
      log.error('Failed to mark all notifications as read', error);
      return false;
    }
  }

  private async loadSettings() {
    try {
      const response = await apiService.get<FlatPrefsDto>('/api/notifications/preferences');
      if (response.success && response.data) {
        this._settings = mapDtoToSettings(response.data);
      }
    } catch (error: unknown) {
      const isUnauthorized = hasStatusCode(error) && error.statusCode === 401;
      const isUnauthorizedMessage = error instanceof Error && error.message?.includes('401');
      if (!isUnauthorized && !isUnauthorizedMessage) {
        log.error('Failed to load notification settings', error);
      }
    }
  }

  /**
   * Hydrate the inbox feed from the server. Called from `initialize()` so the
   * bell badge reflects the true unread count before any SignalR event
   * arrives. Tolerates 401 (pre-auth) silently — the post-login `initialize()`
   * call will retry once the token is set.
   */
  // Map the backend canonical inbox row onto the in-app shape. Severity arrives
  // as a PascalCase enum string ("Info" | "Notable" | "Urgent").
  private mapInboxRow(row: NotificationEventInboxDto): InAppNotification {
    return {
      id: row.id,
      userId: 'self',
      type: 'alert_event',
      severity: row.severity,
      title: row.title,
      message: row.body,
      actionUrl: row.deepLinkUrl,
      createdAt: row.createdUtc,
      isRead: row.readAt != null,
      readAt: row.readAt ?? undefined,
      category: row.kind,
    };
  }

  private async loadInbox() {
    try {
      const paged = await apiService.getPaged<NotificationEventInboxDto>('/api/notifications', {
        page: 1,
        pageSize: 25,
      });
      this._notifications = (paged.items ?? []).map(row => this.mapInboxRow(row));
      this._inboxPage = paged.page ?? 1;
      this._inboxTotal = paged.totalCount ?? this._notifications.length;
      this._inboxHasMore = (paged.page ?? 1) < (paged.totalPages ?? 0);
    } catch (error: unknown) {
      const isUnauthorized = hasStatusCode(error) && error.statusCode === 401;
      const isUnauthorizedMessage = error instanceof Error && error.message?.includes('401');
      if (!isUnauthorized && !isUnauthorizedMessage) {
        log.error('Failed to load inbox notifications', error);
      }
    }
  }

  /**
   * Append the next page of inbox history. No-op when already loading or when
   * there are no more pages. Dedups by id so a SignalR-prepended row that also
   * appears in the fetched page isn't duplicated.
   */
  async loadMoreInbox(): Promise<void> {
    if (this._inboxLoadingMore || !this._inboxHasMore) return;
    this._inboxLoadingMore = true;
    try {
      const next = this._inboxPage + 1;
      const paged = await apiService.getPaged<NotificationEventInboxDto>('/api/notifications', {
        page: next,
        pageSize: 25,
      });
      const rows = (paged.items ?? []).map(row => this.mapInboxRow(row));
      const existing = new Set(this._notifications.map(n => n.id));
      this._notifications = [...this._notifications, ...rows.filter(r => !existing.has(r.id))];
      this._inboxPage = paged.page ?? next;
      this._inboxTotal = paged.totalCount ?? this._inboxTotal;
      this._inboxHasMore = (paged.page ?? next) < (paged.totalPages ?? 0);
    } catch (error) {
      log.error('Failed to load more inbox notifications', error);
    } finally {
      this._inboxLoadingMore = false;
    }
  }

  async updateSettings(settings: Partial<NotificationSettings>) {
    try {
      // Translate the UI shape into the flat backend contract so the channel/digest/quiet-hours
      // preferences actually persist (the raw NotificationSettings shape was silently dropped).
      const response = await apiService.put('/api/notifications/preferences', mapSettingsToRequest(settings));
      if (response.success) {
        this._settings = { ...this._settings!, ...settings };
      }
      return response.success;
    } catch (error) {
      log.error('Failed to update notification settings', error);
      notifications.add({
        type: 'error',
        title: 'Error',
        message: 'Failed to update notification settings. Please try again.',
        duration: 5000
      });
      return false;
    }
  }

  private showToast(notification: InAppNotification) {
    notifications.add({
      type: notification.severity.toLowerCase() as "error" | "success" | "warning" | "info" | "boat",
      title: notification.title,
      message: notification.message,
      duration: 5000,
      action: notification.actionUrl ? {
        label: 'View',
        handler: () => window.location.href = notification.actionUrl!
      } : undefined
    });
  }

  private _audioContext: AudioContext | null = null;

  private getAudioContext(): AudioContext | null {
    if (typeof window === 'undefined') return null;
    if (!('AudioContext' in window) && !('webkitAudioContext' in window)) return null;
    if (!this._audioContext) {
      const AudioContextClass = window.AudioContext || window.webkitAudioContext;
      this._audioContext = new AudioContextClass();
    }
    return this._audioContext;
  }

  private playNotificationSound() {
    try {
      const audioContext = this.getAudioContext();
      if (!audioContext) return;

      // Resume context if suspended (browsers require user gesture)
      if (audioContext.state === 'suspended') {
        audioContext.resume();
      }

      // Create a short, pleasant notification sound
      const oscillator = audioContext.createOscillator();
      const gainNode = audioContext.createGain();

      oscillator.connect(gainNode);
      gainNode.connect(audioContext.destination);

      // Configure sound: two quick beeps at different frequencies
      oscillator.frequency.setValueAtTime(800, audioContext.currentTime);
      oscillator.frequency.setValueAtTime(600, audioContext.currentTime + 0.1);

      gainNode.gain.setValueAtTime(0.1, audioContext.currentTime);
      gainNode.gain.exponentialRampToValueAtTime(0.01, audioContext.currentTime + 0.3);

      oscillator.start(audioContext.currentTime);
      oscillator.stop(audioContext.currentTime + 0.3);

      // Clean up nodes after playback completes
      oscillator.onended = () => {
        oscillator.disconnect();
        gainNode.disconnect();
      };
    } catch (error) {
      log.error('Failed to play notification sound', error);
    }
  }

  // Request browser notification permission
  async requestNotificationPermission(): Promise<boolean> {
    if (!('Notification' in window)) {
      log.warn('Browser notifications not supported');
      return false;
    }

    if (Notification.permission === 'granted') {
      return true;
    }

    if (Notification.permission === 'denied') {
      log.info('Notification permission previously denied');
      return false;
    }

    try {
      const permission = await Notification.requestPermission();
      log.info('Notification permission result', { permission });
      return permission === 'granted';
    } catch (error) {
      log.error('Failed to request notification permission', error);
      notifications.add({
        type: 'warning',
        title: 'Permission Error',
        message: 'Failed to request notification permission. Please check your browser settings.',
        duration: 5000
      });
      return false;
    }
  }

  // Daily digest functionality
  async subscribeToDailyDigest(enabled: boolean) {
    // Disabling the daily digest reverts the email cadence to immediate (the
    // backend digest is immediate|daily|weekly). 'Never' maps to no digest at
    // all (emailFrequencyToDigest → undefined), which would drop the field from
    // the PUT and silently no-op — so OFF must be 'Immediate', not 'Never'.
    return this.updateSettings({
      emailFrequency: enabled ? 'Daily' : 'Immediate'
    });
  }

  async setQuietHours(start: string, end: string, timeZone: string) {
    return this.updateSettings({
      quietHoursStart: start,
      quietHoursEnd: end,
      timeZone
    });
  }

  // Initialize the store after user authentication. Idempotent within
  // NOTIFICATIONS_LOAD_TTL_MS — concurrent callers share the same in-flight
  // promise; subsequent calls inside the TTL short-circuit. Pass
  // `force: true` to bypass the TTL after a mutation that needs a fresh
  // server-side view.
  async initialize(options?: { force?: boolean }) {
    if (typeof window === 'undefined') {
      return;
    }
    // /api/notifications/preferences is [Authorize]; skip when no token
    // is in localStorage so admin layouts that reach this on cold mount
    // (before authStore hydration) don't fire a guaranteed-401 GET.
    // The login path's explicit initialize() call still runs once the
    // token is set.
    if (!localStorage.getItem(LocalStorageKeys.AuthToken)) {
      return;
    }
    const force = options?.force === true;
    const now = Date.now();
    if (
      !force &&
      this._lastLoadedAt !== null &&
      now - this._lastLoadedAt < NOTIFICATIONS_LOAD_TTL_MS
    ) {
      return;
    }
    if (this._inflightLoad) {
      return this._inflightLoad;
    }
    this._inflightLoad = (async () => {
      try {
        // Run inbox + settings in parallel — they hit different endpoints
        // with no ordering requirement.
        await Promise.all([this.loadInbox(), this.loadSettings()]);
        this._lastLoadedAt = Date.now();
      } finally {
        this._inflightLoad = null;
      }
    })();
    return this._inflightLoad;
  }

  /** Reset the TTL so the next initialize() call refetches immediately. */
  invalidate() {
    this._lastLoadedAt = null;
  }

  // Cleanup when component unmounts
  destroy() {
    // SignalR is owned by the centralized signalrService — nothing to detach
    // here. The lazily-created AudioContext is the only owned resource, so
    // close it to release the underlying audio hardware handle.
    this.closeAudioContext();
  }

  /**
   * Close the lazily-created AudioContext if one was allocated. Browsers
   * cap the number of concurrent AudioContexts (typically 6 in Chrome), so
   * leaving an orphan open across logout/login cycles eventually breaks
   * notification sound for the next session. Idempotent.
   */
  private closeAudioContext() {
    if (this._audioContext) {
      try {
        // close() returns a Promise; we don't await it (best-effort) but
        // we do swallow rejection so a closed/uninitialized context can't
        // throw out of reset().
        void this._audioContext.close().catch(() => {});
      } catch {
        // older Safari with webkitAudioContext may not implement close()
      }
      this._audioContext = null;
    }
  }

  /**
   * Reset all cached notification data. Idempotent — safe to call when
   * state is already empty. Used on logout to prevent the previous
   * user's inbox / settings from leaking into the next session.
   */
  reset() {
    this._notifications = [];
    this._settings = null;
    this._isLoading = false;
    this._lastLoadedAt = null;
    this._inflightLoad = null;
    this.closeAudioContext();
  }
}

export const notificationStore = new NotificationStore();