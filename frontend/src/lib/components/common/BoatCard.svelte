<script lang="ts">
  import {
    MapPin, Anchor, Calendar, Ruler, Eye, Heart, GitCompare, Share, Star,
    TrendingUp, Play, Zap, Wind,
    Waves, Ship, Navigation, Route, Search,
    Gauge, Shield, MoveHorizontal, ArrowDownToLine, Clock, CheckCircle
  } from '@lucide/svelte';
  import { goto } from '$app/navigation';
  import { authStore } from '$lib/stores/authStore.svelte';
  import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
  import { notifications } from '$lib/stores/toastStore.svelte';
  import type { BoatListing } from '$lib/types/boat';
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
  import { getFocalPointStyle } from '$lib/utils/image';
  import { fade, scale } from 'svelte/transition';
  import { cubicOut } from 'svelte/easing';
  import LocationIntelligenceCard from '$lib/components/location/LocationIntelligenceCard.svelte';
  import MarketInsightsTooltip from '$lib/components/location/MarketInsightsTooltip.svelte';
  import TravelOptionsModal from '$lib/components/location/TravelOptionsModal.svelte';
  import GlossaryText from '$lib/components/atlas/GlossaryText.svelte';
  import { onMount } from 'svelte';
  import { apiService } from '$lib/services/apiService';

  interface Props {
    boat: BoatListing;
    onDetail?: () => void;
    onFavorite?: () => void;
    onCompare?: () => void;
    onDiscover?: () => void;
    isSelected?: boolean;
    isFavorite?: boolean;
    showQuickView?: boolean;
    viewMode?: 'grid' | 'list';
    showLocationIntelligence?: boolean;
    userLatitude?: number;
    userLongitude?: number;
    animationDelay?: number;
    semanticScore?: number;
    /** Short human-readable tags from the AI search — "Under budget", "Has solar", etc. */
    matchReasons?: string[];
    /** Override the detail-page href. Defaults to `/app/boat-listings/{id}`. Pass
     * `/boat-listings/{id}` for public routes. Required for SEO + a11y (right-click,
     * Ctrl+click). The `onDetail` callback still fires for analytics tracking. */
    detailHref?: string;
    /**
     * Pre-fetched location score, supplied by a parent that batched
     * `apiService.getLocationScores([...allBoatIds])` once for the whole
     * list/grid. Forwarded to `MarketInsightsTooltip` and
     * `LocationIntelligenceCard` so they skip their per-row fetch.
     */
    locationScore?: import('$lib/types/locationIntelligence').LocationScoreDto;
    /**
     * Signals "a parent is batching the location-score fetch; do not fall
     * back to per-row POSTs". List/grid contexts pass `true` so the page
     * makes exactly one batched `getLocationScores` call regardless of
     * how the batch timing races the per-row mounts. Fixes T-0451 D.
     * Defaults to `true` since BoatCard is always used in list/grid
     * contexts that hoist the batch.
     */
    disableLocationScoreFallback?: boolean;
  }

  let {
    boat,
    onDetail,
    onFavorite,
    onCompare,
    onDiscover,
    isSelected = false,
    isFavorite = false,
    showQuickView = true,
    viewMode = 'grid',
    showLocationIntelligence = true,
    userLatitude,
    userLongitude,
    animationDelay = 0,
    semanticScore,
    matchReasons,
    detailHref,
    locationScore,
    disableLocationScoreFallback = true
  }: Props = $props();

  let isHovered = $state(false);
  let imageError = $state(false);
  let currentImageIndex = $state(0);
  let showLocationDetails = $state(false);
  let showTravelModal = $state(false);

  // Subscription state for favorites limit
  let usage = $derived(subscriptionStore.usage);
  let favoritesUsed = $derived(usage?.favoritesUsed ?? 0);
  let maxFavorites = $derived(usage?.maxFavorites ?? -1);
  let hasReachedFavoritesLimit = $derived(!isFavorite && maxFavorites !== -1 && maxFavorites > 0 && favoritesUsed >= maxFavorites);

  // Derived values - using effective properties that leverage boat model data
  let mainImage = $derived(boat.images?.find(img => img.isPrimary) || boat.images?.[0]);
  let pricePerFoot = $derived(boat.price && boat.lengthOverall ? getPricePerFoot(boat.price, boat.lengthOverall) : boat.pricePerFoot);
  let boatAge = $derived(boat.year ? getBoatAge(boat.year) : undefined);
  let dealScore = $derived(boat.dealScore || 0);
  // Data-quality signal from the backend (fraction of core searchable specs
  // populated). Null when the field isn't present on the payload.
  let specCompletenessPct = $derived(
    boat.specCompleteness != null ? Math.round(boat.specCompleteness * 100) : null
  );

  // Deal-score badge cutoffs sourced from /api/deal-score-thresholds
  // (Constants/DealScoreThresholds.cs). Defaults match the backend buckets so
  // the badge renders correctly during the initial fetch on first paint.
  let greatDealMin = $state(70);
  let goodValueMin = $state(50);
  onMount(async () => {
    try {
      const result = await apiService.getDealScoreThresholds();
      const buckets = result.data;
      if (buckets && buckets.length > 0) {
        const great = buckets.find((b) => b.badgeLabel === 'Great Deal');
        const good = buckets.find((b) => b.badgeLabel === 'Good Value');
        if (great) greatDealMin = great.value;
        if (good) goodValueMin = good.value;
      }
    } catch {
      // keep defaults — they mirror the backend constants
    }
  });
  let hasVirtualTour = $derived(boat.virtualTourUrl !== undefined && boat.virtualTourUrl !== null);
  
  // Helper to get the actual boat listing ID (handles both BoatListing and FavoriteBoatDto)
  // FavoriteBoatDto has boatId/BoatId for the actual listing, id for the favorite record
  let boatListingId = $derived((boat as BoatListing & { boatId?: number; BoatId?: number }).BoatId ?? (boat as BoatListing & { boatId?: number }).boatId ?? boat.id);

  // SEO + a11y: card navigation must be a real <a href>, not an onclick handler.
  // Default points at the authenticated app route; public pages override via prop.
  let resolvedDetailHref = $derived(detailHref ?? `/app/boat-listings/${boatListingId}`);

  // Build a clean search URL for the Discover button — only the make/model
  // (and a +/- 5 year window when present) so the resulting filter set is
  // intentionally broad and shareable, not a noisy clone of the current
  // filter state. Used as the anchor's href so middle-click/right-click and
  // SEO crawlers see a real URL even when no onDiscover callback is wired.
  let discoverHref = $derived.by(() => {
    const params = new URLSearchParams();
    const make = boat.boat?.make ?? boat.make;
    const model = boat.boat?.model ?? boat.model;
    if (make && make !== 'Unknown') params.set('make', make);
    if (model && model !== 'Unknown') params.set('model', model);
    if (boat.year && boat.year > 0) {
      params.set('minYear', String(boat.year - 5));
      params.set('maxYear', String(boat.year + 5));
    }
    const qs = params.toString();
    return qs ? `/app/boat-listings?${qs}` : '/app/boat-listings';
  });

  // Effective values that use boat model data when available
  let effectiveMake = $derived(boat.boat?.make ?? boat.make ?? 'Unknown');
  let effectiveModel = $derived(boat.boat?.model ?? boat.model ?? 'Unknown');
  let effectiveDesigner = $derived(boat.boat?.designerFull ?? boat.boat?.designer);
  let effectiveRigType = $derived(boat.boat?.riggingTypeDetailed ?? boat.rigType ?? 'N/A');
  let effectiveHullType = $derived(boat.boat?.hullTypeDetailed);
  let effectiveComfortRatio = $derived(boat.boat?.comfortRatio);
  let effectiveCapsizeScreening = $derived(boat.boat?.capsizeScreeningFormula);
  let effectiveHullSpeed = $derived(boat.boat?.hullSpeed);

  function handleImageError() {
    imageError = true;
  }

  function nextImage(e: Event) {
    e.stopPropagation();
    if (boat.images && boat.images.length > 1) {
      currentImageIndex = (currentImageIndex + 1) % boat.images.length;
    }
  }

  function handleCardClick() {
    if (onDetail) {
      onDetail();
    }
  }

  function handleFavoriteClick(e: Event) {
    e.stopPropagation();
    // If already a favorite, allow removal. If not a favorite and at limit, show upgrade prompt
    if (!isFavorite && hasReachedFavoritesLimit) {
      // Show a toast notification so the user gets immediate feedback
      notifications.add({
        type: 'error',
        title: 'Favorites Limit Reached',
        message: 'Favorites limit reached. Remove some favorites to add more.',
        duration: 5000
      });
      subscriptionStore.handleLimitError({
        success: false,
        error: 'subscription_limit_reached',
        data: {
          feature: 'favorites',
          currentUsage: favoritesUsed,
          limit: maxFavorites,
          suggestedPlan: 'basic',
          suggestedPlanName: 'Basic'
        }
      });
      return;
    }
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

  function handleDiscoverClick(e: Event) {
    e.stopPropagation();
    if (onDiscover) {
      // Custom handler takes precedence — suppress default <a href>
      // navigation so the parent can drive the experience (e.g. open a
      // similar-listings drawer instead of navigating).
      e.preventDefault();
      onDiscover();
    }
  }

  function handleShare(e: Event) {
    e.stopPropagation();
    if (navigator.share) {
      navigator.share({
        title: `${boat.year} ${effectiveMake} ${effectiveModel}`,
        text: `Check out this ${boat.year} ${effectiveMake} ${effectiveModel} for ${formatPrice(boat.price || 0)}`,
        url: window.location.href
      });
    }
  }

  function handleLocationClick(e: Event) {
    e.stopPropagation();
    showLocationDetails = !showLocationDetails;
  }

  function handleTravelClick(e: Event) {
    e.stopPropagation();
    // T-0395: TravelOptionsModal fires `/api/locationintelligence/travel-analysis/{id}`
    // which requires auth. On public /boat-listings (unauthenticated viewers),
    // route to login with a returnUrl rather than opening a modal that would
    // 401 immediately. Mirrors T-0392 spec point 3 — locked CTAs prompt login.
    if (!authStore.isAuthenticated) {
      e.preventDefault();
      const returnUrl = encodeURIComponent(window.location.pathname + window.location.search);
      goto(`/login?returnUrl=${returnUrl}`);
      return;
    }
    showTravelModal = true;
  }

  function handleViewModelDetails(e: Event) {
    e.stopPropagation();
    // Navigate directly to boat model details if boatId is available
    if (boat.boatId) {
      goto(`/app/boats/${boat.boatId}`);
      return;
    }
    // Fallback: Navigate to boats page with make/model filters
    const params = new URLSearchParams();
    if (effectiveMake && effectiveMake !== 'Unknown') params.set('make', effectiveMake);
    if (effectiveModel && effectiveModel !== 'Unknown') params.set('model', effectiveModel);
    goto(`/app/boats?${params.toString()}`);
  }
</script>

{#if viewMode === 'grid'}
  <Card.Root
    class={cn(
      "group relative overflow-hidden transition-all duration-500 shadow-sm hover:shadow-ocean-lg",
      "bg-card hover:scale-[1.03] hover:-translate-y-2",
      "active:scale-[0.98] active:shadow-md",
      "hover:bg-gradient-to-br hover:from-card hover:to-card/95",
      "border-2 border-transparent hover:border-ocean-300/60 dark:hover:border-ocean-700/60",
      "before:absolute before:top-0 before:left-0 before:right-0 before:h-[2px] before:bg-gradient-to-r before:from-ocean-400 before:via-aqua-400 before:to-ocean-400 before:opacity-0 hover:before:opacity-100 before:transition-opacity before:z-10",
      isSelected && "ring-2 ring-primary ring-offset-2 border-primary/30",
      "h-full flex flex-col transform-gpu"
    )}
    onmouseenter={() => isHovered = true}
    onmouseleave={() => isHovered = false}
    data-testid="boat-card"
  >
    <!-- Stretched anchor: real href so search engines crawl it and users can
         right-click / Ctrl+click to open in a new tab. Interactive children
         (buttons, tooltips, image arrows) sit at higher z-index and stop
         propagation so their clicks don't trigger navigation. The onDetail
         callback still fires for analytics tracking; we don't preventDefault. -->
    <a
      href={resolvedDetailHref}
      class="absolute inset-0 z-0"
      onclick={handleCardClick}
      aria-label="View boat listing details for {boat.year || ''} {effectiveMake} {effectiveModel}"
    ></a>

    <!-- Image Section -->
    <div class="relative h-56 min-h-[224px] overflow-hidden bg-muted">
      {#if boat.images && boat.images.length > 0 && !imageError}
        {@const currentImage = boat.images[currentImageIndex]}
        <img
          src={currentImage?.url || mainImage?.url}
          alt="{boat.year} {effectiveMake} {effectiveModel}"
          class="w-full h-full object-cover transition-all duration-700 group-hover:scale-110 group-hover:brightness-105"
          style="object-position: {getFocalPointStyle(currentImage?.focalPointX, currentImage?.focalPointY)}"
          onerror={handleImageError}
          loading="lazy"
          decoding="async"
          data-testid="boat-image"
        />

        <!-- Image Navigation Arrows -->
        {#if boat.images.length > 1}
          <button type="button"
            onclick={(e) => {
              e.stopPropagation();
              const len = boat.images?.length || 0;
              currentImageIndex = currentImageIndex > 0 ? currentImageIndex - 1 : len - 1;
            }}
            class="absolute left-2 top-1/2 -translate-y-1/2 w-8 h-8 flex items-center justify-center bg-black/50 hover:bg-black/70 text-white rounded-full opacity-0 group-hover:opacity-100 transition-opacity z-10"
            aria-label="Previous image"
          >
            <svg class="w-5 h-5" fill="none" viewBox="0 0 24 24" stroke="currentColor"><path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M15 19l-7-7 7-7"/></svg>
          </button>
          <button type="button"
            onclick={(e) => {
              e.stopPropagation();
              const len = boat.images?.length || 0;
              currentImageIndex = currentImageIndex < len - 1 ? currentImageIndex + 1 : 0;
            }}
            class="absolute right-2 top-1/2 -translate-y-1/2 w-8 h-8 flex items-center justify-center bg-black/50 hover:bg-black/70 text-white rounded-full opacity-0 group-hover:opacity-100 transition-opacity z-10"
            aria-label="Next image"
          >
            <svg class="w-5 h-5" fill="none" viewBox="0 0 24 24" stroke="currentColor"><path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 5l7 7-7 7"/></svg>
          </button>

          <!-- Image Navigation Dots -->
          <div class="absolute bottom-2 left-1/2 -translate-x-1/2 flex gap-1.5 bg-black/50 rounded-full px-3 py-1.5">
            {#each boat.images as _, idx}
              <button type="button"
                onclick={(e) => {
                  e.stopPropagation();
                  currentImageIndex = idx;
                }}
                onkeydown={(e) => {
                  if (e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault();
                    e.stopPropagation();
                    currentImageIndex = idx;
                  }
                }}
                class={cn(
                  "w-2 h-2 rounded-full transition-all",
                  idx === currentImageIndex ? "bg-white w-4" : "bg-white/50 hover:bg-white/80"
                )}
                aria-label="View image {idx + 1}"
              ></button>
            {/each}
          </div>

          <!-- Image Counter -->
          <div class="absolute top-2 right-2 bg-black/50 text-white text-xs px-2 py-1 rounded-full z-10">
            {currentImageIndex + 1} / {boat.images.length}
          </div>
        {/if}
      {:else}
        <div class="w-full h-full bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-900 dark:to-aqua-900 flex items-center justify-center">
          <Anchor class="w-16 h-16 text-ocean-400 dark:text-ocean-600" />
        </div>
      {/if}

      <!-- Bottom gradient overlay for badge contrast -->
      <div class="absolute bottom-0 left-0 right-0 h-20 bg-gradient-to-t from-black/40 to-transparent pointer-events-none"></div>

      <!-- Status Badges -->
      <div class="absolute top-3 left-3 flex flex-col gap-2 z-[50]">
        {#if showLocationIntelligence && (boat.city || boat.state || boat.country)}
          <MarketInsightsTooltip boatId={boatListingId} location="{boat.city}, {boat.state}" {locationScore} disableFallbackFetch={disableLocationScoreFallback}>
            <Badge class="shadow-glass bg-gradient-to-r from-emerald-500 to-teal-500 text-white border-0 cursor-help">
              <MapPin class="w-3 h-3 mr-1" />
              {boat.city || ''}{boat.state ? `, ${boat.state}` : ''}{boat.country && !boat.state ? `, ${boat.country}` : ''}
            </Badge>
          </MarketInsightsTooltip>
        {/if}
        {#if boat.isProFeature}
          <Badge class="shadow-glass bg-gradient-to-r from-yellow-500 to-orange-500 text-white border-0">
            <Star class="w-3 h-3 mr-1" />
            Featured
          </Badge>
        {/if}

        {#if hasVirtualTour}
          <Badge variant="secondary" class="shadow-glass bg-purple-500/90 text-white border-0">
            <Play class="w-3 h-3 mr-1" />
            Virtual Tour
          </Badge>
        {/if}

        {#if dealScore >= greatDealMin}
          <Badge variant="secondary" class="shadow-glass bg-gradient-to-r from-yellow-500 to-amber-500 text-white border-0">
            <Zap class="w-3 h-3 mr-1" />
            Great Deal
          </Badge>
        {:else if dealScore >= goodValueMin}
          <Badge variant="secondary" class="shadow-glass bg-green-500/90 text-white border-0">
            <TrendingUp class="w-3 h-3 mr-1" />
            Good Value
          </Badge>
        {/if}

        {#if semanticScore !== undefined && semanticScore > 0}
          <Badge variant="secondary" class="shadow-glass bg-gradient-to-r from-purple-500 to-indigo-500 text-white border-0">
            <Search class="w-3 h-3 mr-1" />
            {Math.round(semanticScore * 100)}% match
          </Badge>
        {/if}

        {#if matchReasons && matchReasons.length > 0}
          <!-- Deterministic match-reason pills from the AI search — "Under budget", "Has solar", etc. -->
          <div class="flex flex-wrap gap-1 max-w-[calc(100%-0.5rem)]">
            {#each matchReasons.slice(0, 3) as reason}
              <span
                class="px-1.5 py-0.5 rounded-md bg-emerald-100/95 dark:bg-emerald-900/60 text-emerald-700 dark:text-emerald-200 text-[10px] font-semibold shadow-sm backdrop-blur-sm"
                data-testid="match-reason"
              >
                {reason}
              </span>
            {/each}
          </div>
        {/if}
      </div>

      <!-- Quick Actions - High z-index to ensure clickability -->
      <div class="absolute top-3 right-3 flex gap-2 opacity-0 group-hover:opacity-100 transition-all duration-300 translate-y-2 group-hover:translate-y-0 z-[100] pointer-events-auto">
        <Button.Root
          variant="ghost"
          size="icon"
          class={cn(
            "backdrop-blur-md shadow-glass hover:scale-110 active:scale-75 transition-all duration-200 pointer-events-auto",
            isFavorite
              ? "bg-coral-500 hover:bg-coral-600 scale-110 shadow-lg shadow-coral-500/50 ring-2 ring-coral-300 dark:ring-coral-700"
              : "bg-card/95 dark:bg-gray-900/95 hover:bg-white dark:hover:bg-gray-900"
          )}
          onclick={handleFavoriteClick}
          title={isFavorite ? 'Remove from favorites' : 'Add to favorites'}
          data-testid="favorite-button"
          aria-pressed={isFavorite ? 'true' : 'false'}
          data-active={isFavorite ? 'true' : undefined}
        >
          <Heart class={cn("w-4 h-4 transition-all", isFavorite ? "fill-white text-white scale-110" : "")} />
        </Button.Root>

        {#if onDiscover}
          <a
            href={discoverHref}
            class="inline-flex items-center justify-center h-9 w-9 rounded-md bg-card/95 dark:bg-gray-900/95 backdrop-blur-md shadow-glass hover:bg-white dark:hover:bg-gray-900 hover:scale-110 active:scale-90 transition-all duration-200 pointer-events-auto"
            onclick={handleDiscoverClick}
            title="Discover similar listings"
            aria-label="Discover similar listings"
          >
            <Search class="w-4 h-4 text-blue-600" />
          </a>
        {/if}

        <Button.Root
          variant="ghost"
          size="icon"
          class={cn(
            "backdrop-blur-md shadow-glass hover:scale-110 active:scale-90 transition-all duration-200 pointer-events-auto",
            isSelected
              ? "bg-primary/20 ring-2 ring-primary/50"
              : "bg-card/95 dark:bg-gray-900/95 hover:bg-white dark:hover:bg-gray-900"
          )}
          onclick={handleCompareClick}
          title={isSelected ? 'Remove from comparison' : 'Add to comparison'}
          data-testid="compare-button"
          aria-pressed={isSelected ? 'true' : 'false'}
        >
          <GitCompare class={cn("w-4 h-4", isSelected && "text-primary")} />
        </Button.Root>

        <Button.Root
          variant="ghost"
          size="icon"
          class="bg-card/95 dark:bg-gray-900/95 backdrop-blur-md shadow-glass hover:bg-white dark:hover:bg-gray-900 hover:scale-110 active:scale-90 transition-all duration-200 pointer-events-auto"
          onclick={handleShare}
          title="Share listing"
        >
          <Share class="w-4 h-4" />
        </Button.Root>

        {#if showLocationIntelligence}
          <Button.Root
            variant="ghost"
            size="icon"
            class="bg-card/95 dark:bg-gray-900/95 backdrop-blur-md shadow-glass hover:bg-white dark:hover:bg-gray-900 hover:scale-110 active:scale-90 transition-all duration-200 pointer-events-auto"
            onclick={handleTravelClick}
            title="Travel options"
          >
            <Route class="w-4 h-4" />
          </Button.Root>
        {/if}
      </div>

      <!-- Price Badge -->
      <div class="absolute bottom-3 right-3">
        <div class="bg-neutral-900/90 dark:bg-black/90 backdrop-blur-md text-white px-4 py-2 rounded-xl shadow-glass border border-white/20 transition-all duration-300 group-hover:bg-neutral-900/95 dark:group-hover:bg-black/95 group-hover:scale-105 hover:scale-105" data-testid="boat-price">
          <div class="text-lg font-bold" data-testid="boat-price-value">{formatPrice(boat.price || 0)}</div>
          {#if pricePerFoot}
            <div class="text-xs opacity-90">{formatPrice(pricePerFoot)}/ft</div>
          {/if}
        </div>
      </div>
    </div>

    <!-- Content Section -->
    <Card.Header class="space-y-2">
      <div class="flex items-start justify-between gap-2">
        <div class="flex-1 min-w-0">
          <h3 class="font-semibold text-lg line-clamp-1 group-hover:text-primary transition-colors" data-testid="boat-title">
            {boat.year || 'Unknown'} {effectiveMake} {effectiveModel}
          </h3>
          <div class="flex items-center gap-2 text-sm text-muted-foreground" data-testid="boat-location">
            {#if showLocationIntelligence}
              <MarketInsightsTooltip boatId={boatListingId} location="{boat.city}, {boat.state}" {locationScore} disableFallbackFetch={disableLocationScoreFallback}>
                <div class="flex items-center gap-1 cursor-help hover:text-primary transition-colors">
                  <MapPin class="w-3.5 h-3.5" />
                  <span class="line-clamp-1">{boat.city || 'Unknown'}, {boat.state || ''}</span>
                </div>
              </MarketInsightsTooltip>
            {:else}
              <MapPin class="w-3.5 h-3.5" />
              <span class="line-clamp-1">{boat.city || 'Unknown'}, {boat.state || ''}</span>
            {/if}
          </div>
        </div>
      </div>

      <!-- Key Specs -->
      <div class="grid grid-cols-3 gap-x-3 gap-y-1.5 text-xs">
        <div class="flex items-center gap-1">
          <Ruler class="w-3 h-3 text-muted-foreground flex-shrink-0" />
          <span class="font-medium">{boat.lengthOverall ? formatLength(boat.lengthOverall) : 'N/A'}</span>
        </div>
        {#if boat.beam}
          <div class="flex items-center gap-1">
            <MoveHorizontal class="w-3 h-3 text-muted-foreground flex-shrink-0" />
            <span class="font-medium">{boat.beam}' beam</span>
          </div>
        {/if}
        {#if boat.draft}
          <div class="flex items-center gap-1">
            <ArrowDownToLine class="w-3 h-3 text-muted-foreground flex-shrink-0" />
            <span class="font-medium">{boat.draft}' draft</span>
          </div>
        {/if}
        <div class="flex items-center gap-1">
          <Wind class="w-3 h-3 text-muted-foreground flex-shrink-0" />
          <span class="truncate"><GlossaryText text={effectiveRigType} /></span>
        </div>
        <div class="flex items-center gap-1">
          <Calendar class="w-3 h-3 text-muted-foreground flex-shrink-0" />
          <span>{boatAge ? `${boatAge}y` : 'N/A'}</span>
        </div>
        {#if boat.engineHP}
          <div class="flex items-center gap-1">
            <Gauge class="w-3 h-3 text-muted-foreground flex-shrink-0" />
            <span class="font-medium">{boat.engineHP}hp</span>
          </div>
        {/if}
      </div>

      <!-- Condition & Freshness Strip -->
      {#if boat.condition || boat.hullMaterial || boat.daysOnMarket || boat.hasPriceReduction || specCompletenessPct !== null}
        <div class="flex items-center gap-3 text-xs text-muted-foreground flex-wrap">
          {#if specCompletenessPct !== null}
            <Tooltip.Root>
              <Tooltip.Trigger>
                <span
                  class={cn(
                    'flex items-center gap-1 font-medium',
                    specCompletenessPct >= 70 ? 'text-green-600 dark:text-green-400'
                      : specCompletenessPct >= 40 ? 'text-amber-600 dark:text-amber-400'
                      : 'text-muted-foreground'
                  )}
                  data-testid="spec-completeness"
                >
                  <CheckCircle class="w-3 h-3" />
                  {specCompletenessPct}% specs
                </span>
              </Tooltip.Trigger>
              <Tooltip.Content>
                <p>{specCompletenessPct}% of the core searchable specifications are filled for this listing</p>
              </Tooltip.Content>
            </Tooltip.Root>
          {/if}
          {#if boat.condition}
            <span class="flex items-center gap-1">
              <CheckCircle class="w-3 h-3 text-green-500" />
              {boat.condition}
            </span>
          {/if}
          {#if boat.hullMaterial}
            <span class="flex items-center gap-1">
              <Anchor class="w-3 h-3" />
              {boat.hullMaterial}
            </span>
          {/if}
          {#if boat.daysOnMarket}
            <span class="flex items-center gap-1">
              <Clock class="w-3 h-3" />
              {boat.daysOnMarket}d listed
            </span>
          {/if}
          {#if boat.hasPriceReduction}
            <Badge class="bg-red-100 text-red-700 dark:bg-red-900/50 dark:text-red-300 border-red-200 dark:border-red-800 text-[10px] px-1.5 py-0">
              Price Reduced
            </Badge>
          {/if}
        </div>
      {/if}
    </Card.Header>

    <!-- Ratings Section — 2x2 grid -->
    {#if boat.blueWaterRating || dealScore > 0 || effectiveComfortRatio || effectiveHullSpeed}
      <Card.Content class="pt-0 pb-2">
        <div class="grid grid-cols-2 gap-2">
          {#if boat.blueWaterRating}
            <Tooltip.Root>
              <Tooltip.Trigger>
                <div class="text-center p-2 rounded-xl bg-gradient-to-br from-ocean-50 to-ocean-100 dark:from-ocean-950/50 dark:to-ocean-900/30 border border-ocean-200 dark:border-ocean-800 hover:shadow-lg transition-all duration-300 hover:scale-105">
                  <Waves class="w-4 h-4 mx-auto mb-0.5 text-ocean-600 dark:text-ocean-400" />
                  <div class="text-sm font-bold tabular-nums text-ocean-700 dark:text-ocean-300">
                    {typeof boat.blueWaterRating === 'number' ? boat.blueWaterRating.toFixed(1) : boat.blueWaterRating?.overallScore?.toFixed(1) || 'N/A'}
                  </div>
                  <div class="text-[10px] font-medium text-ocean-600 dark:text-ocean-400">Blue Water</div>
                </div>
              </Tooltip.Trigger>
              <Tooltip.Content>
                <p>Blue Water Rating: {getRatingLabel(typeof boat.blueWaterRating === 'number' ? boat.blueWaterRating : boat.blueWaterRating?.overallScore || 0)}</p>
              </Tooltip.Content>
            </Tooltip.Root>
          {/if}

          {#if dealScore > 0}
            <Tooltip.Root>
              <Tooltip.Trigger>
                <div class="text-center p-2 rounded-xl bg-gradient-to-br from-green-50 to-green-100 dark:from-green-950/50 dark:to-green-900/30 border border-green-200 dark:border-green-800 hover:shadow-lg transition-all duration-300 hover:scale-105">
                  <TrendingUp class="w-4 h-4 mx-auto mb-0.5 text-green-600 dark:text-green-400" />
                  <div class="text-sm font-bold tabular-nums text-green-700 dark:text-green-300">
                    {dealScore.toFixed(1)}
                  </div>
                  <div class="text-[10px] font-medium text-green-600 dark:text-green-400">Deal Score</div>
                </div>
              </Tooltip.Trigger>
              <Tooltip.Content>
                <p>Deal Score: {getRatingLabel(dealScore)}</p>
              </Tooltip.Content>
            </Tooltip.Root>
          {/if}

          {#if effectiveComfortRatio}
            <Tooltip.Root>
              <Tooltip.Trigger>
                <div class="text-center p-2 rounded-xl bg-gradient-to-br from-purple-50 to-purple-100 dark:from-purple-950/50 dark:to-purple-900/30 border border-purple-200 dark:border-purple-800 hover:shadow-lg transition-all duration-300 hover:scale-105">
                  <Shield class="w-4 h-4 mx-auto mb-0.5 text-purple-600 dark:text-purple-400" />
                  <div class="text-sm font-bold tabular-nums text-purple-700 dark:text-purple-300">
                    {effectiveComfortRatio.toFixed(1)}
                  </div>
                  <div class="text-[10px] font-medium text-purple-600 dark:text-purple-400">Comfort</div>
                </div>
              </Tooltip.Trigger>
              <Tooltip.Content>
                <p>Motion Comfort Ratio — higher is more comfortable</p>
              </Tooltip.Content>
            </Tooltip.Root>
          {/if}

          {#if effectiveHullSpeed}
            <Tooltip.Root>
              <Tooltip.Trigger>
                <div class="text-center p-2 rounded-xl bg-gradient-to-br from-amber-50 to-amber-100 dark:from-amber-950/50 dark:to-amber-900/30 border border-amber-200 dark:border-amber-800 hover:shadow-lg transition-all duration-300 hover:scale-105">
                  <Gauge class="w-4 h-4 mx-auto mb-0.5 text-amber-600 dark:text-amber-400" />
                  <div class="text-sm font-bold tabular-nums text-amber-700 dark:text-amber-300">
                    {effectiveHullSpeed.toFixed(1)}
                  </div>
                  <div class="text-[10px] font-medium text-amber-600 dark:text-amber-400">Hull Spd</div>
                </div>
              </Tooltip.Trigger>
              <Tooltip.Content>
                <p>Theoretical hull speed in knots</p>
              </Tooltip.Content>
            </Tooltip.Root>
          {/if}
        </div>
      </Card.Content>
    {/if}

    <!-- Action Buttons - Always visible -->
    <Card.Content class="pt-0 pb-4 mt-auto relative z-10">
      <div class="flex flex-col gap-2">
        <Button.Root
          size="lg"
          href={resolvedDetailHref}
          class="w-full min-h-[40px] px-4 py-2 bg-gradient-to-r from-ocean-500 to-aqua-500 hover:from-ocean-600 hover:to-aqua-600 text-white shadow-lg hover:shadow-xl active:scale-[0.97] transition-all duration-300 relative z-20 pointer-events-auto font-medium text-sm flex items-center justify-center"
          onclick={handleCardClick}
          data-testid="view-details"
        >
          <Eye class="w-4 h-4 mr-2 flex-shrink-0" />
          <span class="whitespace-nowrap">View Details</span>
        </Button.Root>

        <div class="flex gap-2">
          <Button.Root
            variant="outline"
            size="sm"
            class={cn(
              "flex-1 min-h-[36px] px-3 py-1.5 border-2 active:scale-[0.97] transition-all duration-300 relative z-20 pointer-events-auto font-medium text-xs",
              isSelected
                ? "border-primary bg-primary/10 text-primary hover:bg-primary/20"
                : "border-ocean-200 dark:border-ocean-700 text-ocean-600 dark:text-ocean-400 hover:bg-ocean-50 dark:hover:bg-ocean-900/30 hover:border-ocean-300"
            )}
            onclick={handleCompareClick}
            data-testid="compare-button-bottom"
            aria-pressed={isSelected ? 'true' : 'false'}
          >
            <GitCompare class="w-3.5 h-3.5 mr-1.5 flex-shrink-0" />
            <span>{isSelected ? 'Comparing' : 'Compare'}</span>
          </Button.Root>

          {#if effectiveMake !== 'Unknown' || effectiveModel !== 'Unknown'}
            <Button.Root
              variant="outline"
              size="sm"
              class="flex-1 min-h-[36px] px-3 py-1.5 border-2 border-blue-200 dark:border-blue-700 text-blue-600 dark:text-blue-400 hover:bg-blue-50 dark:hover:bg-blue-900/30 hover:border-blue-300 active:scale-[0.97] transition-all duration-300 relative z-20 pointer-events-auto font-medium text-xs"
              onclick={handleViewModelDetails}
            >
              <Ship class="w-3.5 h-3.5 mr-1.5 flex-shrink-0" />
              <span>Model Specs</span>
            </Button.Root>
          {/if}
        </div>
      </div>
    </Card.Content>

    <!-- Location Intelligence Overlay -->
    {#if showLocationIntelligence && showLocationDetails}
      <div 
        class="absolute inset-0 bg-neutral-900/80 dark:bg-black/80 backdrop-blur-sm p-4 flex items-center justify-center z-30"
        transition:fade={{ duration: 200 }}
        role="dialog"
        aria-label="Location intelligence details"
        tabindex="-1"
        onclick={(e) => {
          e.stopPropagation();
          showLocationDetails = false;
        }}
        onkeydown={(e) => {
          if (e.key === 'Escape') {
            showLocationDetails = false;
          }
        }}
      >
        <div 
          onclick={(e) => e.stopPropagation()} 
          class="max-w-md w-full"
          onkeydown={(e) => e.stopPropagation()}
          role="presentation"
        >
          <LocationIntelligenceCard
            boatId={boatListingId}
            boatLocation="{boat.city}, {boat.state}"
            boatPrice={boat.price}
            {userLatitude}
            {userLongitude}
            compact={false}
            onClick={() => showLocationDetails = false}
            {locationScore}
            disableFallbackFetch={disableLocationScoreFallback}
          />
        </div>
      </div>
    {/if}
  </Card.Root>

{:else}
  <!-- List View -->
  <Card.Root
    class={cn(
      "group relative overflow-hidden transition-all duration-300 hover:shadow-ocean-lg hover:-translate-y-0.5 active:translate-y-0 active:shadow-md",
      isSelected && "ring-2 ring-primary ring-offset-2"
    )}
    data-testid="boat-card"
  >
    <!-- Stretched anchor for SEO + a11y; interactive children sit above via z-index. -->
    <a
      href={resolvedDetailHref}
      class="absolute inset-0 z-0"
      onclick={handleCardClick}
      aria-label="View boat listing details for {boat.year || ''} {effectiveMake} {effectiveModel}"
    ></a>
    <div class="relative z-10 flex gap-4 p-4">
      <!-- Image -->
      <div class="relative w-48 h-32 flex-shrink-0 overflow-hidden rounded-lg bg-muted">
        {#if boat.images && boat.images.length > 0 && !imageError}
          <img
            src={mainImage?.url}
            alt="{boat.year} {effectiveMake} {effectiveModel}"
            class="w-full h-full object-cover group-hover:scale-105 transition-transform duration-500"
            style="object-position: {getFocalPointStyle(mainImage?.focalPointX, mainImage?.focalPointY)}"
            onerror={handleImageError}
            loading="lazy"
            decoding="async"
            data-testid="boat-image"
          />
        {:else}
          <div class="w-full h-full bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-900 dark:to-aqua-900 flex items-center justify-center">
            <Anchor class="w-12 h-12 text-ocean-400 dark:text-ocean-600" />
          </div>
        {/if}

        {#if boat.isProFeature}
          <div class="absolute top-2 left-2">
            <Badge class="shadow-glass bg-gradient-to-r from-yellow-500 to-orange-500 text-white border-0">
              <Star class="w-3 h-3" />
            </Badge>
          </div>
        {/if}
      </div>

      <!-- Content -->
      <div class="flex-1 min-w-0">
        <div class="flex items-start justify-between gap-4">
          <div class="flex-1">
            <h3 class="font-semibold text-lg group-hover:text-primary transition-colors" data-testid="boat-title">
              {boat.year || 'Unknown'} {effectiveMake} {effectiveModel}
            </h3>
            <div class="flex items-center gap-4 text-sm text-muted-foreground mt-1" data-testid="boat-location">
              {#if showLocationIntelligence}
                <MarketInsightsTooltip boatId={boatListingId} location="{boat.city}, {boat.state}" {locationScore} disableFallbackFetch={disableLocationScoreFallback}>
                  <span class="flex items-center gap-1 cursor-help hover:text-primary transition-colors">
                    <MapPin class="w-3.5 h-3.5" />
                    {boat.city || 'Unknown'}, {boat.state || ''}
                  </span>
                </MarketInsightsTooltip>
              {:else}
                <span class="flex items-center gap-1">
                  <MapPin class="w-3.5 h-3.5" />
                  {boat.city || 'Unknown'}, {boat.state || ''}
                </span>
              {/if}
              <span class="flex items-center gap-1">
                <Ruler class="w-3.5 h-3.5" />
                {boat.lengthOverall ? formatLength(boat.lengthOverall) : 'N/A'}
              </span>
              <span class="flex items-center gap-1">
                <Wind class="w-3.5 h-3.5" />
                <GlossaryText text={effectiveRigType} />
              </span>
            </div>
          </div>

          <div class="text-right" data-testid="boat-price">
            <div class="text-xl font-bold" data-testid="boat-price-value">{formatPrice(boat.price || 0)}</div>
            {#if pricePerFoot}
              <div class="text-sm text-muted-foreground">{formatPrice(pricePerFoot)}/ft</div>
            {/if}
          </div>
        </div>

        <!-- Ratings -->
        {#if boat.blueWaterRating || dealScore > 0}
          <div class="flex gap-4 mt-3">
            {#if boat.blueWaterRating}
              <div class="flex items-center gap-2">
                <Waves class="w-4 h-4 text-ocean-600 dark:text-ocean-400" />
                <span class="text-sm">
                  <span class="font-semibold">{typeof boat.blueWaterRating === 'number' ? boat.blueWaterRating.toFixed(1) : boat.blueWaterRating?.overallScore?.toFixed(1) || 'N/A'}</span>
                  <span class="text-muted-foreground ml-1">Blue Water</span>
                </span>
              </div>
            {/if}

            {#if dealScore > 0}
              <div class="flex items-center gap-2">
                <TrendingUp class="w-4 h-4 text-green-600 dark:text-green-400" />
                <span class="text-sm">
                  <span class="font-semibold">{dealScore.toFixed(1)}</span>
                  <span class="text-muted-foreground ml-1">Deal Score</span>
                </span>
              </div>
            {/if}
          </div>
        {/if}
      </div>

      <!-- Actions -->
      <div class="flex items-center gap-2">
        <Button.Root
          variant="ghost"
          size="icon"
          class={cn(
            "hover:scale-110 active:scale-75 transition-all duration-200",
            isFavorite && "bg-coral-500 hover:bg-coral-600 shadow-lg shadow-coral-500/50 ring-2 ring-coral-300 dark:ring-coral-700"
          )}
          onclick={handleFavoriteClick}
          title={isFavorite ? 'Remove from favorites' : 'Add to favorites'}
          data-testid="favorite-button"
          aria-pressed={isFavorite ? 'true' : 'false'}
          data-active={isFavorite ? 'true' : undefined}
        >
          <Heart class={cn("w-4 h-4 transition-all", isFavorite ? "fill-white text-white" : "")} />
        </Button.Root>

        <Button.Root
          variant="ghost"
          size="icon"
          class={cn(
            "hover:scale-110 active:scale-90 transition-all duration-200",
            isSelected && "bg-primary/20 ring-2 ring-primary/50"
          )}
          onclick={handleCompareClick}
          title={isSelected ? 'Remove from comparison' : 'Add to comparison'}
          data-testid="compare-button"
          aria-pressed={isSelected ? 'true' : 'false'}
        >
          <GitCompare class={cn("w-4 h-4", isSelected && "text-primary")} />
        </Button.Root>

        {#if showLocationIntelligence}
          <Button.Root
            variant="ghost"
            size="icon"
            class="hover:scale-110 active:scale-90 transition-all duration-200"
            onclick={handleTravelClick}
            title="Travel options"
          >
            <Route class="w-4 h-4" />
          </Button.Root>
        {/if}
      </div>
    </div>
  </Card.Root>
{/if}

<!-- Travel Options Modal -->
{#if showTravelModal}
  <TravelOptionsModal
    isOpen={showTravelModal}
    onClose={() => showTravelModal = false}
    boatId={boatListingId}
    boatTitle="{boat.year} {effectiveMake} {effectiveModel}"
    boatLocation="{boat.city}, {boat.state}"
  />
{/if}