/**
 * Toast Store - manages ephemeral toast/notification messages with auto-dismiss timers.
 * This is the canonical store for transient UI toasts.
 *
 * For persistent server-side notifications (inbox), use notificationStore (singular).
 *
 * Usage:
 *   import { toastStore } from '$lib/stores/toastStore.svelte';
 *   import { notifications } from '$lib/stores/toastStore.svelte'; // low-level access
 *
 *   toastStore.success('Operation completed', 'Your changes have been saved.');
 *   toastStore.error('Failed to save', 'Please try again later.');
 *   toastStore.warning('Connection unstable', 'Some features may not work.');
 *   toastStore.info('Tip', 'You can use keyboard shortcuts for faster navigation.');
 */

import { v4 as uuidv4 } from 'uuid';

const MAX_TOASTS = 5;

export interface Notification {
  id: string;
  type: 'success' | 'error' | 'warning' | 'info' | 'boat';
  title: string;
  message: string;
  duration?: number; // milliseconds, 0 for sticky
  action?: {
    label: string;
    handler: () => void;
  };
}

class NotificationsStore {
  all = $state<Notification[]>([]);

  // Track recent notifications to prevent duplicates within a time window
  private recentNotifications = new Set<string>();
  private readonly DEDUP_WINDOW_MS = 3000; // 3 second dedup window

  // Generate a deduplication key from notification content
  private getDedupeKey(notification: Omit<Notification, 'id'>): string {
    return `${notification.type}:${notification.title}:${notification.message}`;
  }

  // Check if notification is a duplicate and track it if not
  private isDuplicate(notification: Omit<Notification, 'id'>): boolean {
    const key = this.getDedupeKey(notification);
    if (this.recentNotifications.has(key)) {
      return true; // Skip duplicate
    }
    this.recentNotifications.add(key);
    // Remove from tracking after dedup window expires
    setTimeout(() => {
      this.recentNotifications.delete(key);
    }, this.DEDUP_WINDOW_MS);
    return false;
  }

  add(notification: Omit<Notification, 'id'>) {
    if (this.isDuplicate(notification)) {
      return;
    }

    const id = uuidv4();
    const newNotification: Notification = {
      ...notification,
      id,
      duration: notification.duration === 0 ? 0 : Math.max(notification.duration ?? 5000, 3000)
    };

    const next = [...this.all, newNotification];
    this.all = next.length > MAX_TOASTS ? next.slice(next.length - MAX_TOASTS) : next;

    if (newNotification.duration && newNotification.duration > 0) {
      setTimeout(() => {
        this.all = this.all.filter(n => n.id !== id);
      }, newNotification.duration);
    }
  }

  remove(id: string) {
    this.all = this.all.filter(n => n.id !== id);
  }

  clear() {
    this.all = [];
  }
}

/** Low-level toast notifications store instance */
export const notifications = new NotificationsStore();

export interface ToastOptions {
  /** Duration in milliseconds. Set to 0 for sticky toast. Default: 5000 */
  duration?: number;
  /** Optional action button */
  action?: {
    label: string;
    handler: () => void;
  };
}

type ToastType = Notification['type'];

class ToastStore {
  /**
   * Show a toast notification
   * @param type - The type of toast (success, error, warning, info, boat)
   * @param title - The toast title
   * @param message - The toast message
   * @param options - Optional configuration (duration, action)
   */
  private show(type: ToastType, title: string, message: string, options?: ToastOptions) {
    notifications.add({
      type,
      title,
      message,
      duration: options?.duration,
      action: options?.action
    });
  }

  /**
   * Show a success toast (green)
   * @param title - The toast title
   * @param message - The toast message
   * @param options - Optional configuration
   */
  success(title: string, message: string, options?: ToastOptions) {
    this.show('success', title, message, options);
  }

  /**
   * Show an error toast (red)
   * @param title - The toast title
   * @param message - The toast message
   * @param options - Optional configuration
   */
  error(title: string, message: string, options?: ToastOptions) {
    this.show('error', title, message, { duration: 8000, ...options });
  }

  /**
   * Show a warning toast (yellow/amber)
   * @param title - The toast title
   * @param message - The toast message
   * @param options - Optional configuration
   */
  warning(title: string, message: string, options?: ToastOptions) {
    this.show('warning', title, message, { duration: 6000, ...options });
  }

  /**
   * Show an info toast (blue)
   * @param title - The toast title
   * @param message - The toast message
   * @param options - Optional configuration
   */
  info(title: string, message: string, options?: ToastOptions) {
    this.show('info', title, message, options);
  }

  /**
   * Show a boat-themed toast (primary color)
   * @param title - The toast title
   * @param message - The toast message
   * @param options - Optional configuration
   */
  boat(title: string, message: string, options?: ToastOptions) {
    this.show('boat', title, message, options);
  }

  /**
   * Clear all active toasts
   */
  clear() {
    notifications.clear();
  }

  /**
   * Remove a specific toast by ID
   * @param id - The toast ID to remove
   */
  remove(id: string) {
    notifications.remove(id);
  }
}

export const toastStore = new ToastStore();

// Also export convenience functions for direct usage
export const { success, error, warning, info, boat, clear } = toastStore;
