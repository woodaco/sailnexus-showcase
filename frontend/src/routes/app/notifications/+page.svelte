<script lang="ts">
  import { onMount } from 'svelte';
  import { page } from '$app/stores';
  import { goto } from '$app/navigation';
  import {
    Bell,
    Mail,
    Smartphone,
    AlertTriangle,
    TrendingUp
  } from '@lucide/svelte';
  import { notificationStore } from '$lib/stores/notificationStore.svelte';
  import { notificationManagementStore } from '$lib/stores/notificationManagementStore.svelte';
  import * as Tabs from '$lib/components/ui/tabs';
  import { notifications } from '$lib/stores/toastStore.svelte';
  import type { NotificationSettings } from '$lib/stores/notificationStore.svelte';

  import InboxTab from './sections/InboxTab.svelte';
  import OverviewTab from './sections/OverviewTab.svelte';
  import PreferencesTab from './sections/PreferencesTab.svelte';
  import DeviceManager from '$lib/components/notifications/DeviceManager.svelte';

  let settings = $derived(notificationStore.settings);
  let isLoading = $state(false);
  let localSettings = $state<NotificationSettings | null>(null);

  // Handle tab query parameter for redirects from /app/alerts
  const validTabs = ['inbox', 'overview', 'price-alerts', 'devices', 'preferences'];
  let activeTab = $state('inbox');

  // Redirect price-alerts tab to dedicated /app/alerts page
  $effect(() => {
    const tabParam = $page.url.searchParams.get('tab');
    if (tabParam) {
      if (tabParam === 'price-alerts' || tabParam === 'alerts') {
        goto('/app/alerts');
        return;
      }
      if (validTabs.includes(tabParam)) {
        activeTab = tabParam;
      }
    }
  });

  // Tailwind class string repeated on every interactive Button.Root
  // in this page — keeps tap-feedback consistent.
  const BTN_PRESS_FX = 'active:scale-[0.97] transition-transform duration-150';

  // T-0210: estimate the next time an alert will be evaluated. The
  // backend runs the alert sweep on a fixed cadence (default ~15 min).
  // We render a best-effort label — the tooltip notes it is an estimate.
  const ALERT_SWEEP_INTERVAL_MS = 15 * 60 * 1000;

  function formatNextCheck(
    alert: { isActive: boolean; pausedUntil?: string | null; lastMatchedAt?: string | null; createdAt: string },
    isPaused: boolean
  ): string {
    if (isPaused) {
      const until = alert.pausedUntil ? new Date(alert.pausedUntil) : null;
      return until ? `paused until ${until.toLocaleString()}` : 'paused';
    }
    if (alert.isActive === false) {
      return 'disabled';
    }
    const anchor = alert.lastMatchedAt
      ? new Date(alert.lastMatchedAt).getTime()
      : new Date(alert.createdAt).getTime();
    const now = Date.now();
    let next = anchor + ALERT_SWEEP_INTERVAL_MS;
    if (Number.isNaN(next)) {
      next = now + ALERT_SWEEP_INTERVAL_MS;
    }
    while (next <= now) next += ALERT_SWEEP_INTERVAL_MS;
    const minutes = Math.max(1, Math.round((next - now) / 60000));
    if (minutes < 60) {
      return `in ~${minutes} min (${new Date(next).toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' })})`;
    }
    const hours = Math.round(minutes / 60);
    return `in ~${hours}h (${new Date(next).toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' })})`;
  }

  onMount(async () => {
    await Promise.all([
      notificationStore.initialize(),
      notificationManagementStore.loadAll()
    ]);
  });

  // Default settings to prevent undefined values for Switch components
  const defaultSettings = {
    emailPreferences: { enabled: false },
    pushPreferences: { enabled: false },
    emailFrequency: 'Daily',
    quietHoursStart: '22:00',
    quietHoursEnd: '08:00',
    timeZone: 'UTC'
  };

  $effect(() => {
    if (settings && !localSettings) {
      // Deep copy and merge with defaults to prevent undefined values for Switch bindings
      const merged: NotificationSettings = { ...defaultSettings, ...JSON.parse(JSON.stringify(settings)) };
      // Ensure nested objects also have defaults
      merged.emailPreferences = { ...defaultSettings.emailPreferences, ...merged.emailPreferences };
      merged.pushPreferences = { ...defaultSettings.pushPreferences, ...merged.pushPreferences };
      localSettings = merged;
    }
  });

  async function saveSettings() {
    if (!localSettings) return;
    isLoading = true;
    try {
      const success = await notificationStore.updateSettings(localSettings);
      if (success) {
        notifications.add({
          type: 'success',
          title: 'Settings Saved',
          message: 'Your notification preferences have been updated',
          duration: 3000
        });
      } else {
        throw new Error('Failed to save settings');
      }
    } catch (error) {
      notifications.add({
        type: 'error',
        title: 'Save Failed',
        message: 'Failed to save notification settings',
        duration: 5000
      });
    } finally {
      isLoading = false;
    }
  }

  const timeZones = [
    { value: 'UTC', label: 'UTC' },
    { value: 'America/New_York', label: 'Eastern Time' },
    { value: 'America/Chicago', label: 'Central Time' },
    { value: 'America/Denver', label: 'Mountain Time' },
    { value: 'America/Los_Angeles', label: 'Pacific Time' },
    { value: 'Europe/London', label: 'London' },
    { value: 'Europe/Paris', label: 'Paris' },
    { value: 'Asia/Tokyo', label: 'Tokyo' },
    { value: 'Australia/Sydney', label: 'Sydney' }
  ];

  const frequencyOptions = [
    { value: 'Immediate', label: 'Immediate' },
    { value: 'Hourly', label: 'Hourly' },
    { value: 'Daily', label: 'Daily' },
    { value: 'Weekly', label: 'Weekly' },
    { value: 'Never', label: 'Never' }
  ];

