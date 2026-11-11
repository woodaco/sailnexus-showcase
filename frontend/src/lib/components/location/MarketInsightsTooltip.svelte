<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { 
    TrendingUp, 
    TrendingDown, 
    Activity, 
    DollarSign, 
    Clock, 
    Users, 
    Target,
    Info,
    AlertCircle,
    CheckCircle,
    Zap
  } from '@lucide/svelte';
  import { onMount } from 'svelte';
  import { page } from '$app/stores';
  import { authStore } from '$lib/stores/authStore.svelte';
  import { Lock } from '@lucide/svelte';
  import apiService from '$lib/services/apiService';
  import type { MarketHotspotDto, LocationScoreDto } from '$lib/types/locationIntelligence';
  import * as Tooltip from '$lib/components/ui/tooltip';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
  import { cn } from '$lib/utils';
  import { formatPrice } from '$lib/types/boat';

  interface Props {
    boatId?: number;
    location?: string;
    marketData?: MarketHotspotDto;
    locationScore?: LocationScoreDto;
    side?: 'top' | 'bottom' | 'left' | 'right';
    compact?: boolean;
    /**
     * When true, this tooltip will NEVER fire its own `getLocationScores`
     * fallback. Pass `true` from list/grid contexts where a parent has
     * already batched the score fetch — even when `locationScore` arrives
     * a tick later than mount, the batched parent owns delivery. Fixes
     * T-0451 D (27 single-id POSTs per page load).
     */
    disableFallbackFetch?: boolean;
    children?: import('svelte').Snippet;
  }

  let {
    boatId,
    location = '',
    marketData,
    locationScore,
    side = 'top',
    compact = false,
    disableFallbackFetch = false,
    children
  }: Props = $props();

  let insights = $state<{ market?: MarketHotspotDto; score?: LocationScoreDto } | null>(null);
  let isLoading = $state(false);
  let error = $state<string | null>(null);

  // Per-row fallback delay. Listing pages mount ~50 of these tooltips
  // before their parent's batch `getLocationScores([...])` $effect resolves;
  // an immediate per-row fetch races the parent and produces an N+1 wave
  // of single-id POSTs. Defer just long enough for the parent batch to
  // populate the `locationScore` prop, which short-circuits the fallback
  // entirely (W1F P2-2).
  const PARENT_BATCH_SETTLE_MS = 250;

  // Track score arrival from props so the deferred fallback can short-circuit.
  let parentScoreArrived = $state(false);
  $effect(() => {
    if (marketData || locationScore) {
      insights = { market: marketData, score: locationScore };
      parentScoreArrived = true;
    }
  });

  // Per T-0395: gate auth-required fallback fetch on `authStore.isAuthenticated`.
  // Unauthenticated viewers on public /boat-listings see a locked CTA in the
  // tooltip body instead of firing one 401 per card.
  let isAuthed = $derived(authStore.isAuthenticated);
  let loginHref = $derived.by(() => {
    const currentPath = $page?.url?.pathname ?? '/boat-listings';
    return `/login?returnUrl=${encodeURIComponent(currentPath)}`;
  });

  onMount(() => {
    if (marketData || locationScore) {
      // Already arrived synchronously — done.
      return;
    }
    if (!boatId && !location) return;
    // Endpoint requires auth — skip the fallback when anonymous so listing
    // pages don't fire one 401 per card. The tooltip body renders a locked
    // CTA instead (see template below).
    if (!isAuthed) return;
    // T-0451 D: hard skip when the parent context owns batching. The list
    // page hoists `getLocationScores` to a single call across the whole
    // page of results; the per-row fallback was a foot-gun that fired 27x
    // when the batch lost the race against this 250ms timer.
    if (disableFallbackFetch) return;

    const timer = setTimeout(() => {
      if (parentScoreArrived) return; // parent batch landed in time
      void loadInsights();
    }, PARENT_BATCH_SETTLE_MS);

    return () => clearTimeout(timer);
  });

  async function loadInsights() {
    if (!boatId && !location) return;
    
    isLoading = true;
    error = null;

    try {
      const promises = [];
      
      if (boatId) {
        promises.push(
          apiService.getLocationScores([boatId]).then((res) => ({
            success: res.success,
            data: res.data ? res.data[boatId] : undefined,
            error: res.error,
          }))
        );
      }

      if (location || boatId) {
        // In a real implementation, we'd have a market data endpoint by location
        // For now, we'll simulate it
        promises.push(Promise.resolve({ success: true, data: null }));
      }

      const results = await Promise.allSettled(promises);
      
      let scoreData = null;
      let marketDataResult = null;

      if (results[0] && results[0].status === 'fulfilled') {
        const response = results[0].value;
        if (response.success && response.data) {
          scoreData = response.data;
        }
      }

      insights = { 
        score: scoreData || undefined, 
        market: marketDataResult || undefined 
      };

    } catch (err) {
      logger.error('Error loading market insights:', err);
      error = err instanceof Error ? err.message : 'Failed to load insights';
    } finally {
      isLoading = false;
    }
  }

  function getMarketTypeIcon(marketType: string) {
    switch (marketType?.toLowerCase()) {
      case 'hot market': return TrendingUp;
      case 'balanced market': return Activity;
      case 'buyer\'s market': return TrendingDown;
      default: return Target;
    }
  }

  function getMarketTypeColor(marketType: string): string {
    switch (marketType?.toLowerCase()) {
      case 'hot market': return 'text-red-600 bg-red-100 dark:text-red-400 dark:bg-red-950';
      case 'balanced market': return 'text-yellow-600 bg-yellow-100 dark:text-yellow-400 dark:bg-yellow-950';
      case 'buyer\'s market': return 'text-green-600 bg-green-100 dark:text-green-400 dark:bg-green-950';
      default: return 'text-gray-600 bg-gray-100 dark:text-gray-400 dark:bg-gray-950';
    }
  }

  function getScoreColor(score: number): string {
    if (score >= 80) return 'text-green-600';
    if (score >= 60) return 'text-blue-600';
    if (score >= 40) return 'text-yellow-600';
    return 'text-red-600';
  }

  function getScoreBadgeText(score: number): string {
    if (score >= 80) return 'Excellent';
    if (score >= 60) return 'Good';
    if (score >= 40) return 'Fair';
    return 'Poor';
  }
