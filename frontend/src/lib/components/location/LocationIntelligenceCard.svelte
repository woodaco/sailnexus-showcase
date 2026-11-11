<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import {
    MapPin,
    TrendingUp,
    DollarSign,
    Clock,
    Navigation,
    Target,
    Zap,
    ArrowRight,
    Info,
    AlertCircle,
    CheckCircle,
    Eye,
    Route,
    Lock
  } from '@lucide/svelte';
  import { onMount } from 'svelte';
  import { page } from '$app/stores';
  import { authStore } from '$lib/stores/authStore.svelte';
  import apiService, { type ApiResponse } from '$lib/services/apiService';
  import type { LocationScoreDto, TravelAnalysisDto } from '$lib/types/locationIntelligence';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import * as Tooltip from '$lib/components/ui/tooltip';
  import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
  import { cn } from '$lib/utils';
  import { formatPrice } from '$lib/types/boat';

  interface Props {
    boatId: number;
    boatLocation?: string;
    boatPrice?: number;
    userLatitude?: number;
    userLongitude?: number;
    showTravelCost?: boolean;
    showLocationScore?: boolean;
    showMarketInsights?: boolean;
    compact?: boolean;
    onClick?: () => void;
    /**
     * Optional pre-fetched location score. When supplied (typically by a
     * parent that batched `getLocationScores` across many rows), this
     * component skips its own per-row score fetch. The travel analysis
     * call is still made on-mount because that endpoint is per-boat.
     */
    locationScore?: LocationScoreDto;
    /**
     * When true, this card will NEVER fire its own `getLocationScores`
     * fallback even if `locationScore` hasn't arrived yet. Pass `true`
     * from list/grid contexts where a parent batched the fetch.
     * Fixes T-0451 D (27 single-id POSTs per page load).
     */
    disableFallbackFetch?: boolean;
  }

  let {
    boatId,
    boatLocation = '',
    boatPrice = 0,
    userLatitude,
    userLongitude,
    showTravelCost = true,
    showLocationScore = true,
    showMarketInsights = true,
    compact = false,
    onClick,
    locationScore: locationScoreProp,
    disableFallbackFetch = false
  }: Props = $props();

  let locationScore = $state<LocationScoreDto | null>(null);
  let travelAnalysis = $state<TravelAnalysisDto | null>(null);
  let isLoading = $state(false);
  let error = $state<string | null>(null);

  // Mirror parent-supplied score into local state so downstream rendering
  // logic stays uniform whether the score came from a hoisted batch fetch
  // or an in-component fetch.
  $effect(() => {
    if (locationScoreProp !== undefined) {
      locationScore = locationScoreProp;
    }
  });

  // Per T-0395: location-intelligence endpoints require auth, so unauthenticated
  // viewers on public `/boat-listings` must NOT trigger any fetches — they see a
  // locked CTA instead. Gate on `authStore.isAuthenticated` (the canonical SPA
  // auth signal) rather than reading the raw localStorage token directly.
  let isAuthed = $derived(authStore.isAuthenticated);
  let loginHref = $derived.by(() => {
    const currentPath = $page?.url?.pathname ?? '/boat-listings';
    return `/login?returnUrl=${encodeURIComponent(currentPath)}`;
  });

  onMount(() => {
    if (boatId && isAuthed) {
      loadLocationIntelligence();
    }
  });

  async function loadLocationIntelligence() {
    isLoading = true;
    error = null;

    try {
      const promises: Promise<ApiResponse<LocationScoreDto> | ApiResponse<TravelAnalysisDto>>[] = [];

      // Only fetch score when parent didn't already provide one. Parents
      // rendering this card inside a list/grid loop should hoist the
      // `getLocationScores` call to a single batch and pass the result
      // via the `locationScore` prop. `disableFallbackFetch` is a hard
      // off-switch for list contexts where the parent owns batching
      // (T-0451 D).
      const scoreAlreadyProvided = locationScoreProp !== undefined;
      const fetchScore = showLocationScore && !scoreAlreadyProvided && !disableFallbackFetch;

      if (fetchScore) {
        promises.push(
          apiService.getLocationScores([boatId]).then((res) => ({
            success: res.success,
            data: res.data ? res.data[boatId] : undefined,
            error: res.error,
          })) as Promise<ApiResponse<LocationScoreDto>>
        );
      }

      if (showTravelCost) {
        // Pass user location if available for accurate travel cost calculation
        const travelParams = userLatitude && userLongitude
          ? { userLatitude, userLongitude }
          : undefined;
        promises.push(apiService.getTravelAnalysis(boatId, travelParams));
      }

      const results = await Promise.allSettled(promises);

      if (fetchScore && results[0] && results[0].status === 'fulfilled') {
        const scoreResponse = results[0].value;
        if (scoreResponse.success && scoreResponse.data) {
          locationScore = scoreResponse.data as LocationScoreDto;
        }
      }

      if (showTravelCost) {
        const travelIndex = fetchScore ? 1 : 0;
        if (results[travelIndex] && results[travelIndex].status === 'fulfilled') {
          const travelResponse = (results[travelIndex] as PromiseFulfilledResult<ApiResponse<TravelAnalysisDto>>).value;
          if (travelResponse.success && travelResponse.data) {
            travelAnalysis = travelResponse.data;
          }
        }
      }

    } catch (err) {
      logger.error('Error loading location intelligence:', err);
      error = err instanceof Error ? err.message : 'Failed to load location data';
    } finally {
      isLoading = false;
    }
  }

  function getScoreColor(score: number): string {
    if (score >= 80) return 'text-green-600 bg-green-100 dark:text-green-400 dark:bg-green-950';
    if (score >= 60) return 'text-blue-600 bg-blue-100 dark:text-blue-400 dark:bg-blue-950';
    if (score >= 40) return 'text-yellow-600 bg-yellow-100 dark:text-yellow-400 dark:bg-yellow-950';
    return 'text-red-600 bg-red-100 dark:text-red-400 dark:bg-red-950';
  }

  function getScoreBadgeText(score: number): string {
    if (score >= 80) return 'Excellent';
    if (score >= 60) return 'Good';
    if (score >= 40) return 'Fair';
    return 'Poor';
  }

  function getTravelMethodIcon(method: string) {
    switch (method?.toLowerCase()) {
      case 'driving':
      case 'drive': return Navigation;
      case 'flying':
      case 'flight': return Clock;
      default: return Route;
    }
  }

  function formatDuration(hours: number): string {
    if (hours < 1) return `${Math.round(hours * 60)}m`;
    if (hours < 24) return `${Math.round(hours * 10) / 10}h`;
    const days = Math.floor(hours / 24);
    const remainingHours = Math.round(hours % 24);
    return remainingHours > 0 ? `${days}d ${remainingHours}h` : `${days}d`;
  }

  function handleCardClick() {
    if (onClick) {
      onClick();
    }
  }
