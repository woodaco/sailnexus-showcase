/* SailNexus push service worker.
 *
 * Responsibilities:
 *   - Receive push payloads from the WebPushService and surface them as
 *     OS-level notifications.
 *   - On notification click, focus an existing SailNexus tab if one is
 *     open, otherwise open the URL the payload pointed at.
 *   - Re-subscribe automatically when the browser rotates the push
 *     subscription (pushsubscriptionchange).
 *
 * Payload shape (from Services/Notifications/WebPushService.cs ->
 * WebPushPayload):
 *   { title: string, body: string, url?: string, tag?: string,
 *     icon?: string, badge?: string, data?: object }
 */

self.addEventListener('install', (event) => {
  // Activate immediately on first install so users don't have to reload
  // before notifications start working.
  event.waitUntil(self.skipWaiting());
});

self.addEventListener('activate', (event) => {
  event.waitUntil(self.clients.claim());
});

self.addEventListener('push', (event) => {
  /** @type {{title?: string, body?: string, url?: string, tag?: string, icon?: string, badge?: string, data?: Record<string, unknown>}} */
  let payload = {};
  if (event.data) {
    try {
      payload = event.data.json();
    } catch {
      payload = { title: 'SailNexus', body: event.data.text() };
    }
  }

  const title = payload.title || 'SailNexus';
  const body = payload.body || '';
  const url = payload.url || '/app';
  const tag = payload.tag || undefined;
  const icon = payload.icon || '/anchor.svg';
  const badge = payload.badge || '/anchor.svg';

  const options = {
    body,
    icon,
    badge,
    tag,
    data: { url, ...(payload.data || {}) },
    renotify: Boolean(tag),
  };

  event.waitUntil(self.registration.showNotification(title, options));
});

self.addEventListener('notificationclick', (event) => {
  event.notification.close();

  const data = event.notification.data || {};
  const targetUrl = typeof data.url === 'string' ? data.url : '/app';

  event.waitUntil((async () => {
    const allClients = await self.clients.matchAll({
      type: 'window',
      includeUncontrolled: true,
    });

    // Focus an existing same-origin tab if we have one. Prefer an exact
    // URL match, fall back to any SailNexus tab.
    const exact = allClients.find((c) => c.url === new URL(targetUrl, self.location.origin).href);
    if (exact) {
      await exact.focus();
      return;
    }
    const any = allClients.find((c) => 'focus' in c);
    if (any) {
      await any.focus();
      if ('navigate' in any) {
        try { await any.navigate(targetUrl); } catch { /* cross-origin navigate not allowed; leave focused */ }
      }
      return;
    }

    if (self.clients.openWindow) {
      await self.clients.openWindow(targetUrl);
    }
  })());
});

self.addEventListener('pushsubscriptionchange', (event) => {
  // The browser rotated the subscription (key expiry, GCM/FCM swap, etc.).
  // Re-subscribe with the same VAPID key and POST the new subscription
  // back to the server. Auth header isn't available inside the SW, so we
  // rely on cookie auth for this endpoint OR a client-driven refresh on
  // next page load. We post anyway in case cookies are present.
  event.waitUntil((async () => {
    const oldSub = event.oldSubscription;
    const appServerKey = oldSub && oldSub.options && oldSub.options.applicationServerKey
      ? oldSub.options.applicationServerKey
      : null;
    if (!appServerKey) return;

    const newSub = await self.registration.pushManager.subscribe({
      userVisibleOnly: true,
      applicationServerKey: appServerKey,
    });

    try {
      await fetch('/api/push/subscribe', {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(newSub.toJSON()),
      });
    } catch {
      // Best-effort: the next authenticated page load will re-register
      // and POST the current subscription anyway.
    }
  })());
});
