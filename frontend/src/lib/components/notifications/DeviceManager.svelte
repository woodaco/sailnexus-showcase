<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import {
    Smartphone,
    Monitor,
    Tablet,
    Trash2,
    Bell,
    Loader2,
    Plus,
    Send,
    ShieldAlert,
    ExternalLink
  } from '@lucide/svelte';
  import { apiService } from '$lib/services/apiService';
  import { getVapidPublicKey as fetchVapidPublicKey } from '$lib/services/miscApiService';
  import * as Button from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { notifications } from '$lib/stores/toastStore.svelte';
  import type { DeviceDto } from '$lib/types/notifications';

  let devices = $state<DeviceDto[]>([]);
  let loading = $state(true);
  let registering = $state(false);
  let testingDeviceId = $state<number | null>(null);
  let removingDeviceId = $state<number | null>(null);

  // Load devices on mount
  $effect(() => {
    loadDevices();
  });

  async function loadDevices() {
    loading = true;
    try {
      const response = await apiService.getUserDevices();
      if (response.success && response.data) {
        devices = response.data;
      }
    } catch (error) {
      logger.error('Failed to load devices:', error);
    } finally {
      loading = false;
    }
  }

  async function registerDevice() {
    if (!('Notification' in window)) {
      notifications.add({
        type: 'error',
        title: 'Not Supported',
        message: 'Push notifications are not supported in this browser.'
      });
      return;
    }

    if (!('serviceWorker' in navigator) || !('PushManager' in window)) {
      notifications.add({
        type: 'error',
        title: 'Not Supported',
        message: 'Push notifications require a browser with Service Worker and PushManager support.'
      });
      return;
    }

    registering = true;
    try {
      // Request notification permission
      const permission = await Notification.requestPermission();
      if (permission !== 'granted') {
        notifications.add({
          type: 'warning',
          title: 'Permission Denied',
          message: 'You need to allow notifications to register this device.'
        });
        return;
      }

      const registration = await navigator.serviceWorker.ready;
      const subscription = await registration.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey: await getVapidPublicKey() as BufferSource
      });

      const subData = subscription.toJSON();
      if (!subData.endpoint || !subData.keys?.p256dh || !subData.keys?.auth) {
        throw new Error('Browser did not return a complete push subscription.');
      }

      const response = await apiService.registerDevice({
        endpoint: subData.endpoint,
        keys: {
          p256dh: subData.keys.p256dh,
          auth: subData.keys.auth
        }
      });

      if (response.success) {
        notifications.add({
          type: 'success',
          title: 'Device Registered',
          message: 'This device has been registered for push notifications.'
        });
        await loadDevices();
      } else {
        throw new Error(response.error || 'Failed to register device');
      }
    } catch (error) {
      logger.error('Device registration error:', error);
      notifications.add({
        type: 'error',
        title: 'Registration Failed',
        message: error instanceof Error ? error.message : 'Failed to register device.'
      });
    } finally {
      registering = false;
    }
  }

  async function testNotification(deviceId: number) {
    testingDeviceId = deviceId;
    try {
      const response = await apiService.testDeviceNotification(deviceId);
      if (response.success) {
        notifications.add({
          type: 'success',
          title: 'Test Sent',
          message: 'A test notification has been sent to the device.'
        });
      } else {
        throw new Error(response.error || 'Failed to send test');
      }
    } catch (error) {
      notifications.add({
        type: 'error',
        title: 'Test Failed',
        message: 'Failed to send test notification.'
      });
    } finally {
      testingDeviceId = null;
    }
  }

  async function removeDevice(device: DeviceDto) {
    removingDeviceId = device.id;
    try {
      const response = await apiService.removeDeviceByEndpoint(device.endpoint);
      if (response.success) {
        devices = devices.filter(d => d.id !== device.id);
        notifications.add({
          type: 'success',
          title: 'Device Removed',
          message: 'The device has been unregistered from push notifications.'
        });
      } else {
        throw new Error(response.error || 'Failed to remove device');
      }
    } catch (error) {
      notifications.add({
        type: 'error',
        title: 'Remove Failed',
        message: 'Failed to remove device.'
      });
    } finally {
      removingDeviceId = null;
    }
  }

  async function getVapidPublicKey(): Promise<Uint8Array> {
    try {
      const data = await fetchVapidPublicKey();
      const key = data.publicKey || data.data?.publicKey;
      if (key) {
        return urlBase64ToUint8Array(key);
      }
    } catch (err) {
      logger.warn('VAPID key fetch failed; push subscription will not register', { error: String(err) });
    }
    return new Uint8Array();
  }

  function urlBase64ToUint8Array(base64String: string): Uint8Array {
    const padding = '='.repeat((4 - (base64String.length % 4)) % 4);
    const base64 = (base64String + padding).replace(/-/g, '+').replace(/_/g, '/');
    const rawData = window.atob(base64);
    const outputArray = new Uint8Array(rawData.length);
    for (let i = 0; i < rawData.length; ++i) {
      outputArray[i] = rawData.charCodeAt(i);
    }
    return outputArray;
  }

  /** Derive a friendly display name from the captured User-Agent string. */
  function getDeviceDisplayName(device: DeviceDto): string {
    const ua = device.userAgent || '';
    if (/iPhone/i.test(ua)) return 'iPhone';
    if (/iPad/i.test(ua)) return 'iPad';
    if (/Android/i.test(ua)) return 'Android Device';
    if (/Macintosh|Mac OS X/i.test(ua)) return 'Mac';
    if (/Windows/i.test(ua)) return 'Windows PC';
    if (/Linux/i.test(ua)) return 'Linux PC';
    return 'Web Browser';
  }

  /** Derive a platform label from the captured User-Agent string. */
  function getDevicePlatform(device: DeviceDto): string {
    const ua = device.userAgent || '';
    if (/iPhone|iPad|iPod/i.test(ua)) return 'iOS';
    if (/Android/i.test(ua)) return 'Android';
    if (/Macintosh|Mac OS X/i.test(ua)) return 'macOS';
    if (/Windows/i.test(ua)) return 'Windows';
    if (/Linux/i.test(ua)) return 'Linux';
    return 'web';
  }

  function getDeviceIcon(device: DeviceDto) {
    const ua = (device.userAgent || '').toLowerCase();
    if (/iphone|android|mobile/.test(ua)) return Smartphone;
    if (/ipad|tablet/.test(ua)) return Tablet;
    return Monitor;
  }

  // A device counts as inactive when it's flagged inactive on the server,
  // or its last-seen heartbeat is older than 30 days.
  const INACTIVE_THRESHOLD_MS = 30 * 24 * 60 * 60 * 1000;
  function isInactiveDevice(d: DeviceDto): boolean {
    if (d.isActive === false) return true;
    if (!d.lastSeenAt) return false;
    return Date.now() - new Date(d.lastSeenAt).getTime() > INACTIVE_THRESHOLD_MS;
  }

  let inactiveCount = $derived(devices.filter(isInactiveDevice).length);

  function formatLastSeen(lastSeen?: string): string {
    if (!lastSeen) return 'Never';
    const date = new Date(lastSeen);
    const now = new Date();
    const diffMs = now.getTime() - date.getTime();
    const diffMins = Math.floor(diffMs / 60000);
    if (diffMins < 1) return 'Just now';
    if (diffMins < 60) return `${diffMins}m ago`;
    const diffHours = Math.floor(diffMins / 60);
    if (diffHours < 24) return `${diffHours}h ago`;
    const diffDays = Math.floor(diffHours / 24);
    if (diffDays < 7) return `${diffDays}d ago`;
    return date.toLocaleDateString();
  }