</script>

<Card.Root 
  class={cn(
    "transition-all duration-200",
    compact ? "max-w-sm" : "w-full",
    onClick ? "cursor-pointer hover:shadow-lg hover:scale-[1.02]" : ""
  )}
  onclick={handleCardClick}
>
  <Card.Header class="pb-3">
    <div class="flex items-center justify-between">
      <div class="flex items-center gap-2">
        <div class="p-1.5 bg-gradient-to-br from-blue-100 to-indigo-100 dark:from-blue-950 dark:to-indigo-950 rounded-lg">
          <Target class="w-4 h-4 text-blue-600 dark:text-blue-400" />
        </div>
        <div>
          <Card.Title class="text-sm font-medium">Location Intelligence</Card.Title>
          {#if boatLocation}
            <Card.Description class="text-xs">{boatLocation}</Card.Description>
          {/if}
        </div>
      </div>
      
      {#if onClick}
        <ArrowRight class="w-4 h-4 text-muted-foreground" />
      {/if}
    </div>
  </Card.Header>

  <Card.Content class="space-y-3">
    {#if !isAuthed && !locationScoreProp}
      <!-- T-0395: locked CTA for unauthenticated viewers on public /boat-listings.
           Endpoint requires auth — render a sign-in prompt instead of firing a
           guaranteed 401. -->
      <a
        href={loginHref}
        class="flex items-start gap-2 py-4 px-3 rounded-lg border border-dashed border-blue-300 dark:border-blue-700 bg-blue-50/60 dark:bg-blue-950/30 hover:bg-blue-100/60 dark:hover:bg-blue-950/50 transition-colors no-underline"
        data-testid="location-intel-locked-cta"
      >
        <Lock class="w-4 h-4 text-blue-600 dark:text-blue-400 mt-0.5 flex-shrink-0" />
        <div class="text-xs text-blue-700 dark:text-blue-300">
          <div class="font-medium">Sign in to see how this boat scores for your home port.</div>
          <div class="text-blue-600/80 dark:text-blue-400/80 mt-0.5">Free account · 30 seconds.</div>
        </div>
      </a>
    {:else if isLoading}
      <div class="flex items-center justify-center py-6">
        <LoadingSpinner size="sm" />
        <span class="ml-2 text-sm">Loading...</span>
      </div>
    {:else if error}
      <div class="text-center py-4">
        <AlertCircle class="w-8 h-8 text-red-500 mx-auto mb-2" />
        <p class="text-red-600 text-xs">{error}</p>
      </div>
    {:else}
      <!-- Location Score Section -->
      {#if showLocationScore && locationScore}
        <div class="space-y-2">
          <div class="flex items-center justify-between">
            <div class="flex items-center gap-2">
              <TrendingUp class="w-4 h-4 text-blue-600" />
              <span class="text-sm font-medium">Location Score</span>
            </div>
            <div class="flex items-center gap-2">
              <span class="text-lg font-bold">{Math.round(locationScore.overallScore)}</span>
              <Badge class={cn("text-xs px-2 py-0.5", getScoreColor(locationScore.overallScore))}>
                {getScoreBadgeText(locationScore.overallScore)}
              </Badge>
            </div>
          </div>
          
          <!-- Quick Score Breakdown -->
          {#if !compact}
            <div class="grid grid-cols-2 gap-2 text-xs">
              <div class="flex justify-between">
                <span class="text-muted-foreground">Demand:</span>
                <span class="font-medium">{Math.round(locationScore.demandScore)}</span>
              </div>
              <div class="flex justify-between">
                <span class="text-muted-foreground">Access:</span>
                <span class="font-medium">{Math.round(locationScore.accessibilityScore)}</span>
              </div>
            </div>
          {/if}
          
          <!-- Key Strength -->
          {#if locationScore.primaryFactors && locationScore.primaryFactors.length > 0}
            <div class="flex items-start gap-2">
              <CheckCircle class="w-3 h-3 text-green-500 mt-0.5 flex-shrink-0" />
              <span class="text-xs text-green-700 dark:text-green-300">
                {locationScore.primaryFactors[0]}
              </span>
            </div>
          {/if}
        </div>
      {/if}

      <!-- Travel Cost Section -->
      {#if showTravelCost && travelAnalysis}
        {@const TravelIcon = getTravelMethodIcon(travelAnalysis.recommendedMethod)}
        <div class="space-y-2">
          <div class="flex items-center justify-between">
            <div class="flex items-center gap-2">
              <TravelIcon class="w-4 h-4 text-indigo-600" />
              <span class="text-sm font-medium">Travel Cost</span>
            </div>
            <div class="text-right">
              <div class="text-lg font-bold text-indigo-600">
                {formatPrice(travelAnalysis.recommendedCost)}
              </div>
              <div class="text-xs text-muted-foreground">
                {travelAnalysis.recommendedMethod}
              </div>
            </div>
          </div>
          
          <!-- Travel Details -->
          {#if !compact}
            <div class="flex items-center justify-between text-xs">
              <span class="text-muted-foreground">Distance:</span>
              <span class="font-medium">{Math.round(travelAnalysis.distance)} miles</span>
            </div>
          {/if}
          
          <!-- Travel Tip -->
          {#if travelAnalysis.recommendationReason}
            <div class="flex items-start gap-2">
              <Info class="w-3 h-3 text-blue-500 mt-0.5 flex-shrink-0" />
              <span class="text-xs text-blue-700 dark:text-blue-300">
                {travelAnalysis.recommendationReason}
              </span>
            </div>
          {/if}
        </div>
      {/if}

      <!-- Market Insights Section -->
      {#if showMarketInsights && locationScore}
        <div class="space-y-2">
          <div class="flex items-center gap-2">
            <Zap class="w-4 h-4 text-orange-600" />
            <span class="text-sm font-medium">Market Insights</span>
          </div>
          
          <div class="space-y-1">
            <!-- Market Activity -->
            {#if locationScore.marketActivity}
              <div class="flex justify-between text-xs">
                <span class="text-muted-foreground">Activity:</span>
                <span class="font-medium">{locationScore.marketActivity}</span>
              </div>
            {/if}
            
            <!-- Competition Level -->
            {#if locationScore.competitionLevel}
              <div class="flex justify-between text-xs">
                <span class="text-muted-foreground">Competition:</span>
                <span class="font-medium">{locationScore.competitionLevel}</span>
              </div>
            {/if}
          </div>

          <!-- Market Recommendation -->
          {#if locationScore.recommendations && locationScore.recommendations.length > 0}
            <div class="flex items-start gap-2">
              <Target class="w-3 h-3 text-orange-500 mt-0.5 flex-shrink-0" />
              <span class="text-xs text-orange-700 dark:text-orange-300">
                {locationScore.recommendations[0]}
              </span>
            </div>
          {/if}
        </div>
      {/if}

      <!-- Value Assessment -->
      {#if locationScore && travelAnalysis && boatPrice}
        <div class="pt-2 border-t border-gray-200 dark:border-gray-700">
          <div class="flex items-center justify-between">
            <span class="text-sm font-medium text-purple-700 dark:text-purple-300">
              Total Investment
            </span>
            <div class="text-right">
              <div class="text-lg font-bold text-purple-600">
                {formatPrice(boatPrice + travelAnalysis.recommendedCost)}
              </div>
              <div class="text-xs text-muted-foreground">
                Boat + Travel
              </div>
            </div>
          </div>
          
          <!-- Value Indicator -->
          <div class="mt-1">
            {#if locationScore && travelAnalysis}
              {@const totalScore = (locationScore.overallScore + Math.min(100, 200 - travelAnalysis.recommendedCost / 50)) / 2}
              {#if totalScore >= 75}
              <Badge class="text-xs bg-green-100 text-green-800 border-green-300">
                Excellent Value
              </Badge>
            {:else if totalScore >= 60}
              <Badge class="text-xs bg-blue-100 text-blue-800 border-blue-300">
                Good Value
              </Badge>
            {:else if totalScore >= 45}
              <Badge class="text-xs bg-yellow-100 text-yellow-800 border-yellow-300">
                Fair Value
              </Badge>
            {:else}
              <Badge class="text-xs bg-red-100 text-red-800 border-red-300">
                Consider Carefully
              </Badge>
              {/if}
            {/if}
          </div>
        </div>
      {/if}

      <!-- Action Hint -->
      {#if onClick && !compact}
        <div class="flex items-center justify-center pt-2 border-t border-gray-200 dark:border-gray-700">
          <Button.Root variant="ghost" size="sm" class="text-xs">
            <Eye class="w-3 h-3 mr-1" />
            View Full Analysis
          </Button.Root>
        </div>
      {/if}
    {/if}
  </Card.Content>
</Card.Root>