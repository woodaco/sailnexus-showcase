// SailNexus Web Push service worker.
// Registered from pushService.svelte.ts on first subscribe; lives at origin
// root so it can control the whole app scope.

self.addEventListener('install', (event) => {
  self.skipWaiting();
});

self.addEventListener('activate', (event) => {
  event.waitUntil(self.clients.claim());
});

self.addEventListener('push', (event) => {
  if (!event.data) return;

  let data = {};
  try {
    data = event.data.json();
  } catch (err) {
    data = { title: 'SailNexus', body: event.data.text() };
  }

  const title = data.title || 'SailNexus';
  const options = {
    body: data.body || '',
    icon: data.icon || '/anchor.svg',
    badge: '/anchor.svg',
    data: { url: data.url || '/' },
    tag: data.tag
  };

  event.waitUntil(self.registration.showNotification(title, options));
});

self.addEventListener('notificationclick', (event) => {
  event.notification.close();
  const targetUrl = (event.notification.data && event.notification.data.url) || '/';

  event.waitUntil(
    (async () => {
      const allClients = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
      // If there's an existing window at the app origin, focus it and navigate.
      for (const client of allClients) {
        if ('focus' in client) {
          try {
            await client.focus();
            if ('navigate' in client) await client.navigate(targetUrl);
            return;
          } catch (err) {
            // Fall through to openWindow.
          }
        }
      }
      if (self.clients.openWindow) {
        await self.clients.openWindow(targetUrl);
      }
    })()
  );
});
