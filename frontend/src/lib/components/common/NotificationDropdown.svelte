<script lang="ts">
  import {
    Bell,
    BellRing,
    CheckCircle,
    AlertCircle,
    Info,
    Settings,
    Check
  } from '@lucide/svelte';
  import { goto } from '$app/navigation';
  import { notificationStore, type InAppNotification } from '../../stores/notificationStore.svelte';
  import { cn } from '$lib/utils';
  import * as Button from '$lib/components/ui/button';
  import { buttonVariants } from '$lib/components/ui/button';
  import * as DropdownMenu from '$lib/components/ui/dropdown-menu';
  import { formatDistanceToNow } from 'date-fns';
  import { onMount } from 'svelte';

  let isOpen = $state(false);
  let browserNotificationPermission = $state('default');

  let unreadCount = $derived(notificationStore.unreadCount);
  let notifications = $derived(notificationStore.notifications);
  
  onMount(() => {
    // Check browser notification permission status
    if ('Notification' in window) {
      browserNotificationPermission = Notification.permission;
    }
  });

  async function handleNotificationClick(notification: InAppNotification) {
    // Persist the mark-as-read server-side (POST /api/notifications/{id}/mark-read),
    // then follow the deep link. The store updates the local row on success.
    const id = typeof notification.id === 'number'
      ? notification.id
      : parseInt(String(notification.id), 10);
    await notificationStore.markRead(id);
    if (notification.actionUrl) {
      // Internal deep links (the backend guards actionUrl to /app/...) go through
      // SvelteKit goto() so navigation stays in the SPA (no full reload / state loss).
      if (notification.actionUrl.startsWith('/')) {
        void goto(notification.actionUrl);
      } else {
        window.location.href = notification.actionUrl;
      }
    }
  }

  async function markAllAsRead() {
    // Single bulk request (POST /api/notifications/mark-all-read) instead of
    // one mark-read POST per unread row.
    await notificationStore.markAllRead();
  }

  async function requestBrowserNotifications() {
    const granted = await notificationStore.requestNotificationPermission();
    if (granted) {
      browserNotificationPermission = 'granted';
    }
  }

  function getIcon(type: string) {
    switch (type) {
      case 'success':
        return CheckCircle;
      case 'error':
      case 'critical':
        return AlertCircle;
      case 'warning':
        return AlertCircle;
      default:
        return Info;
    }
  }

  function getSeverityColor(severity: string) {
    switch (severity) {
      // Canonical inbox severities (NotificationSeverity.cs): Urgent | Notable | Info.
      case 'Urgent':
      case 'Critical': // legacy admin/scraper pushes
        return 'text-red-600 dark:text-red-400';
      case 'Notable':
      case 'High': // legacy
        return 'text-orange-600 dark:text-orange-400';
      case 'Info':
        return 'text-blue-600 dark:text-blue-400';
      default:
        return 'text-neutral-600 dark:text-neutral-400';
    }
  }
</script>

