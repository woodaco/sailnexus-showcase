<script lang="ts">
  import {
    MapPin, Calendar, Ruler, Eye, Heart, GitCompare, Share, Star,
    TrendingUp, Activity, Award, DollarSign,
    Ship, Clock, AlertTriangle, CheckCircle, Target, Brain,
    Timer, Shield,
    Building, Gauge, Sparkles, Route, Navigation,
    ThumbsUp, ThumbsDown, X as XIcon
  } from '@lucide/svelte';
  import { apiService } from '$lib/services/apiService';
  import { logger } from '$lib/utils/logger';
  import type { BoatRecommendationDto } from '$lib/types/recommendations';
  import { 
    formatPrice, 
    formatLength, 
    getBoatAge,
    getPricePerFoot,
    getRatingColor,
    getRatingLabel
  } from '$lib/types/boat';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import * as Tooltip from '$lib/components/ui/tooltip';
  import { cn } from '$lib/utils';
  import { fade } from 'svelte/transition';
  import LocationIntelligenceCard from '$lib/components/location/LocationIntelligenceCard.svelte';
  import MarketInsightsTooltip from '$lib/components/location/MarketInsightsTooltip.svelte';
  import TravelOptionsModal from '$lib/components/location/TravelOptionsModal.svelte';
  import ScoreAndFinancials from './RecommendationCard/ScoreAndFinancials.svelte';
  import DetailedAnalysis from './RecommendationCard/DetailedAnalysis.svelte';

  interface Props {
    recommendation: BoatRecommendationDto;
    onDetail?: () => void;
    onFavorite?: () => void;
    onCompare?: () => void;
    onContact?: () => void;
    isSelected?: boolean;
    isFavorite?: boolean;
    showFullAnalysis?: boolean;
    viewMode?: 'compact' | 'detailed';
    showLocationIntelligence?: boolean;
    /** Override the detail-page href. Defaults to `/app/boat-listings/{boatId}`.
     * Pass `/boat-listings/{boatId}` for public routes. Required for SEO + a11y
     * (right-click, Ctrl+click). The `onDetail` callback still fires for tracking. */
    detailHref?: string;
    /**
     * Pre-fetched location score, supplied by a parent that batched
     * `apiService.getLocationScores([...allBoatIds])` once for the whole
     * recommendations grid. Forwarded to `MarketInsightsTooltip` and
     * `LocationIntelligenceCard` so they skip their per-row fetch.
     */
    locationScore?: import('$lib/types/locationIntelligence').LocationScoreDto;
  }

  let {
    recommendation,
    onDetail,
    onFavorite,
    onCompare,
    onContact,
    isSelected = false,
    isFavorite = false,
    showFullAnalysis = false,
    viewMode = 'detailed',
    showLocationIntelligence = true,
    detailHref,
    locationScore
  }: Props = $props();

  // SEO + a11y: the card's primary navigation must be a real <a href>.
  // Default points at the authenticated app route; public pages override via prop.
  // Wave 1+19 T-0199 lazy-load is preserved — only the click affordance changes.
  let resolvedDetailHref = $derived(detailHref ?? `/app/boat-listings/${recommendation.boatId}`);

  let isHovered = $state(false);
  let imageError = $state(false);
  let showAIAnalysis = $state(false);
  let showLocationDetails = $state(false);
  let showTravelModal = $state(false);

  // Feedback state — locks the buttons after a click so a single card can't
  // double-fire the same signal. `dismissed` hides the card via a derived
  // opacity class.
  type FeedbackKind = 'liked' | 'disliked' | 'dismissed';
  let feedbackState = $state<FeedbackKind | null>(null);
  let feedbackInflight = $state(false);

  const fbLog = logger.scoped('RecommendationCard');

  // Derived values
  let pricePerFoot = $derived(recommendation.price && recommendation.lengthOverall ?
    getPricePerFoot(recommendation.price, recommendation.lengthOverall) : 0);
  let boatAge = $derived(recommendation.year ? getBoatAge(recommendation.year) : undefined);
  let overallScore = $derived(recommendation.recommendationScore);
  let scoreColor = $derived(getRatingColor(overallScore));
  let scoreLabel = $derived(getRatingLabel(overallScore));
  let confidenceScore = $derived(Math.round((recommendation.matchScore + recommendation.valueScore + recommendation.conditionScore) / 3));
  
  // Urgency styling. The backend emits lowercase ("high"/"medium"/"low"), so
  // normalize before comparing — the old capitalized checks never matched and
  // every card fell through to the green "low" branch.
  let urgencyLevelNormalized = $derived((recommendation.urgencyLevel ?? '').toLowerCase());
  let urgencyColor = $derived(
    urgencyLevelNormalized === 'high' ? 'text-red-600 dark:text-red-400' :
    urgencyLevelNormalized === 'medium' ? 'text-yellow-600 dark:text-yellow-400' :
    'text-green-600 dark:text-green-400'
  );

  // Capitalized so it can be rendered as a component (lowercase tags are treated
  // as literal HTML elements in Svelte 5, so <urgencyIcon> never rendered).
  let UrgencyIcon = $derived(
    urgencyLevelNormalized === 'high' ? AlertTriangle :
    urgencyLevelNormalized === 'medium' ? Clock :
    CheckCircle
  );

  function handleImageError() {
    imageError = true;
  }

  function handleCardClick() {
    if (onDetail) {
      onDetail();
    }
  }

  function handleFavoriteClick(e: Event) {
    e.stopPropagation();
    if (onFavorite) {
      onFavorite();
    }
  }

  function handleCompareClick(e: Event) {
    e.stopPropagation();
    if (onCompare) {
      onCompare();
    }
  }

  function handleLocationClick(e: Event) {
    e.stopPropagation();
    showLocationDetails = !showLocationDetails;
  }

  function handleTravelClick(e: Event) {
    e.stopPropagation();
    showTravelModal = true;
  }

  function handleContactClick(e: Event) {
    e.stopPropagation();
    if (onContact) {
      onContact();
    }
  }

  async function submitFeedback(kind: FeedbackKind, e: Event) {
    e.stopPropagation();
    e.preventDefault();
    if (feedbackInflight || feedbackState === kind) return;

    feedbackInflight = true;
    const interactionType =
      kind === 'liked' ? 'recommendation_liked'
      : kind === 'disliked' ? 'recommendation_disliked'
      : 'recommendation_dismissed';

    try {
      const response = await apiService.post('/api/recommendations/interaction', {
        boatId: recommendation.boatId,
        interactionType,
        details: kind
      });
      if (response.success) {
        feedbackState = kind;
      } else {
        fbLog.warn('Feedback submission rejected', { kind, response });
      }
    } catch (err: unknown) {
      fbLog.error('Failed to submit recommendation feedback', err);
    } finally {
      feedbackInflight = false;
    }
  }

  function handleShare(e: Event) {
    e.stopPropagation();
    if (navigator.share) {
      navigator.share({
        title: `${recommendation.year} ${recommendation.make} ${recommendation.model}`,
        text: `AI recommends this ${recommendation.year} ${recommendation.make} ${recommendation.model} for ${formatPrice(recommendation.price)}`,
        url: window.location.href
      });
    }
  }

  function getScoreIcon(score: number) {
    if (score >= 85) return Star;
    if (score >= 70) return TrendingUp;
    if (score >= 55) return Target;
    return Activity;
  }

  function getScoreBadgeColor(score: number) {
    if (score >= 85) return "bg-gradient-to-r from-yellow-500 to-orange-500";
    if (score >= 70) return "bg-gradient-to-r from-green-500 to-emerald-500";
    if (score >= 55) return "bg-gradient-to-r from-blue-500 to-cyan-500";
    return "bg-gradient-to-r from-gray-500 to-slate-500";
  }