</script>

<Tooltip.Root>
  <Tooltip.Trigger>
    <div>
      {@render children?.()}
    </div>
  </Tooltip.Trigger>
  <Tooltip.Content {side} class="max-w-sm p-0 bg-card border border-border shadow-lg rounded-lg overflow-hidden">
    {#if !isAuthed && !insights?.market && !insights?.score}
      <!-- T-0395: locked CTA for unauthenticated viewers on public /boat-listings. -->
      <a
        href={loginHref}
        class="flex items-start gap-2 p-4 bg-blue-50/60 dark:bg-blue-950/30 hover:bg-blue-100/60 dark:hover:bg-blue-950/50 transition-colors no-underline"
        data-testid="market-insights-locked-cta"
      >
        <Lock class="w-4 h-4 text-blue-600 dark:text-blue-400 mt-0.5 flex-shrink-0" />
        <div class="text-xs text-blue-700 dark:text-blue-300">
          <div class="font-medium">Sign in to see how this boat scores for your home port.</div>
          <div class="text-blue-600/80 dark:text-blue-400/80 mt-0.5">Free account · 30 seconds.</div>
        </div>
      </a>
    {:else if isLoading}
      <div class="p-4 flex items-center gap-2">
        <LoadingSpinner size="sm" />
        <span class="text-sm">Loading insights...</span>
      </div>
    {:else if error}
      <div class="p-4">
        <div class="flex items-center gap-2 text-red-600 mb-1">
          <AlertCircle class="w-4 h-4" />
          <span class="text-sm font-medium">Error</span>
        </div>
        <p class="text-xs text-red-500">{error}</p>
      </div>
    {:else if !insights?.market && !insights?.score}
      <div class="p-4 text-center">
        <Info class="w-8 h-8 text-gray-400 mx-auto mb-2" />
        <p class="text-sm text-gray-600">No market insights available</p>
      </div>
    {:else}
      <div class="divide-y divide-gray-100">
        <!-- Header -->
        <div class="p-3 bg-gradient-to-r from-blue-50 to-indigo-50">
          <div class="flex items-center gap-2">
            <Zap class="w-4 h-4 text-blue-600" />
            <span class="font-semibold text-blue-900">Market Intelligence</span>
          </div>
          {#if location}
            <p class="text-sm text-blue-700 mt-1">{location}</p>
          {/if}
        </div>

        <!-- Location Score Section -->
        {#if insights?.score}
          <div class="p-3 space-y-2">
            <div class="flex items-center justify-between">
              <span class="text-sm font-medium">Location Score</span>
              <div class="flex items-center gap-2">
                <span class={cn("font-bold", getScoreColor(insights.score.overallScore))}>
                  {Math.round(insights.score.overallScore)}
                </span>
                <Badge class={cn("text-xs px-2 py-0.5", getScoreColor(insights.score.overallScore))}>
                  {getScoreBadgeText(insights.score.overallScore)}
                </Badge>
              </div>
            </div>

            {#if !compact}
              <!-- Score Breakdown -->
              <div class="grid grid-cols-2 gap-2 text-xs">
                <div class="flex justify-between">
                  <span class="text-gray-600">Demand:</span>
                  <span class="font-medium">{Math.round(insights.score.demandScore)}</span>
                </div>
                <div class="flex justify-between">
                  <span class="text-gray-600">Access:</span>
                  <span class="font-medium">{Math.round(insights.score.accessibilityScore)}</span>
                </div>
                <div class="flex justify-between">
                  <span class="text-gray-600">Competition:</span>
                  <span class="font-medium">{Math.round(insights.score.competitionScore || 0)}</span>
                </div>
                <div class="flex justify-between">
                  <span class="text-gray-600">Economic:</span>
                  <span class="font-medium">{Math.round(insights.score.economicScore || 0)}</span>
                </div>
              </div>
            {/if}

            <!-- Primary Strength -->
            {#if insights.score.primaryFactors && insights.score.primaryFactors.length > 0}
              <div class="flex items-start gap-2">
                <CheckCircle class="w-3 h-3 text-green-500 mt-0.5 flex-shrink-0" />
                <span class="text-xs text-green-700">
                  {insights.score.primaryFactors[0]}
                </span>
              </div>
            {/if}
          </div>
        {/if}

        <!-- Market Data Section -->
        {#if insights?.market}
          {@const MarketIcon = getMarketTypeIcon(insights.market.marketType || 'Mixed')}
          <div class="p-3 space-y-2">
            <div class="flex items-center justify-between">
              <span class="text-sm font-medium">Market Type</span>
              <div class="flex items-center gap-2">
                <MarketIcon class="w-4 h-4" />
                <Badge class={cn("text-xs px-2 py-0.5", getMarketTypeColor(insights.market.marketType || 'Mixed'))}>
                  {insights.market.marketType || 'Mixed'}
                </Badge>
              </div>
            </div>

            {#if !compact}
              <!-- Market Metrics -->
              <div class="grid grid-cols-2 gap-2 text-xs">
                <div class="flex justify-between">
                  <span class="text-gray-600">Activity:</span>
                  <span class="font-medium">{insights.market.activityLevel}/10</span>
                </div>
                <div class="flex justify-between">
                  <span class="text-gray-600">Listings:</span>
                  <span class="font-medium">{insights.market.totalListings}</span>
                </div>
                <div class="flex justify-between">
                  <span class="text-gray-600">Avg Price:</span>
                  <span class="font-medium">{formatPrice(insights.market.averagePrice)}</span>
                </div>
                {#if insights.market.priceChange}
                  <div class="flex justify-between">
                    <span class="text-gray-600">Price Change:</span>
                    <span class={cn(
                      "font-medium",
                      insights.market.priceChange > 0 ? "text-red-600" : "text-green-600"
                    )}>
                      {insights.market.priceChange > 0 ? '+' : ''}{insights.market.priceChange.toFixed(1)}%
                    </span>
                  </div>
                {/if}
              </div>
            {/if}

            <!-- Market Insight -->
            {#if insights.market.insights && insights.market.insights.length > 0}
              <div class="flex items-start gap-2">
                <Info class="w-3 h-3 text-blue-500 mt-0.5 flex-shrink-0" />
                <span class="text-xs text-blue-700">
                  {insights.market.insights[0]}
                </span>
              </div>
            {/if}
          </div>
        {/if}

        <!-- Quick Actions -->
        <div class="p-3 bg-muted">
          <div class="grid grid-cols-2 gap-2 text-xs">
            <!-- Market Activity Indicator -->
            <div class="flex items-center gap-1">
              <Activity class="w-3 h-3 text-gray-500" />
              <span class="text-gray-600">
                {#if insights?.score?.marketActivity}
                  {insights.score.marketActivity}
                {:else if insights?.market?.activityLevel}
                  Activity: {insights.market.activityLevel}/10
                {:else}
                  Market data
                {/if}
              </span>
            </div>

            <!-- Travel Time Indicator -->
            <div class="flex items-center gap-1">
              <Clock class="w-3 h-3 text-gray-500" />
              <span class="text-gray-600">
                {#if insights?.score?.travelTime}
                  {insights.score.travelTime}
                {:else}
                  Travel info
                {/if}
              </span>
            </div>
          </div>

          <!-- Recommendation -->
          {#if insights?.score?.recommendations && insights.score.recommendations.length > 0}
            <div class="mt-2 pt-2 border-t border-border">
              <div class="flex items-start gap-2">
                <Target class="w-3 h-3 text-orange-500 mt-0.5 flex-shrink-0" />
                <span class="text-xs text-orange-700">
                  {insights.score.recommendations[0]}
                </span>
              </div>
            </div>
          {/if}
        </div>
      </div>
    {/if}
  </Tooltip.Content>
</Tooltip.Root>