<DropdownMenu.Root bind:open={isOpen}>
  <!--
    T-0437: bits-ui's DropdownMenu.Trigger already renders an interactive
    <button>. Styling the trigger directly with buttonVariants — rather
    than nesting <Button.Root> inside (or trying to merge it in via the
    `child` snippet, which proved fragile through our wrapper layer) —
    leaves exactly ONE interactive element, fixing the axe-core
    "nested-interactive" serious WCAG 2.0 AA failure.
  -->
  <DropdownMenu.Trigger
    aria-label="Notifications"
    class={cn(buttonVariants({ variant: 'ghost', size: 'sm' }), 'relative h-9 w-9 p-0')}
  >
    {#if unreadCount > 0}
      <BellRing class="h-5 w-5" />
      <span class="absolute -top-1 -right-1 h-5 w-5 rounded-full bg-red-500 text-xs font-medium text-white flex items-center justify-center">
        {unreadCount > 99 ? '99+' : unreadCount}
      </span>
    {:else}
      <Bell class="h-5 w-5" />
    {/if}
    <span class="sr-only">Notifications</span>
  </DropdownMenu.Trigger>

  <DropdownMenu.Content class="w-96 p-0 shadow-2xl border-2 border-ocean-100 dark:border-ocean-800 bg-gradient-to-br from-white/95 to-ocean-50/80 dark:from-neutral-900/95 dark:to-ocean-950/80 backdrop-blur-md" align="end">
    <div class="flex items-center justify-between border-b-2 border-ocean-200 dark:border-ocean-800 px-6 py-4 bg-gradient-to-r from-ocean-50/90 to-aqua-50/90 dark:from-ocean-950/90 dark:to-aqua-950/90">
      <div>
        <h3 class="text-lg font-bold bg-gradient-to-r from-ocean-700 to-aqua-700 bg-clip-text text-transparent">Notifications</h3>
        <p class="text-xs text-muted-foreground mt-0.5">Stay updated with your scraper activities</p>
      </div>
      {#if unreadCount > 0}
        <Button.Root
          variant="ghost"
          size="sm"
          onclick={markAllAsRead}
          class="h-auto p-2 text-xs bg-ocean-100 hover:bg-ocean-200 text-ocean-700 rounded-lg font-medium"
        >
          <Check class="h-3 w-3 mr-1" />
          Mark all read
        </Button.Root>
      {/if}
    </div>

    <div class="max-h-96 overflow-y-auto">
      {#if notifications.length === 0}
        <div class="flex flex-col items-center justify-center py-12 text-center">
          <div class="relative mb-4">
            <div class="absolute inset-0 bg-ocean-100 dark:bg-ocean-900 rounded-full opacity-20 animate-ping"></div>
            <Bell class="h-12 w-12 text-ocean-400 relative z-10" />
          </div>
          <h4 class="font-semibold text-foreground mb-1">All caught up!</h4>
          <p class="text-sm text-muted-foreground">No new notifications to review</p>
        </div>
      {:else}
        {#each notifications as notification}
          {@const IconComponent = getIcon(notification.severity?.toLowerCase() || 'info')}
          <button type="button"
            class={cn(
              "w-full text-left border-b border-ocean-100/50 dark:border-ocean-800/50 last:border-0 p-4 hover:bg-gradient-to-r hover:from-ocean-50/80 hover:to-aqua-50/80 dark:hover:from-ocean-950/80 dark:hover:to-aqua-950/80 cursor-pointer transition-all duration-200 group",
              !notification.isRead && "bg-gradient-to-r from-blue-50/90 to-ocean-50/90 dark:from-blue-950/70 dark:to-ocean-950/70 border-l-4 border-l-ocean-500"
            )}
            onclick={() => handleNotificationClick(notification)}
            aria-label="View notification: {notification.title}"
          >
            <div class="flex items-start space-x-3">
              <div class="flex-shrink-0 relative">
                <div class="p-2 rounded-lg bg-gradient-to-br from-muted/30 to-muted/50 group-hover:from-ocean-100 group-hover:to-aqua-100 dark:group-hover:from-ocean-900 dark:group-hover:to-aqua-900 transition-all">
                  <IconComponent class={cn("h-4 w-4", getSeverityColor(notification.severity))} />
                </div>
              </div>
              
              <div class="flex-1 min-w-0">
                <div class="flex items-center justify-between">
                  <h4 class={cn(
                    "text-sm font-medium truncate group-hover:text-ocean-700 dark:group-hover:text-ocean-300 transition-colors",
                    !notification.isRead && "font-bold"
                  )}>
                    {notification.title}
                  </h4>
                  <div class="flex items-center space-x-2">
                    {#if !notification.isRead}
                      <div class="h-2 w-2 bg-ocean-500 rounded-full animate-pulse"></div>
                    {/if}
                    <span class="text-xs text-muted-foreground font-medium">
                      {formatDistanceToNow(new Date(notification.createdAt), { addSuffix: true })}
                    </span>
                  </div>
                </div>
                
                <p class="text-sm text-muted-foreground mt-1.5 line-clamp-2 group-hover:text-foreground/80 transition-colors">
                  {notification.message}
                </p>
                
                {#if notification.category}
                  <span class="inline-block px-2 py-1 mt-2 text-xs bg-gradient-to-r from-ocean-100 to-aqua-100 text-ocean-700 rounded-lg font-medium">
                    {notification.category}
                  </span>
                {/if}
              </div>
            </div>
          </button>
        {/each}
      {/if}
    </div>

    <div class="border-t-2 border-ocean-200 dark:border-ocean-800 px-4 py-3 bg-gradient-to-r from-muted/60 to-muted/80 space-y-2">
      {#if browserNotificationPermission === 'default'}
        <Button.Root
          variant="ghost"
          size="sm"
          class="w-full justify-start text-xs hover:bg-blue-100 dark:hover:bg-blue-900 text-blue-700 dark:text-blue-300 font-medium rounded-lg"
          onclick={requestBrowserNotifications}
        >
          <BellRing class="h-4 w-4 mr-2" />
          Enable Browser Notifications
        </Button.Root>
      {/if}
      
      <Button.Root
        variant="ghost"
        size="sm"
        class="w-full justify-start text-xs hover:bg-ocean-100 dark:hover:bg-ocean-900 text-ocean-700 dark:text-ocean-300 font-medium rounded-lg"
        onclick={() => goto('/app/notifications')}
      >
        <Settings class="h-4 w-4 mr-2" />
        View All & Settings
      </Button.Root>
    </div>
  </DropdownMenu.Content>
</DropdownMenu.Root>

<style>
  .line-clamp-2 {
    display: -webkit-box;
    -webkit-line-clamp: 2;
    line-clamp: 2;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }
</style>