</script>

<Card.Root 
  class={cn(
    "group relative overflow-hidden transition-all duration-500 hover:shadow-ocean-lg",
    "bg-card hover:scale-[1.02] hover:-translate-y-1 active:translate-y-0 active:shadow-md",
    "hover:bg-gradient-to-br hover:from-card hover:to-card/95",
    "border-2 border-transparent hover:border-ocean-200/50 dark:hover:border-ocean-800/50",
    isSelected && "ring-2 ring-primary ring-offset-2 border-primary/30",
    feedbackState === 'dismissed' && "opacity-40 pointer-events-none",
    "h-full flex flex-col transform-gpu",
    viewMode === 'compact' ? "max-h-96" : ""
  )}
  onmouseenter={() => isHovered = true}
  onmouseleave={() => isHovered = false}
>
  <!-- Stretched anchor: real href for SEO crawlability and right-click /
       Ctrl+click multi-tab support. Interactive children sit at higher
       z-index so their clicks don't bubble to the anchor. onDetail still
       fires for analytics tracking. -->
  <a
    href={resolvedDetailHref}
    class="absolute inset-0 z-0"
    onclick={handleCardClick}
    aria-label="View recommendation details for {recommendation.year} {recommendation.make} {recommendation.model}"
  ></a>

  <!-- Header with AI Badge and Score -->
  <div class="relative">
    <!-- AI Recommendation Badge -->
    <div class="absolute top-3 left-3 z-10 flex flex-col gap-2">
      <Badge class="shadow-glass bg-gradient-to-r from-purple-600 to-indigo-600 text-white border-0">
        <Brain class="w-3 h-3 mr-1" />
        AI Recommended
      </Badge>

      <!-- Confidence Score Badge -->
      <Tooltip.Root>
        <Tooltip.Trigger>
          <Badge class={cn(
            "shadow-glass text-white border-0",
            confidenceScore >= 80 ? "bg-gradient-to-r from-green-500 to-emerald-500" :
            confidenceScore >= 60 ? "bg-gradient-to-r from-yellow-500 to-amber-500" :
            "bg-gradient-to-r from-orange-500 to-red-500"
          )}>
            <Gauge class="w-3 h-3 mr-1" />
            {confidenceScore}% conf.
          </Badge>
        </Tooltip.Trigger>
        <Tooltip.Content>
          <p>Confidence: {confidenceScore >= 80 ? 'High' : confidenceScore >= 60 ? 'Medium' : 'Low'} - Based on match, value, and condition analysis</p>
        </Tooltip.Content>
      </Tooltip.Root>

      {#if showLocationIntelligence}
        <MarketInsightsTooltip boatId={recommendation.boatId} location={recommendation.location} {locationScore}>
          <Badge class="shadow-glass bg-gradient-to-r from-emerald-500 to-teal-500 text-white border-0 cursor-help">
            <Target class="w-3 h-3 mr-1" />
            Location
          </Badge>
        </MarketInsightsTooltip>
      {/if}
    </div>
    
    <!-- Overall Score Badge -->
    <div class="absolute top-3 right-3 z-10">
      <Tooltip.Root>
        <Tooltip.Trigger>
          {@const ScoreIcon = getScoreIcon(overallScore)}
          <div class={cn(
            "flex items-center gap-2 px-3 py-2 rounded-xl text-white shadow-glass backdrop-blur-md hover:scale-105 transition-transform duration-200",
            getScoreBadgeColor(overallScore)
          )}>
            <ScoreIcon class="w-4 h-4" />
            <span class="font-bold text-lg">{overallScore.toFixed(0)}</span>
          </div>
        </Tooltip.Trigger>
        <Tooltip.Content>
          <p>Overall Match Score: {scoreLabel}</p>
        </Tooltip.Content>
      </Tooltip.Root>
    </div>

    <!-- Image Section -->
    <div class="relative aspect-boat overflow-hidden bg-muted">
      {#if recommendation.imageUrl && !imageError}
        <img 
          src={recommendation.imageUrl}
          alt="{recommendation.year} {recommendation.make} {recommendation.model}"
          class="w-full h-full object-cover transition-all duration-700 group-hover:scale-110 group-hover:brightness-105"
          onerror={handleImageError}
          loading="lazy"
          decoding="async"
        />
      {:else}
        <div class="w-full h-full bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-900 dark:to-aqua-900 flex items-center justify-center">
          <Ship class="w-16 h-16 text-ocean-400 dark:text-ocean-600" />
        </div>
      {/if}

      <!-- Quick Actions -->
      <div class="absolute bottom-3 left-3 flex gap-2 opacity-0 group-hover:opacity-100 transition-all duration-300 translate-y-2 group-hover:translate-y-0 z-10">
        <Tooltip.Root>
          <Tooltip.Trigger>
            <Button.Root
              variant="ghost"
              size="icon"
              class={cn(
                "backdrop-blur-md shadow-glass hover:scale-110 transition-all duration-200 z-20",
                isFavorite
                  ? "bg-coral-500 hover:bg-coral-600 scale-110 shadow-lg shadow-coral-500/50 ring-2 ring-coral-300 dark:ring-coral-700"
                  : "bg-card/95 dark:bg-gray-900/95 hover:bg-card dark:hover:bg-gray-900"
              )}
              onclick={handleFavoriteClick}
            >
              <Heart class={cn("w-4 h-4 transition-all", isFavorite ? "fill-white text-white scale-110" : "")} />
            </Button.Root>
          </Tooltip.Trigger>
          <Tooltip.Content>
            <p>{isFavorite ? 'Remove from favorites' : 'Add to favorites'}</p>
          </Tooltip.Content>
        </Tooltip.Root>

        <Tooltip.Root>
          <Tooltip.Trigger>
            <Button.Root
              variant="ghost"
              size="icon"
              class="bg-card/95 dark:bg-gray-900/95 backdrop-blur-md shadow-glass hover:bg-card dark:hover:bg-gray-900 hover:scale-110 transition-all duration-200 z-20"
              onclick={handleCompareClick}
            >
              <GitCompare class={cn("w-4 h-4", isSelected && "text-primary")} />
            </Button.Root>
          </Tooltip.Trigger>
          <Tooltip.Content>
            <p>{isSelected ? 'Remove from comparison' : 'Add to comparison'}</p>
          </Tooltip.Content>
        </Tooltip.Root>

        <Tooltip.Root>
          <Tooltip.Trigger>
            <Button.Root
              variant="ghost"
              size="icon"
              class="bg-card/95 dark:bg-gray-900/95 backdrop-blur-md shadow-glass hover:bg-card dark:hover:bg-gray-900 hover:scale-110 transition-all duration-200 z-20"
              onclick={handleShare}
            >
              <Share class="w-4 h-4" />
            </Button.Root>
          </Tooltip.Trigger>
          <Tooltip.Content>
            <p>Share recommendation</p>
          </Tooltip.Content>
        </Tooltip.Root>

        {#if showLocationIntelligence}
          <Tooltip.Root>
            <Tooltip.Trigger>
              <Button.Root
                variant="ghost"
                size="icon"
                class="bg-card/95 dark:bg-gray-900/95 backdrop-blur-md shadow-glass hover:bg-card dark:hover:bg-gray-900 hover:scale-110 transition-all duration-200 z-20"
                onclick={handleTravelClick}
              >
                <Route class="w-4 h-4" />
              </Button.Root>
            </Tooltip.Trigger>
            <Tooltip.Content>
              <p>Travel options</p>
            </Tooltip.Content>
          </Tooltip.Root>
        {/if}

        <Tooltip.Root>
          <Tooltip.Trigger>
            <Button.Root
              variant="ghost"
              size="icon"
              class={cn(
                "backdrop-blur-md shadow-glass hover:scale-110 transition-all duration-200 z-20",
                feedbackState === 'liked'
                  ? "bg-emerald-500 hover:bg-emerald-600 text-white"
                  : "bg-card/95 dark:bg-gray-900/95 hover:bg-card dark:hover:bg-gray-900"
              )}
              disabled={feedbackInflight}
              onclick={(e) => submitFeedback('liked', e)}
              data-testid="rec-feedback-like"
              aria-label="Mark this recommendation as helpful"
            >
              <ThumbsUp class={cn("w-4 h-4", feedbackState === 'liked' && "fill-white")} />
            </Button.Root>
          </Tooltip.Trigger>
          <Tooltip.Content>
            <p>{feedbackState === 'liked' ? 'Marked helpful' : 'Mark as helpful'}</p>
          </Tooltip.Content>
        </Tooltip.Root>

        <Tooltip.Root>
          <Tooltip.Trigger>
            <Button.Root
              variant="ghost"
              size="icon"
              class={cn(
                "backdrop-blur-md shadow-glass hover:scale-110 transition-all duration-200 z-20",
                feedbackState === 'disliked'
                  ? "bg-amber-500 hover:bg-amber-600 text-white"
                  : "bg-card/95 dark:bg-gray-900/95 hover:bg-card dark:hover:bg-gray-900"
              )}
              disabled={feedbackInflight}
              onclick={(e) => submitFeedback('disliked', e)}
              data-testid="rec-feedback-dislike"
              aria-label="Mark this recommendation as not helpful"
            >
              <ThumbsDown class={cn("w-4 h-4", feedbackState === 'disliked' && "fill-white")} />
            </Button.Root>
          </Tooltip.Trigger>
          <Tooltip.Content>
            <p>{feedbackState === 'disliked' ? 'Marked not helpful' : 'Not for me'}</p>
          </Tooltip.Content>
        </Tooltip.Root>

        <Tooltip.Root>
          <Tooltip.Trigger>
            <Button.Root
              variant="ghost"
              size="icon"
              class={cn(
                "backdrop-blur-md shadow-glass hover:scale-110 transition-all duration-200 z-20",
                feedbackState === 'dismissed'
                  ? "bg-neutral-700 hover:bg-neutral-800 text-white"
                  : "bg-card/95 dark:bg-gray-900/95 hover:bg-card dark:hover:bg-gray-900"
              )}
              disabled={feedbackInflight}
              onclick={(e) => submitFeedback('dismissed', e)}
              data-testid="rec-feedback-dismiss"
              aria-label="Dismiss this recommendation"
            >
              <XIcon class="w-4 h-4" />
            </Button.Root>
          </Tooltip.Trigger>
          <Tooltip.Content>
            <p>{feedbackState === 'dismissed' ? 'Dismissed' : 'Dismiss'}</p>
          </Tooltip.Content>
        </Tooltip.Root>
      </div>

      <!-- Price Badge -->
      <div class="absolute bottom-3 right-3">
        <div class="bg-neutral-900/90 dark:bg-black/90 backdrop-blur-md text-white px-4 py-2 rounded-xl shadow-glass border border-white/20 transition-all duration-300 group-hover:bg-neutral-900/95 dark:group-hover:bg-black/95 group-hover:scale-105">
          <div class="text-lg font-bold">{formatPrice(recommendation.price)}</div>
          {#if pricePerFoot}
            <div class="text-xs opacity-90">{formatPrice(pricePerFoot)}/ft</div>
          {/if}
        </div>
      </div>
    </div>
  </div>

  <!-- Content Section -->
  <Card.Header class="space-y-3">
    <div class="flex items-start justify-between gap-2">
      <div class="flex-1 min-w-0">
        <h3 class="font-semibold text-lg line-clamp-1 group-hover:text-primary transition-colors">
          {recommendation.year} {recommendation.make} {recommendation.model}
        </h3>
        <div class="flex items-center gap-2 text-sm text-muted-foreground">
          {#if showLocationIntelligence}
            <MarketInsightsTooltip boatId={recommendation.boatId} location={recommendation.location} {locationScore}>
              <div class="flex items-center gap-1 cursor-help hover:text-primary transition-colors">
                <MapPin class="w-3.5 h-3.5" />
                <span class="line-clamp-1">{recommendation.location}</span>
              </div>
            </MarketInsightsTooltip>
          {:else}
            <MapPin class="w-3.5 h-3.5" />
            <span class="line-clamp-1">{recommendation.location}</span>
          {/if}
        </div>
      </div>
      
      <!-- Urgency Indicator -->
      <div class="flex items-center gap-1">
        <UrgencyIcon class={cn("w-4 h-4", urgencyColor)} />
        <span class={cn("text-xs font-medium capitalize", urgencyColor)}>
          {recommendation.urgencyLevel}
        </span>
      </div>
    </div>

    <!-- Key Specs -->
    <div class="grid grid-cols-3 gap-2 text-sm">
      <div class="flex items-center gap-1">
        <Ruler class="w-3.5 h-3.5 text-muted-foreground" />
        <span>{formatLength(recommendation.lengthOverall)}</span>
      </div>
      <div class="flex items-center gap-1">
        <Calendar class="w-3.5 h-3.5 text-muted-foreground" />
        <span>{boatAge ? `${boatAge}y` : 'N/A'}</span>
      </div>
      <div class="flex items-center gap-1">
        <Timer class="w-3.5 h-3.5 text-muted-foreground" />
        <span>{recommendation.daysOnMarket}d</span>
      </div>
    </div>

    <!-- Match Reasons -->
    {#if recommendation.matchReasons?.length > 0}
      <div class="space-y-2">
        <h4 class="text-sm font-medium flex items-center gap-2">
          <Target class="w-4 h-4 text-primary" />
          Why this matches you
        </h4>
        <div class="flex flex-wrap gap-1">
          {#each recommendation.matchReasons.slice(0, 3) as reason}
            <Badge variant="secondary" class="text-xs bg-primary/10 text-primary border-primary/20">
              {reason}
            </Badge>
          {/each}
          {#if recommendation.matchReasons.length > 3}
            <Badge variant="outline" class="text-xs">
              +{recommendation.matchReasons.length - 3} more
            </Badge>
          {/if}
        </div>
      </div>
    {/if}

    <!-- Matching Factors Summary -->
    <div class="flex flex-wrap gap-1.5 pt-1">
      {#if recommendation.matchScore >= 70}
        <Badge variant="outline" class="text-xs border-blue-200 dark:border-blue-800 text-blue-600 dark:text-blue-400">
          <Target class="w-3 h-3 mr-1" />
          Preference Match
        </Badge>
      {/if}
      {#if recommendation.valueScore >= 70}
        <Badge variant="outline" class="text-xs border-green-200 dark:border-green-800 text-green-600 dark:text-green-400">
          <DollarSign class="w-3 h-3 mr-1" />
          Good Value
        </Badge>
      {/if}
      {#if recommendation.dealScore >= 70}
        <Badge variant="outline" class="text-xs border-purple-200 dark:border-purple-800 text-purple-600 dark:text-purple-400">
          <TrendingUp class="w-3 h-3 mr-1" />
          Strong Deal
        </Badge>
      {/if}
      {#if recommendation.similarBoatsAvgPrice > 0 && recommendation.price < recommendation.similarBoatsAvgPrice}
        <Badge variant="outline" class="text-xs border-emerald-200 dark:border-emerald-800 text-emerald-600 dark:text-emerald-400">
          <Award class="w-3 h-3 mr-1" />
          Below Avg Price
        </Badge>
      {/if}
      {#if recommendation.isSeasonalOpportunity}
        <Badge variant="outline" class="text-xs border-yellow-200 dark:border-yellow-800 text-yellow-600 dark:text-yellow-400">
          <Sparkles class="w-3 h-3 mr-1" />
          Seasonal
        </Badge>
      {/if}
    </div>
  </Card.Header>

  <!-- Scoring Section -->
  <Card.Content class="pt-0 space-y-4">
    <ScoreAndFinancials {recommendation} />

    <!-- Location Intelligence Section -->
    {#if showLocationIntelligence}
      <div class="border-t border-border dark:border-gray-700 pt-4">
        <div class="flex items-center justify-between mb-3">
          <h4 class="text-sm font-medium flex items-center gap-2">
            <Navigation class="w-4 h-4 text-indigo-600" />
            Location Intelligence
          </h4>
          <Button.Root
            variant="ghost"
            size="sm"
            onclick={handleLocationClick}
            class="text-xs h-7"
          >
            {showLocationDetails ? 'Hide' : 'Show'} Details
          </Button.Root>
        </div>
        
        {#if showLocationDetails}
          <div transition:fade={{ duration: 200 }}>
            <LocationIntelligenceCard
              boatId={recommendation.boatId}
              boatLocation={recommendation.location}
              boatPrice={recommendation.price}
              compact={true}
              showTravelCost={true}
              showLocationScore={true}
              showMarketInsights={true}
              {locationScore}
            />
          </div>
        {:else}
          <!-- Compact Location Info -->
          <div class="grid grid-cols-2 gap-2 text-xs">
            <div class="flex items-center gap-1 text-muted-foreground">
              <Target class="w-3 h-3" />
              <span>Location score</span>
            </div>
            <div class="flex items-center gap-1 text-muted-foreground">
              <Route class="w-3 h-3" />
              <span>Travel analysis</span>
            </div>
          </div>
        {/if}
      </div>
    {/if}
  </Card.Content>

  <!-- Detailed Analysis (Expandable) -->
  {#if showFullAnalysis && viewMode === 'detailed'}
    <Card.Content class="pt-0">
      <DetailedAnalysis {recommendation} />
    </Card.Content>
  {/if}

  <!-- Action Buttons - Matching standardized card style -->
  <Card.Content class="pt-0 pb-4 mt-auto relative z-10">
    <div class="flex flex-col gap-2">
      <Button.Root
        size="lg"
        href={resolvedDetailHref}
        class="w-full min-h-[40px] px-4 py-2 bg-gradient-to-r from-ocean-500 to-aqua-500 hover:from-ocean-600 hover:to-aqua-600 text-white shadow-lg hover:shadow-xl active:scale-[0.97] transition-all duration-300 relative z-20 pointer-events-auto font-medium text-sm flex items-center justify-center"
        onclick={(e) => {
          e.stopPropagation();
          handleCardClick();
        }}
      >
        <Eye class="w-4 h-4 mr-2 flex-shrink-0" />
        <span class="whitespace-nowrap">View Details</span>
      </Button.Root>

      <div class="flex gap-2">
        <Button.Root
          variant="outline"
          size="sm"
          class="flex-1 min-h-[36px] px-3 py-1.5 border-2 border-ocean-200 dark:border-ocean-700 text-ocean-600 dark:text-ocean-400 hover:bg-ocean-50 dark:hover:bg-ocean-900/30 hover:border-ocean-300 active:scale-[0.97] transition-all duration-300 relative z-20 pointer-events-auto font-medium text-xs"
          onclick={handleCompareClick}
        >
          <GitCompare class="w-3.5 h-3.5 mr-1.5 flex-shrink-0" />
          <span>Compare</span>
        </Button.Root>

        {#if onContact}
          <Button.Root
            variant="outline"
            size="sm"
            class="flex-1 min-h-[36px] px-3 py-1.5 border-2 border-green-200 dark:border-green-700 text-green-600 dark:text-green-400 hover:bg-green-50 dark:hover:bg-green-900/30 hover:border-green-300 active:scale-[0.97] transition-all duration-300 relative z-20 pointer-events-auto font-medium text-xs"
            onclick={handleContactClick}
          >
            <Building class="w-3.5 h-3.5 mr-1.5 flex-shrink-0" />
            <span>Contact</span>
          </Button.Root>
        {/if}
      </div>
    </div>
  </Card.Content>
</Card.Root>

<!-- Travel Options Modal -->
{#if showTravelModal}
  <TravelOptionsModal
    isOpen={showTravelModal}
    onClose={() => showTravelModal = false}
    boatId={recommendation.boatId}
    boatTitle="{recommendation.year} {recommendation.make} {recommendation.model}"
    boatLocation={recommendation.location}
  />
{/if}