</script>

<svelte:head>
  <title>Notification Center — SailNexus</title>
</svelte:head>

<div class="container-content py-6" data-testid="notifications-page">
  <div class="flex items-center justify-between mb-6">
    <div class="flex items-center space-x-3">
      <Bell class="h-8 w-8 text-primary" />
      <div>
        <h1 class="text-3xl font-bold">Notification Center</h1>
        <p class="text-muted-foreground">Comprehensive notification and alert management</p>
      </div>
    </div>
    
    <!-- Quick Stats -->
    <div class="hidden lg:flex items-center space-x-4">
      <div class="text-center" data-testid="notifications-stat-active">
        <div class="text-2xl font-bold text-primary">{notificationManagementStore.activePriceAlerts.length}</div>
        <div class="text-sm text-muted-foreground">Active Alerts</div>
      </div>
      <div class="text-center">
        <div class="text-2xl font-bold text-green-600">{notificationManagementStore.activeDevices.length}</div>
        <div class="text-sm text-muted-foreground">Devices</div>
      </div>
    </div>
  </div>

  <Tabs.Root bind:value={activeTab} onValueChange={(v) => { activeTab = v; if (v === 'price-alerts') goto('/app/alerts'); }} class="w-full">
    <Tabs.List class="grid w-full grid-cols-2 lg:grid-cols-5">
      <Tabs.Trigger value="inbox" class="flex items-center space-x-2 hover:scale-[1.02] active:scale-[0.98] transition-all duration-200" data-testid="notifications-tab-inbox">
        <Bell class="h-4 w-4" />
        <span class="hidden sm:inline">Inbox</span>
      </Tabs.Trigger>
      <Tabs.Trigger value="overview" class="flex items-center space-x-2 hover:scale-[1.02] active:scale-[0.98] transition-all duration-200" data-testid="notifications-tab-overview">
        <TrendingUp class="h-4 w-4" />
        <span class="hidden sm:inline">Overview</span>
      </Tabs.Trigger>
      <Tabs.Trigger value="price-alerts" class="flex items-center space-x-2 hover:scale-[1.02] active:scale-[0.98] transition-all duration-200" data-testid="notifications-tab-alerts">
        <AlertTriangle class="h-4 w-4" />
        <span class="hidden sm:inline">Alerts</span>
      </Tabs.Trigger>
      <Tabs.Trigger value="devices" class="flex items-center space-x-2 hover:scale-[1.02] active:scale-[0.98] transition-all duration-200" data-testid="notifications-tab-devices">
        <Smartphone class="h-4 w-4" />
        <span class="hidden sm:inline">Devices</span>
      </Tabs.Trigger>
      <Tabs.Trigger value="preferences" class="flex items-center space-x-2 hover:scale-[1.02] active:scale-[0.98] transition-all duration-200" data-testid="notifications-tab-preferences">
        <Mail class="h-4 w-4" />
        <span class="hidden sm:inline">Preferences</span>
      </Tabs.Trigger>
    </Tabs.List>

    {#if activeTab === 'inbox'}
      <div class="mt-6">
        <InboxTab />
      </div>
    {/if}

    {#if activeTab === 'overview'}
      <OverviewTab
        priceAlerts={notificationManagementStore.priceAlerts || []}
        btnPressFx={BTN_PRESS_FX}
        {formatNextCheck}
        onManageAlerts={() => goto('/app/alerts')}
        onAddDevice={() => (activeTab = 'devices')}
      />
    {/if}

    <!-- Price Alerts Tab (redirects to dedicated /app/alerts page) -->
    {#if activeTab === 'price-alerts'}
    <div class="mt-6">
      <div class="flex items-center justify-center h-48 text-muted-foreground">
        <p>Redirecting to Price Alerts...</p>
      </div>
    </div>
    {/if}

    {#if activeTab === 'devices'}
      <div class="mt-6">
        <DeviceManager />
      </div>
    {/if}

    {#if activeTab === 'preferences'}
      <PreferencesTab
        bind:localSettings
        {isLoading}
        btnPressFx={BTN_PRESS_FX}
        {frequencyOptions}
        {timeZones}
        onSave={saveSettings}
      />
    {/if}
  </Tabs.Root>
</div>