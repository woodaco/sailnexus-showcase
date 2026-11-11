<script lang="ts">
  import { Activity, Bell, Heart, Search } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import { cn } from '$lib/utils';
  import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
  import { formatLimit, isUnlimited } from '$lib/types/subscription';

  let usage = $derived(subscriptionStore.usage);

  // Free users have no billing period (the backend sends a default/min date),
  // so only render the "Resets …" label when there's a real future period.
  let hasBillingPeriod = $derived.by(() => {
    if (!usage?.periodEnd) return false;
    const end = new Date(usage.periodEnd);
    return !Number.isNaN(end.getTime()) && end.getFullYear() > 2000;
  });

  interface UsageItem {
    label: string;
    used: number;
    max: number;
    icon: typeof Activity;
    description: string;
  }

  let usageItems = $derived<UsageItem[]>([
    {
      label: 'Favorites',
      used: usage?.favoritesUsed || 0,
      max: usage?.maxFavorites || 0,
      icon: Heart,
      description: 'Saved favorite boats'
    },
    {
      label: 'Price Alerts',
      used: usage?.alertsUsed || 0,
      max: usage?.maxAlerts || 0,
      icon: Bell,
      description: 'Active price alerts'
    },
    {
      label: 'Saved Searches',
      used: usage?.savedSearchesUsed || 0,
      max: usage?.maxSavedSearches || 0,
      icon: Search,
      description: 'Saved search filters'
    }
    // Scrapers and API access are binary plan capabilities, not per-user
    // consumable quotas (no per-user scraper count, no API-call metering), so
    // they belong in the plan-feature list — not as usage bars. Rendering them
    // here showed every user a permanent "0 / 0 — Limit reached" because the
    // backend has no such usage data to send.
  ]);

  function getPercentage(used: number, max: number): number {
    if (isUnlimited(max)) return 0;
    if (max === 0) return 100;
    return Math.min(100, Math.round((used / max) * 100));
  }

  function getProgressColor(percentage: number): string {
    if (percentage >= 90) return 'bg-red-500';
    if (percentage >= 70) return 'bg-yellow-500';
    return 'bg-primary';
  }
</script>

<Card.Root>
  <Card.Header class="flex flex-row items-center justify-between space-y-0 pb-2">
    <div class="flex items-center gap-2">
      <Activity class="w-5 h-5 text-muted-foreground" />
      <Card.Title class="text-xl">Usage</Card.Title>
    </div>
    {#if hasBillingPeriod}
      <span class="text-sm text-muted-foreground">
        Resets {new Date(usage!.periodEnd).toLocaleDateString('en-US', { month: 'short', day: 'numeric' })}
      </span>
    {/if}
  </Card.Header>

  <Card.Content class="space-y-6">
    {#if subscriptionStore.loading.usage}
      <div class="space-y-4">
        {#each [1, 2, 3] as _}
          <div class="space-y-2">
            <div class="h-4 bg-muted rounded w-1/3 animate-pulse"></div>
            <div class="h-2 bg-muted rounded w-full animate-pulse"></div>
          </div>
        {/each}
      </div>
    {:else if subscriptionStore.errors.usage}
      <p class="text-sm text-muted-foreground text-center py-4">
        Unable to load usage data
      </p>
    {:else}
      {#each usageItems as item}
        {@const percentage = getPercentage(item.used, item.max)}
        {@const isItemUnlimited = isUnlimited(item.max)}
        <div class="space-y-2">
          <div class="flex items-center justify-between">
            <div class="flex items-center gap-2">
              <item.icon class="w-4 h-4 text-muted-foreground" />
              <span class="font-medium text-sm">{item.label}</span>
            </div>
            <span class="text-sm text-muted-foreground">
              {item.used.toLocaleString()}
              {#if !isItemUnlimited}
                / {formatLimit(item.max)}
              {:else}
                <span class="text-green-600">/ Unlimited</span>
              {/if}
            </span>
          </div>

          <!-- Progress Bar -->
          <div
            class="h-2 bg-muted rounded-full overflow-hidden"
            role="progressbar"
            aria-label="{item.label} usage"
            aria-valuenow={isItemUnlimited ? 0 : percentage}
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuetext={isItemUnlimited ? 'Unlimited' : `${percentage}% used`}
          >
            <div
              class={cn(
                "h-full rounded-full transition-all duration-300",
                isItemUnlimited ? "bg-green-500 w-0" : getProgressColor(percentage)
              )}
              style="width: {isItemUnlimited ? 0 : percentage}%"
            ></div>
          </div>

          {#if !isItemUnlimited && percentage >= 80}
            <p class="text-xs text-yellow-600">
              {percentage >= 100 ? 'Limit reached!' : `${100 - percentage}% remaining`}
              {#if percentage >= 90}
                - Consider upgrading your plan
              {/if}
            </p>
          {/if}
        </div>
      {/each}

      {#if usage?.usagePercentage !== undefined}
        <div class="pt-4 border-t">
          <div class="flex items-center justify-between text-sm">
            <span class="text-muted-foreground">Overall Usage</span>
            <span class={cn(
              "font-medium",
              usage.usagePercentage >= 90 ? "text-red-600" :
              usage.usagePercentage >= 70 ? "text-yellow-600" : "text-green-600"
            )}>
              {Math.round(usage.usagePercentage)}%
            </span>
          </div>
        </div>
      {/if}
    {/if}
  </Card.Content>
</Card.Root>
