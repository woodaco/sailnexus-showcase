<script lang="ts">
  import { goto } from '$app/navigation';
  import { formatDistanceToNow } from 'date-fns';
  import { Bell, CheckCircle, AlertCircle, Info, CheckCheck, Loader2 } from '@lucide/svelte';
  import { cn } from '$lib/utils';
  import * as Button from '$lib/components/ui/button';
  import { notificationStore, type InAppNotification } from '$lib/stores/notificationStore.svelte';

  let markingAll = $state(false);

  const notifications = $derived(notificationStore.notifications);
  const unreadCount = $derived(notificationStore.unreadCount);

  function getIcon(severity: string) {
    switch (severity) {
      case 'Urgent':
      case 'Critical':
        return AlertCircle;
      case 'Notable':
      case 'High':
        return AlertCircle;
      case 'Info':
        return Info;
      default:
        return CheckCircle;
    }
  }

  function getSeverityColor(severity: string): string {
    switch (severity) {
      // Canonical inbox severities (NotificationSeverity.cs): Urgent | Notable | Info.
      case 'Urgent':
      case 'Critical':
        return 'text-red-600 dark:text-red-400';
      case 'Notable':
      case 'High':
        return 'text-orange-600 dark:text-orange-400';
      case 'Info':
        return 'text-blue-600 dark:text-blue-400';
      default:
        return 'text-neutral-600 dark:text-neutral-400';
    }
  }

  async function handleClick(notification: InAppNotification) {
    const id =
      typeof notification.id === 'number' ? notification.id : parseInt(String(notification.id), 10);
    await notificationStore.markRead(id);
    if (notification.actionUrl) {
      if (notification.actionUrl.startsWith('/')) {
        void goto(notification.actionUrl);
      } else {
        window.location.href = notification.actionUrl;
      }
    }
  }

  async function markAllRead() {
    if (markingAll || unreadCount === 0) return;
    markingAll = true;
    try {
      await notificationStore.markAllRead();
    } finally {
      markingAll = false;
    }
  }

  async function loadMore() {
    await notificationStore.loadMoreInbox();
  }
</script>

<div class="space-y-4" data-testid="notifications-inbox">
  <div class="flex items-center justify-between">
    <div>
      <h2 class="text-lg font-semibold text-neutral-900 dark:text-white">Notification History</h2>
      <p class="text-sm text-muted-foreground">
        {#if notificationStore.inboxTotal > 0}
          {notificationStore.inboxTotal} total{unreadCount > 0 ? ` · ${unreadCount} unread` : ''}
        {:else}
          Your recent alerts and updates
        {/if}
      </p>
    </div>
    {#if unreadCount > 0}
      <Button.Root variant="outline" size="sm" onclick={markAllRead} disabled={markingAll}>
        {#if markingAll}
          <Loader2 class="w-4 h-4 mr-1.5 animate-spin" />
        {:else}
          <CheckCheck class="w-4 h-4 mr-1.5" />
        {/if}
        Mark all read
      </Button.Root>
    {/if}
  </div>

  {#if notifications.length === 0}
    <div class="flex flex-col items-center justify-center py-16 text-center">
      <Bell class="w-10 h-10 text-muted-foreground/40 mb-3" />
      <p class="text-sm font-medium text-neutral-700 dark:text-neutral-300">No notifications yet</p>
      <p class="text-sm text-muted-foreground">
        Alerts about your watched boats and saved searches will show up here.
      </p>
    </div>
  {:else}
    <ul class="divide-y divide-border rounded-lg border border-border overflow-hidden">
      {#each notifications as notification (notification.id)}
        {@const IconComponent = getIcon(notification.severity)}
        <li>
          <button
            type="button"
            onclick={() => handleClick(notification)}
            class={cn(
              'w-full flex items-start gap-3 px-4 py-3 text-left transition-colors hover:bg-muted/50',
              !notification.isRead && 'bg-blue-50/60 dark:bg-blue-950/30'
            )}
            aria-label="View notification: {notification.title}"
          >
            <IconComponent class={cn('w-5 h-5 mt-0.5 flex-shrink-0', getSeverityColor(notification.severity))} />
            <div class="min-w-0 flex-1">
              <div class="flex items-center gap-2">
                <p class={cn('text-sm truncate', !notification.isRead ? 'font-semibold' : 'font-medium')}>
                  {notification.title}
                </p>
                {#if !notification.isRead}
                  <span class="w-2 h-2 rounded-full bg-ocean-500 flex-shrink-0" aria-label="Unread"></span>
                {/if}
              </div>
              {#if notification.message}
                <p class="text-sm text-muted-foreground line-clamp-2">{notification.message}</p>
              {/if}
              <p class="text-xs text-muted-foreground mt-0.5">
                {formatDistanceToNow(new Date(notification.createdAt), { addSuffix: true })}
              </p>
            </div>
          </button>
        </li>
      {/each}
    </ul>

    {#if notificationStore.inboxHasMore}
      <div class="flex justify-center">
        <Button.Root
          variant="outline"
          size="sm"
          onclick={loadMore}
          disabled={notificationStore.inboxLoadingMore}
          data-testid="inbox-load-more"
        >
          {#if notificationStore.inboxLoadingMore}
            <Loader2 class="w-4 h-4 mr-1.5 animate-spin" />
            Loading…
          {:else}
            Load more
          {/if}
        </Button.Root>
      </div>
    {/if}
  {/if}
</div>
