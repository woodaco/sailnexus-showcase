<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import {
    MapPin,
    TrendingUp,
    Users,
    Clock,
    DollarSign,
    Navigation,
    Heart,
    Star,
    Activity,
    Target,
    Compass,
    AlertCircle,
    CheckCircle,
    Info,
    RefreshCw,
    Lock
  } from '@lucide/svelte';
  import { onMount } from 'svelte';
  import { page } from '$app/stores';
  import { authStore } from '$lib/stores/authStore.svelte';
  import apiService from '$lib/services/apiService';
  import type { LocationScoreDto } from '$lib/types/locationIntelligence';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import * as Tooltip from '$lib/components/ui/tooltip';
  import * as Progress from '$lib/components/ui/progress';
  import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
  import { cn } from '$lib/utils';

  interface Props {
    boatId: number;
    compact?: boolean;
    showDetails?: boolean;
    showRefresh?: boolean;
  }

  let { 
    boatId, 
    compact = false,
    showDetails = true,
    showRefresh = false 
  }: Props = $props();

  let locationScore = $state<LocationScoreDto | null>(null);
  let isLoading = $state(false);
  let error = $state<string | null>(null);

  // Per T-0395: gate auth-required fetch on `authStore.isAuthenticated` rather
  // than raw localStorage; render a locked CTA in the template when anonymous.
  let isAuthed = $derived(authStore.isAuthenticated);
  let loginHref = $derived.by(() => {
    const currentPath = $page?.url?.pathname ?? '/boat-listings';
    return `/login?returnUrl=${encodeURIComponent(currentPath)}`;
  });

  onMount(() => {
    if (isAuthed) {
      loadLocationScore();
    }
  });

  async function loadLocationScore() {
    if (!boatId) return;
    
    isLoading = true;
    error = null;
    
    try {
      const response = await apiService.getLocationScores([boatId]);

      if (response.success && response.data && response.data[boatId]) {
        locationScore = response.data[boatId];
      } else {
        error = response.error || 'Failed to load location score';
      }
    } catch (err) {
      logger.error('Error loading location score:', err);
      error = err instanceof Error ? err.message : 'Failed to load location score';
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

  function getScoreBadge(score: number): { text: string; variant: 'default' | 'secondary' | 'destructive' | 'outline' } {
    if (score >= 80) return { text: 'Excellent', variant: 'default' };
    if (score >= 60) return { text: 'Good', variant: 'secondary' };
    if (score >= 40) return { text: 'Fair', variant: 'outline' };
    return { text: 'Poor', variant: 'destructive' };
  }

  function getAccessibilityIcon(level: string) {
    switch (level.toLowerCase()) {
      case 'excellent': return CheckCircle;
      case 'good': return Navigation;
      case 'fair': return Clock;
      case 'poor': return AlertCircle;
      default: return Info;
    }
  }

  function getAccessibilityColor(level: string): string {
    switch (level.toLowerCase()) {
      case 'excellent': return 'text-green-600';
      case 'good': return 'text-blue-600';
      case 'fair': return 'text-yellow-600';
      case 'poor': return 'text-red-600';
      default: return 'text-gray-600';
    }
  }
</script>

<Card.Root class="w-full">
  <Card.Header class="pb-3">
    <div class="flex items-center justify-between">
      <div class="flex items-center gap-3">
        <div class="p-2 bg-gradient-to-br from-emerald-100 to-teal-100 dark:from-emerald-950 dark:to-teal-950 rounded-lg">
          <Target class="w-5 h-5 text-emerald-600 dark:text-emerald-400" />
        </div>
        <div>
          <Card.Title class="text-lg">Location Score</Card.Title>
          <Card.Description>
            {locationScore ? `For ${locationScore.location}` : 'Loading location analysis...'}
          </Card.Description>
        </div>
      </div>
      
      {#if showRefresh && locationScore && !isLoading}
        <Button.Root 
          variant="outline" 
          size="sm" 
          onclick={loadLocationScore}
          disabled={isLoading}
        >
          <RefreshCw class="w-4 h-4 mr-2" />
          Refresh
        </Button.Root>
      {/if}
    </div>
  </Card.Header>

  <Card.Content class="space-y-4">
    {#if !isAuthed}
      <!-- T-0395: locked CTA for unauthenticated viewers — endpoint requires auth. -->
      <a
        href={loginHref}
        class="flex items-start gap-3 py-6 px-4 rounded-xl border border-dashed border-emerald-300 dark:border-emerald-700 bg-emerald-50/60 dark:bg-emerald-950/30 hover:bg-emerald-100/60 dark:hover:bg-emerald-950/50 transition-colors no-underline"
        data-testid="location-score-locked-cta"
      >
        <Lock class="w-5 h-5 text-emerald-600 dark:text-emerald-400 mt-0.5 flex-shrink-0" />
        <div>
          <div class="text-sm font-medium text-emerald-700 dark:text-emerald-300">
            Sign in to see how this boat scores for your home port.
          </div>
          <div class="text-xs text-emerald-600/80 dark:text-emerald-400/80 mt-1">
            Free account · unlocks demand, accessibility, competition & economic scoring.
          </div>
        </div>
      </a>
    {:else if isLoading}
      <div class="flex items-center justify-center py-8">
        <LoadingSpinner size="md" />
        <span class="ml-3">Analyzing location...</span>
      </div>
    {:else if error}
      <div class="text-center py-8">
        <AlertCircle class="w-12 h-12 text-red-500 mx-auto mb-4" />
        <h3 class="text-lg font-semibold text-red-700 dark:text-red-300 mb-2">
          Error Loading Location Score
        </h3>
        <p class="text-red-600 dark:text-red-400 text-sm mb-4">{error}</p>
        <Button.Root onclick={loadLocationScore}>
          Try Again
        </Button.Root>
      </div>
    {:else if !locationScore}
      <div class="text-center py-8 text-muted-foreground">
        <MapPin class="w-12 h-12 mx-auto mb-4" />
        <p>No location score available</p>
      </div>
    {:else}
      <!-- Overall Score Display -->
      <div class="flex flex-col 2xl:flex-row items-center gap-4 p-4 2xl:p-5 bg-gradient-to-br from-emerald-50 to-teal-50 dark:from-emerald-950/30 dark:to-teal-950/30 rounded-xl border border-emerald-200 dark:border-emerald-800">
        <div class="flex flex-col items-center 2xl:items-start shrink-0">
          <div class="text-4xl font-bold text-emerald-700 dark:text-emerald-300">
            {Math.round(locationScore.overallScore)}
          </div>
          <div class="text-sm text-emerald-600 dark:text-emerald-400 mt-1">
            Overall Location Score
          </div>
          {#if locationScore.overallScore}
            {@const badge = getScoreBadge(locationScore.overallScore)}
            <Badge variant={badge.variant} class="px-3 py-1 mt-2">
              {badge.text} Location
            </Badge>
          {/if}
        </div>

        {#if locationScore.primaryFactors && locationScore.primaryFactors.length > 0}
          <div class="text-sm text-emerald-600 dark:text-emerald-400 text-center 2xl:text-left">
            <strong>Key strengths:</strong> {locationScore.primaryFactors.join(', ')}
          </div>
        {/if}

        {#if locationScore.explanation}
          <p class="text-sm text-muted-foreground text-center 2xl:text-left">
            {locationScore.explanation}
          </p>
        {/if}
      </div>

      {#if showDetails}
        <!-- Score Breakdown -->
        <div class="space-y-4">
          <h4 class="font-semibold text-lg flex items-center gap-2">
            <Activity class="w-5 h-5" />
            Score Breakdown
          </h4>
          
          <div class="grid grid-cols-1 2xl:grid-cols-2 gap-4">
            <!-- Demand Score -->
            <div class="p-4 border rounded-lg">
              <div class="flex items-center justify-between mb-2">
                <div class="flex items-center gap-2">
                  <TrendingUp class="w-4 h-4 text-blue-600" />
                  <span class="font-medium">Market Demand</span>
                </div>
                <span class="font-semibold">{Math.round(locationScore.demandScore)}/100</span>
              </div>
              <Progress.Root value={locationScore.demandScore} class="h-2 bg-blue-600" />
              {#if locationScore.demandFactors && locationScore.demandFactors.length > 0}
                <p class="text-sm text-muted-foreground mt-2">
                  {locationScore.demandFactors.join(', ')}
                </p>
              {/if}
            </div>

            <!-- Accessibility Score -->
            <div class="p-4 border rounded-lg">
              <div class="flex items-center justify-between mb-2">
                <div class="flex items-center gap-2">
                  <Navigation class="w-4 h-4 text-green-600" />
                  <span class="font-medium">Accessibility</span>
                </div>
                <div class="flex items-center gap-2">
                  <span class="font-semibold">{Math.round(locationScore.accessibilityScore)}/100</span>
                  {#if locationScore.accessibilityLevel}
                    {@const AccessIcon = getAccessibilityIcon(locationScore.accessibilityLevel)}
                    <AccessIcon class={cn("w-4 h-4", getAccessibilityColor(locationScore.accessibilityLevel))} />
                  {/if}
                </div>
              </div>
              <Progress.Root value={locationScore.accessibilityScore} class="h-2 bg-green-600" />
              {#if locationScore.accessibilityLevel}
                <p class="text-sm text-muted-foreground mt-2">
                  {locationScore.accessibilityLevel} accessibility rating
                </p>
              {/if}
            </div>

            <!-- Competition Score -->
            <div class="p-4 border rounded-lg">
              <div class="flex items-center justify-between mb-2">
                <div class="flex items-center gap-2">
                  <Users class="w-4 h-4 text-purple-600" />
                  <span class="font-medium">Competition Level</span>
                </div>
                <span class="font-semibold">{Math.round(locationScore.competitionScore || 0)}/100</span>
              </div>
              <Progress.Root value={locationScore.competitionScore} class="h-2 bg-purple-600" />
              {#if locationScore.competitionLevel}
                <p class="text-sm text-muted-foreground mt-2">
                  {locationScore.competitionLevel} competition
                </p>
              {/if}
            </div>

            <!-- Economic Score -->
            <div class="p-4 border rounded-lg">
              <div class="flex items-center justify-between mb-2">
                <div class="flex items-center gap-2">
                  <DollarSign class="w-4 h-4 text-orange-600" />
                  <span class="font-medium">Economic Factors</span>
                </div>
                <span class="font-semibold">{Math.round(locationScore.economicScore || 0)}/100</span>
              </div>
              <Progress.Root value={locationScore.economicScore} class="h-2 bg-orange-600" />
              {#if locationScore.economicFactors && locationScore.economicFactors.length > 0}
                <p class="text-sm text-muted-foreground mt-2">
                  {locationScore.economicFactors.join(', ')}
                </p>
              {/if}
            </div>
          </div>
        </div>

        <!-- Additional Insights -->
        {#if locationScore.positives && locationScore.positives.length > 0}
          <div>
            <h4 class="font-semibold text-lg flex items-center gap-2 mb-3">
              <Star class="w-5 h-5 text-yellow-500" />
              Location Strengths
            </h4>
            <ul class="space-y-2">
              {#each locationScore.positives as strength}
                <li class="flex items-start gap-2 text-sm">
                  <CheckCircle class="w-4 h-4 text-green-500 mt-0.5 flex-shrink-0" />
                  {strength}
                </li>
              {/each}
            </ul>
          </div>
        {/if}

        {#if (locationScore.considerations?.length ?? 0) > 0 || (locationScore.challenges?.length ?? 0) > 0}
          <div>
            <h4 class="font-semibold text-lg flex items-center gap-2 mb-3">
              <AlertCircle class="w-5 h-5 text-orange-500" />
              Potential Challenges
            </h4>
            <ul class="space-y-2">
              <!-- considerations (milder) + challenges (more severe), deduped -->
              {#each [...new Set([...(locationScore.considerations ?? []), ...(locationScore.challenges ?? [])])] as challenge}
                <li class="flex items-start gap-2 text-sm">
                  <AlertCircle class="w-4 h-4 text-orange-500 mt-0.5 flex-shrink-0" />
                  {challenge}
                </li>
              {/each}
            </ul>
          </div>
        {/if}

        {#if locationScore.recommendations && locationScore.recommendations.length > 0}
          <div>
            <h4 class="font-semibold text-lg flex items-center gap-2 mb-3">
              <Compass class="w-5 h-5 text-blue-500" />
              Recommendations
            </h4>
            <ul class="space-y-2">
              {#each locationScore.recommendations as recommendation}
                <li class="flex items-start gap-2 text-sm">
                  <Info class="w-4 h-4 text-blue-500 mt-0.5 flex-shrink-0" />
                  {recommendation}
                </li>
              {/each}
            </ul>
          </div>
        {/if}

        <!-- Quick Stats -->
        {#if !compact}
          <div class="grid grid-cols-2 2xl:grid-cols-4 gap-4 p-4 bg-gray-50 dark:bg-gray-900 rounded-lg">
            <div class="text-center">
              <div class="text-2xl font-bold text-blue-600 dark:text-blue-400">
                {locationScore.marketActivity || 'N/A'}
              </div>
              <div class="text-sm text-muted-foreground">Market Activity</div>
            </div>
            <div class="text-center">
              <div class="text-2xl font-bold text-green-600 dark:text-green-400">
                {locationScore.travelTime || 'N/A'}
              </div>
              <div class="text-sm text-muted-foreground">Travel Time</div>
            </div>
          </div>
        {/if}
      {/if}
    {/if}
  </Card.Content>
</Card.Root>