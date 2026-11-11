/**
 * Push notification bootstrap.
 *
 * Wires the browser's PushManager to the SailNexus backend:
 *   1. Register `/push-sw.js` as a service worker.
 *   2. Fetch the VAPID public key from `GET /api/push/public-key`.
 *   3. Ask for `Notification.permission` if still `default`.
 *   4. Subscribe via `pushManager.subscribe` with the VAPID key.
 *   5. POST the subscription JSON to `POST /api/push/subscribe`.
 *
 * This file deliberately uses plain `fetch` (not apiService) because it
 * runs as a fire-and-forget bootstrap — apiService's interceptor stack is
 * overkill here and would create a circular import with auth init. We
 * pull the auth token from the auth store directly for the subscribe POST.
 */

import { browser } from '$app/environment';
import { authStore } from '$lib/stores/authStore.svelte';
import { apiService } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';

interface VapidPublicKeyResponse {
  publicKey: string;
  enabled: boolean;
}

let registrationInFlight: Promise<void> | null = null;
let registered = false;

/**
 * Idempotent push registration. Safe to call multiple times — only the
 * first successful run does work; subsequent calls are no-ops.
 */
export function registerPushNotifications(): Promise<void> {
  if (!browser) return Promise.resolve();
  if (registered) return Promise.resolve();
  if (registrationInFlight) return registrationInFlight;

  registrationInFlight = (async () => {
    if (!isPushSupported()) {
      logger.info('[push] browser does not support service workers or push; skipping registration');
      return;
    }

    const swReg = await navigator.serviceWorker.register('/push-sw.js', { scope: '/' });
    // Wait until the worker is active so pushManager.subscribe is reliable.
    await navigator.serviceWorker.ready;

    const vapid = await fetchVapidPublicKey();
    if (!vapid || !vapid.enabled || !vapid.publicKey) {
      logger.info('[push] backend has no VAPID key configured; push registration skipped');
      return;
    }

    const permission = await ensureNotificationPermission();
    if (permission !== 'granted') {
      logger.info(`[push] notification permission is "${permission}"; not subscribing`);
      return;
    }

    const applicationServerKey = urlBase64ToUint8Array(vapid.publicKey);

    let subscription = await swReg.pushManager.getSubscription();
    if (!subscription) {
      subscription = await swReg.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey,
      });
    }

    await postSubscription(subscription);
    registered = true;
  })().catch((err) => {
    logger.warn('[push] registration failed', { error: err instanceof Error ? err.message : String(err) });
  }).finally(() => {
    registrationInFlight = null;
  });

  return registrationInFlight;
}

function isPushSupported(): boolean {
  return (
    typeof navigator !== 'undefined' &&
    'serviceWorker' in navigator &&
    'PushManager' in window &&
    'Notification' in window
  );
}

async function ensureNotificationPermission(): Promise<NotificationPermission> {
  if (Notification.permission !== 'default') {
    return Notification.permission;
  }
  return await Notification.requestPermission();
}

async function fetchVapidPublicKey(): Promise<VapidPublicKeyResponse | null> {
  const res = await fetch('/api/push/public-key', {
    method: 'GET',
    headers: { Accept: 'application/json' },
  });
  if (!res.ok) {
    logger.warn(`[push] /api/push/public-key returned ${res.status}`);
    return null;
  }
  return ((await res.json()) as { data?: VapidPublicKeyResponse })?.data ?? null;
}

async function postSubscription(subscription: PushSubscription): Promise<void> {
  const json = subscription.toJSON();
  const body = {
    endpoint: json.endpoint,
    keys: {
      p256dh: json.keys?.p256dh ?? '',
      auth: json.keys?.auth ?? '',
    },
  };

  const headers: Record<string, string> = { 'Content-Type': 'application/json' };
  const token = authStore.token;
  if (token) headers.Authorization = `Bearer ${token}`;
  Object.assign(headers, await apiService.getCsrfHeaders());

  const res = await fetch('/api/push/subscribe', {
    method: 'POST',
    headers,
    credentials: 'include',
    body: JSON.stringify(body),
  });

  if (!res.ok) {
    throw new Error(`subscribe failed: ${res.status} ${res.statusText}`);
  }
}

/**
 * VAPID public keys arrive base64url-encoded. PushManager.subscribe
 * needs them as a Uint8Array.
 */
function urlBase64ToUint8Array(base64UrlString: string): Uint8Array<ArrayBuffer> {
  const padding = '='.repeat((4 - (base64UrlString.length % 4)) % 4);
  const base64 = (base64UrlString + padding).replace(/-/g, '+').replace(/_/g, '/');
  const raw = atob(base64);
  const buffer = new ArrayBuffer(raw.length);
  const out = new Uint8Array(buffer);
  for (let i = 0; i < raw.length; i++) out[i] = raw.charCodeAt(i);
  return out;
}