</script>

<div class="space-y-4">
  <div class="flex items-center justify-between">
    <div>
      <h3 class="text-lg font-semibold text-foreground">Push Notification Devices</h3>
      <p class="text-sm text-muted-foreground">
        Manage devices that receive push notifications
      </p>
    </div>
    <Button.Root
      variant="outline"
      size="sm"
      onclick={registerDevice}
      disabled={registering}
      data-testid="notifications-register-device"
    >
      {#if registering}
        <Loader2 class="w-4 h-4 mr-2 animate-spin" />
        Registering...
      {:else}
        <Plus class="w-4 h-4 mr-2" />
        Register This Device
      {/if}
    </Button.Root>
  </div>

  <!-- Cleanup link: deep-links to the SessionsList on /app/settings where
       the user can revoke stale browser sessions, which is the canonical
       way to clean up inactive web devices. T-0203 / wave 20 (T-0132). -->
  <div
    data-testid="cleanup-inactive-devices"
    class="flex items-center justify-between gap-3 rounded-lg border border-amber-200/70 dark:border-amber-900/40 bg-amber-50/60 dark:bg-amber-950/20 px-4 py-3"
  >
    <div class="flex items-start gap-3 min-w-0">
      <ShieldAlert class="w-5 h-5 text-amber-600 dark:text-amber-400 flex-shrink-0 mt-0.5" aria-hidden="true" />
      <div class="min-w-0">
        <div class="text-sm font-semibold text-amber-900 dark:text-amber-200">
          Clean up inactive devices
        </div>
        <p class="text-xs text-amber-800/80 dark:text-amber-300/80">
          {#if inactiveCount > 0}
            {inactiveCount} device{inactiveCount === 1 ? '' : 's'} haven't checked in recently. Revoke their browser sessions on the Sessions tab.
          {:else}
            Review and revoke any browser sessions you no longer recognize on the Sessions tab.
          {/if}
        </p>
      </div>
    </div>
    <a
      href="/app/settings#sessions"
      class="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-md text-xs font-semibold bg-amber-600 hover:bg-amber-700 text-white transition-colors flex-shrink-0"
    >
      Manage sessions
      <ExternalLink class="w-3.5 h-3.5" aria-hidden="true" />
    </a>
  </div>

  {#if loading}
    <div class="flex items-center justify-center py-8">
      <Loader2 class="w-6 h-6 animate-spin text-muted-foreground" />
    </div>
  {:else if devices.length === 0}
    <div class="text-center py-8 border border-dashed border-border rounded-lg">
      <Bell class="w-10 h-10 text-muted-foreground mx-auto mb-3" />
      <p class="text-muted-foreground text-sm mb-1">No devices registered</p>
      <p class="text-muted-foreground text-xs">
        Register this device to receive push notifications for your alerts.
      </p>
    </div>
  {:else}
    <div class="space-y-3">
      {#each devices as device (device.id)}
        {@const DeviceIcon = getDeviceIcon(device)}
        <div class="flex items-center justify-between p-4 border border-border rounded-lg bg-card">
          <div class="flex items-center gap-3">
            <div class="p-2 rounded-lg bg-muted">
              <DeviceIcon class="w-5 h-5 text-muted-foreground" />
            </div>
            <div>
              <div class="flex items-center gap-2">
                <span class="font-medium text-foreground text-sm">
                  {getDeviceDisplayName(device)}
                </span>
                {#if device.isActive}
                  <Badge variant="default" class="text-xs">Active</Badge>
                {:else}
                  <Badge variant="secondary" class="text-xs">Inactive</Badge>
                {/if}
              </div>
              <div class="flex items-center gap-3 text-xs text-muted-foreground mt-0.5">
                <span>{getDevicePlatform(device)}</span>
                <span>Last seen: {formatLastSeen(device.lastSeenAt)}</span>
              </div>
            </div>
          </div>

          <div class="flex items-center gap-2">
            <Button.Root
              variant="ghost"
              size="sm"
              onclick={() => testNotification(device.id)}
              disabled={testingDeviceId === device.id}
              title="Send test notification"
            >
              {#if testingDeviceId === device.id}
                <Loader2 class="w-4 h-4 animate-spin" />
              {:else}
                <Send class="w-4 h-4" />
              {/if}
            </Button.Root>
            <Button.Root
              variant="ghost"
              size="sm"
              onclick={() => removeDevice(device)}
              disabled={removingDeviceId === device.id}
              title="Remove device"
              class="text-destructive hover:text-destructive"
            >
              {#if removingDeviceId === device.id}
                <Loader2 class="w-4 h-4 animate-spin" />
              {:else}
                <Trash2 class="w-4 h-4" />
              {/if}
            </Button.Root>
          </div>
        </div>
      {/each}
    </div>
  {/if}
</div>
