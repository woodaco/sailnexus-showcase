<script lang="ts">
  import {
    Activity, Calendar, Ruler, Eye, Heart, GitCompare, Share,
    Award, Ship, Search, ChevronLeft, ChevronRight, DollarSign,
    Anchor, Wind, Shield, MoveHorizontal, ArrowDownToLine, Gauge,
    Target, Waves, Users, Droplets, Tag
  } from '@lucide/svelte';
  import type { Boat } from '$lib/types/boat';
  import { formatLength } from '$lib/types/boat';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import * as Tooltip from '$lib/components/ui/tooltip';
  import { cn } from '$lib/utils';
  import { getFocalPointStyle } from '$lib/utils/image';
  import BoatModelCardList from './BoatModelCardList.svelte';

  interface Props {
    boat: Boat;
    onView?: () => void;
    onCompare?: () => void;
    onFindListings?: () => void;
    onFavorite?: () => void;
    isSelected?: boolean;
    isFavorite?: boolean;
    viewMode?: 'grid' | 'list';
    animationDelay?: number;
    interactive?: boolean;
    showMarketAnalysis?: boolean;
    showComfortRating?: boolean;
    showConditionAnalysis?: boolean;
  }

  let {
    boat,
    onView,
    onCompare,
    onFindListings,
    onFavorite,
    isSelected = false,
    isFavorite = false,
    viewMode = 'grid',
    animationDelay = 0,
    interactive = true,
    showMarketAnalysis = false,
    showComfortRating = false,
    showConditionAnalysis = false
  }: Props = $props();

  let isHovered = $state(false);
  let failedImageIndices = $state(new Set<number>());
  let currentImageIndex = $state(0);

  // Derived values for boat model properties
  let mainImage = $derived(boat.images?.find(img => img.isPrimary) || boat.images?.[0]);
  let allImagesFailed = $derived(
    !boat.images || boat.images.length === 0 || failedImageIndices.size >= boat.images.length
  );
  let productionYears = $derived(
    boat.yearIntroduced && boat.yearDiscontinued
      ? `${boat.yearIntroduced}-${boat.yearDiscontinued}`
      : boat.yearIntroduced
        ? `${boat.yearIntroduced}+`
        : null
  );
  // Only show as "in production" if we have year data and no discontinuation date
  let isInProduction = $derived(boat.yearIntroduced && !boat.yearDiscontinued);
  // Check if we have year data to show production status
  let hasYearData = $derived(boat.yearIntroduced !== null && boat.yearIntroduced !== undefined);

  function handleImageError(index: number) {
    failedImageIndices = new Set([...failedImageIndices, index]);
    // Auto-advance to next valid image if current one failed
    if (boat.images && boat.images.length > 1) {
      const totalImages = boat.images.length;
      for (let i = 1; i < totalImages; i++) {
        const nextIdx = (index + i) % totalImages;
        if (!failedImageIndices.has(nextIdx)) {
          currentImageIndex = nextIdx;
          return;
        }
      }
    }
  }

  function nextImage(e: Event) {
    e.stopPropagation();
    if (boat.images && boat.images.length > 1) {
      currentImageIndex = (currentImageIndex + 1) % boat.images.length;
    }
  }

  function handleCardClick() {
    if (onView) {
      onView();
    }
  }

  function handleCompareClick(e: Event) {
    e.stopPropagation();
    if (onCompare) {
      onCompare();
    }
  }

  function handleFindListingsClick(e: Event) {
    e.stopPropagation();
    if (onFindListings) {
      onFindListings();
    }
  }

  function handleFavoriteClick(e: Event) {
    e.stopPropagation();
    if (onFavorite) {
      onFavorite();
    }
  }

  function handleShare(e: Event) {
    e.stopPropagation();
    if (navigator.share) {
      navigator.share({
        title: `${boat.make} ${boat.model}`,
        text: `Check out the ${boat.make} ${boat.model} specifications`,
        url: window.location.href
      });
    }
  }
</script>

{#if viewMode === 'grid'}
  <Card.Root
    class={cn(
      "group relative overflow-hidden transition-all duration-500 shadow-sm hover:shadow-ocean-lg",
      "bg-card hover:scale-[1.03] hover:-translate-y-2",
      "hover:bg-gradient-to-br hover:from-card hover:to-card/95",
      "border-2 border-transparent hover:border-ocean-300/60 dark:hover:border-ocean-700/60",
      "before:absolute before:top-0 before:left-0 before:right-0 before:h-[2px] before:bg-gradient-to-r before:from-ocean-400 before:via-aqua-400 before:to-ocean-400 before:opacity-0 hover:before:opacity-100 before:transition-opacity before:z-10",
      isSelected && "ring-2 ring-primary ring-offset-2 border-primary/30",
      "h-full flex flex-col transform-gpu"
    )}
    data-testid="boat-card"
    data-boat-id={boat.id}
    onmouseenter={() => isHovered = true}
    onmouseleave={() => isHovered = false}
  >
    <!-- Clickable overlay that doesn't interfere with buttons -->
    <div 
      class="absolute inset-0 cursor-pointer z-0" 
      onclick={handleCardClick}
      role="button"
      tabindex="0"
      onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') handleCardClick(); }}
      aria-label="View boat details"
    ></div>

    <!-- Image Section -->
    <div class="relative h-64 min-h-[256px] overflow-hidden bg-muted">
      {#if boat.images && boat.images.length > 0 && !allImagesFailed}
        {@const currentImage = boat.images[currentImageIndex]}
        <img
          src={currentImage?.processedSizes?.medium || currentImage?.url || mainImage?.processedSizes?.medium || mainImage?.url}
          alt="{boat.make} {boat.model}"
          class="w-full h-full object-cover transition-all duration-700 group-hover:scale-110 group-hover:brightness-105"
          style="object-position: {getFocalPointStyle(currentImage?.focalPointX, currentImage?.focalPointY)}"
          onerror={() => handleImageError(currentImageIndex)}
          loading="lazy"
        />

        <!-- Image Navigation Arrows -->
        {#if boat.images && boat.images.length > 1}
          <button type="button"
            onclick={(e) => {
              e.stopPropagation();
              const len = boat.images?.length || 0;
              let prev = currentImageIndex > 0 ? currentImageIndex - 1 : len - 1;
              // Skip failed images
              for (let i = 0; i < len; i++) {
                if (!failedImageIndices.has(prev)) break;
                prev = prev > 0 ? prev - 1 : len - 1;
              }
              currentImageIndex = prev;
            }}
            class="absolute left-2 top-1/2 -translate-y-1/2 w-8 h-8 flex items-center justify-center bg-black/50 hover:bg-black/70 text-white rounded-full opacity-0 group-hover:opacity-100 transition-opacity z-10"
            aria-label="Previous image"
          >
            <ChevronLeft class="w-5 h-5" />
          </button>
          <button type="button"
            onclick={(e) => {
              e.stopPropagation();
              const len = boat.images?.length || 0;
              let next = currentImageIndex < len - 1 ? currentImageIndex + 1 : 0;
              // Skip failed images
              for (let i = 0; i < len; i++) {
                if (!failedImageIndices.has(next)) break;
                next = next < len - 1 ? next + 1 : 0;
              }
              currentImageIndex = next;
            }}
            class="absolute right-2 top-1/2 -translate-y-1/2 w-8 h-8 flex items-center justify-center bg-black/50 hover:bg-black/70 text-white rounded-full opacity-0 group-hover:opacity-100 transition-opacity z-10"
            aria-label="Next image"
          >
            <ChevronRight class="w-5 h-5" />
          </button>

          <!-- Image Navigation Dots (only for non-failed images) -->
          <div class="absolute bottom-2 left-1/2 -translate-x-1/2 flex gap-1.5 bg-black/50 rounded-full px-3 py-1.5">
            {#each boat.images as _, idx}
              {#if !failedImageIndices.has(idx)}
                <button type="button"
                  onclick={(e) => {
                    e.stopPropagation();
                    currentImageIndex = idx;
                  }}
                  class={cn(
                    "w-2 h-2 rounded-full transition-all",
                    idx === currentImageIndex ? "bg-white w-4" : "bg-white/50 hover:bg-white/80"
                  )}
                  aria-label="View image {idx + 1}"
                ></button>
              {/if}
            {/each}
          </div>

          <!-- Image Counter (show valid count) -->
          {@const validCount = boat.images.length - failedImageIndices.size}
          {#if validCount > 1}
            <div class="absolute top-2 right-2 bg-black/50 text-white text-xs px-2 py-1 rounded-full">
              {[...boat.images.keys()].filter(i => !failedImageIndices.has(i)).indexOf(currentImageIndex) + 1} / {validCount}
            </div>
          {/if}
        {/if}
      {:else}
        <div class="w-full h-full bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-900 dark:to-aqua-900 flex items-center justify-center">
          <Ship class="w-12 h-12 text-ocean-400 dark:text-ocean-600" />
        </div>
      {/if}

      <!-- Bottom gradient overlay for badge contrast -->
      <div class="absolute bottom-0 left-0 right-0 h-24 bg-gradient-to-t from-black/50 to-transparent pointer-events-none"></div>

      <!-- Status Badges - Only show if we have data to support them -->
      {#if hasYearData || boat.designer}
        <div class="absolute top-3 left-3 flex flex-col gap-2">
          {#if hasYearData}
            {#if isInProduction}
              <Badge class="shadow-glass bg-gradient-to-r from-green-500 to-green-600 text-white border-0">
                <Activity class="w-3 h-3 mr-1" />
                In Production
              </Badge>
            {:else if boat.yearDiscontinued}
              <Badge variant="secondary" class="shadow-glass bg-gray-500/90 text-white border-0">
                <Calendar class="w-3 h-3 mr-1" />
                Classic ({boat.yearDiscontinued})
              </Badge>
            {/if}
          {/if}

          {#if boat.designer}
            <Badge variant="secondary" class="shadow-glass bg-blue-500/90 text-white border-0">
              <Award class="w-3 h-3 mr-1" />
              {boat.designer}
            </Badge>
          {/if}
        </div>
      {/if}

      <!-- Quick Actions - High z-index to ensure clickability -->
      <div class="absolute top-3 right-3 flex gap-2 opacity-0 group-hover:opacity-100 transition-all duration-300 translate-y-2 group-hover:translate-y-0 z-[100] pointer-events-auto">
        <Button.Root
          variant="ghost"
          size="icon"
          class={cn(
            "backdrop-blur-md shadow-glass hover:scale-110 transition-all duration-200 pointer-events-auto",
            isFavorite
              ? "bg-coral-500 hover:bg-coral-600 scale-110 shadow-lg shadow-coral-500/50 ring-2 ring-coral-300 dark:ring-coral-700"
              : "bg-white/95 dark:bg-gray-900/95 hover:bg-white dark:hover:bg-gray-900"
          )}
          onclick={handleFavoriteClick}
          title={isFavorite ? 'Remove from favorites' : 'Add to favorites'}
          data-testid="favorite-button"
        >
          <Heart class={cn("w-4 h-4 transition-all", isFavorite ? "fill-white text-white scale-110" : "")} />
        </Button.Root>

        {#if onFindListings}
          <Button.Root
            variant="ghost"
            size="icon"
            class="bg-white/95 dark:bg-gray-900/95 backdrop-blur-md shadow-glass hover:bg-white dark:hover:bg-gray-900 hover:scale-110 transition-all duration-200 pointer-events-auto"
            onclick={handleFindListingsClick}
            title="View listings for sale"
          >
            <Search class="w-4 h-4 text-blue-600" />
          </Button.Root>
        {/if}

        <Button.Root
          variant="ghost"
          size="icon"
          class="bg-white/95 dark:bg-gray-900/95 backdrop-blur-md shadow-glass hover:bg-white dark:hover:bg-gray-900 hover:scale-110 transition-all duration-200 pointer-events-auto"
          onclick={handleCompareClick}
          title={isSelected ? 'Remove from comparison' : 'Add to comparison'}
          data-testid="compare-button"
        >
          <GitCompare class={cn("w-4 h-4", isSelected && "text-primary")} />
        </Button.Root>

        <Button.Root
          variant="ghost"
          size="icon"
          class="bg-white/95 dark:bg-gray-900/95 backdrop-blur-md shadow-glass hover:bg-white dark:hover:bg-gray-900 hover:scale-110 transition-all duration-200 pointer-events-auto"
          onclick={handleShare}
          title="Share boat model"
        >
          <Share class="w-4 h-4" />
        </Button.Root>
      </div>

      <!-- Production Years Badge - Only show if we have year data -->
      {#if productionYears}
        <div class="absolute bottom-3 right-3">
          <div class="bg-neutral-900/90 dark:bg-black/90 backdrop-blur-md text-white px-4 py-2 rounded-xl shadow-glass border border-white/20 transition-all duration-300 group-hover:bg-neutral-900/95 dark:group-hover:bg-black/95 group-hover:scale-105">
            <div class="text-sm font-medium">Production</div>
            <div class="text-lg font-bold">{productionYears}</div>
            {#if boat.unitsBuilt}
              <div class="text-xs opacity-80">{boat.unitsBuilt.toLocaleString()} built</div>
            {/if}
          </div>
        </div>
      {/if}
    </div>

    <!-- Content Section -->
    <Card.Header class="space-y-2.5 flex-grow">
      <div class="flex items-start justify-between gap-2">
        <div class="flex-1 min-w-0">
          <h3 class="font-semibold text-lg line-clamp-1 group-hover:text-primary transition-colors" data-testid="boat-title">
            {boat.make} {boat.model}
          </h3>
          <div class="flex items-center gap-2 flex-wrap mt-0.5">
            {#if boat.builder}
              <div class="flex items-center gap-1.5 text-sm text-muted-foreground">
                <Award class="w-3.5 h-3.5 flex-shrink-0" />
                <span class="line-clamp-1">{boat.builder}</span>
              </div>
            {/if}
            {#if boat.category}
              <Badge variant="outline" class="text-[10px] px-1.5 py-0 border-ocean-300 dark:border-ocean-700 text-ocean-600 dark:text-ocean-400">
                <Tag class="w-2.5 h-2.5 mr-0.5" />
                {boat.category}
              </Badge>
            {/if}
          </div>
        </div>
      </div>

      <!-- Key Specifications Grid -->
      {#if boat.lengthOverall || boat.beam || boat.draft || boat.displacement || boat.riggingTypeDetailed || boat.rigType || boat.hullMaterial}
        <div class="grid grid-cols-3 gap-x-3 gap-y-1.5 text-xs">
          {#if boat.lengthOverall}
            <div class="flex items-center gap-1.5">
              <Ruler class="w-3.5 h-3.5 text-ocean-500 flex-shrink-0" />
              <div>
                <div class="font-semibold text-foreground">{formatLength(boat.lengthOverall)}</div>
                <div class="text-[10px] text-muted-foreground">LOA</div>
              </div>
            </div>
          {/if}
          {#if boat.beam}
            <div class="flex items-center gap-1.5">
              <MoveHorizontal class="w-3.5 h-3.5 text-ocean-500 flex-shrink-0" />
              <div>
                <div class="font-semibold text-foreground">{boat.beam}'</div>
                <div class="text-[10px] text-muted-foreground">Beam</div>
              </div>
            </div>
          {/if}
          {#if boat.draft}
            <div class="flex items-center gap-1.5">
              <ArrowDownToLine class="w-3.5 h-3.5 text-ocean-500 flex-shrink-0" />
              <div>
                <div class="font-semibold text-foreground">{boat.draft}'</div>
                <div class="text-[10px] text-muted-foreground">Draft</div>
              </div>
            </div>
          {/if}
          {#if boat.displacement}
            <div class="flex items-center gap-1.5">
              <Anchor class="w-3.5 h-3.5 text-ocean-500 flex-shrink-0" />
              <div>
                <div class="font-semibold text-foreground">{boat.displacement >= 1000 ? `${(boat.displacement / 1000).toFixed(1)}k` : boat.displacement}</div>
                <div class="text-[10px] text-muted-foreground">Displ. lbs</div>
              </div>
            </div>
          {/if}
          {#if boat.riggingTypeDetailed || boat.rigType}
            <div class="flex items-center gap-1.5">
              <Wind class="w-3.5 h-3.5 text-ocean-500 flex-shrink-0" />
              <div>
                <div class="font-semibold text-foreground truncate max-w-[80px]">{boat.riggingTypeDetailed || boat.rigType}</div>
                <div class="text-[10px] text-muted-foreground">Rig</div>
              </div>
            </div>
          {/if}
          {#if boat.hullMaterial}
            <div class="flex items-center gap-1.5">
              <Shield class="w-3.5 h-3.5 text-ocean-500 flex-shrink-0" />
              <div>
                <div class="font-semibold text-foreground truncate max-w-[80px]">{boat.hullMaterial}</div>
                <div class="text-[10px] text-muted-foreground">Hull</div>
              </div>
            </div>
          {/if}
        </div>
      {/if}

      <!-- Accommodations Strip -->
      {#if boat.cabins || boat.berths || boat.heads}
        <div class="flex items-center gap-3 text-xs text-muted-foreground">
          {#if boat.cabins}
            <span class="flex items-center gap-1">
              <Users class="w-3 h-3" />
              {boat.cabins} cabin{boat.cabins !== 1 ? 's' : ''}
            </span>
          {/if}
          {#if boat.berths}
            <span class="flex items-center gap-1">
              <Ship class="w-3 h-3" />
              {boat.berths} berth{boat.berths !== 1 ? 's' : ''}
            </span>
          {/if}
          {#if boat.heads}
            <span class="flex items-center gap-1">
              <Droplets class="w-3 h-3" />
              {boat.heads} head{boat.heads !== 1 ? 's' : ''}
            </span>
          {/if}
        </div>
      {/if}

      <!-- Listing Count & Average Price -->
      <div class="flex items-center gap-2 flex-wrap">
        {#if boat.listingCount > 0}
          <Badge class="bg-green-100 text-green-800 dark:bg-green-900/50 dark:text-green-300 border-green-200 dark:border-green-800">
            <Search class="w-3 h-3 mr-1" />
            {boat.listingCount} for sale
          </Badge>
        {/if}
        {#if boat.averageListingPrice}
          <Badge variant="secondary" class="bg-blue-50 text-blue-700 dark:bg-blue-900/50 dark:text-blue-300 border-blue-200 dark:border-blue-800">
            <DollarSign class="w-3 h-3 mr-0.5" />
            Avg ${boat.averageListingPrice.toLocaleString(undefined, { maximumFractionDigits: 0 })}
          </Badge>
        {/if}
      </div>
    </Card.Header>

    <!-- Performance Metric Tiles -->
    {#if boat.comfortRatio || boat.capsizeScreeningFormula || boat.hullSpeed || boat.phrfRating}
      <Card.Content class="pt-0 pb-2">
        <div class="grid grid-cols-2 gap-2">
          {#if boat.comfortRatio}
            <Tooltip.Root>
              <Tooltip.Trigger>
                <div class="text-center p-2 rounded-xl bg-gradient-to-br from-purple-50 to-purple-100 dark:from-purple-950/50 dark:to-purple-900/30 border border-purple-200 dark:border-purple-800 hover:shadow-lg transition-all duration-300 hover:scale-105">
                  <Shield class="w-4 h-4 mx-auto mb-0.5 text-purple-600 dark:text-purple-400" />
                  <div class="text-sm font-bold tabular-nums text-purple-700 dark:text-purple-300">{boat.comfortRatio.toFixed(1)}</div>
                  <div class="text-[10px] font-medium text-purple-600 dark:text-purple-400">Comfort</div>
                </div>
              </Tooltip.Trigger>
              <Tooltip.Content><p>Motion Comfort Ratio — higher is more comfortable</p></Tooltip.Content>
            </Tooltip.Root>
          {/if}

          {#if boat.capsizeScreeningFormula}
            <Tooltip.Root>
              <Tooltip.Trigger>
                <div class="text-center p-2 rounded-xl bg-gradient-to-br from-ocean-50 to-ocean-100 dark:from-ocean-950/50 dark:to-ocean-900/30 border border-ocean-200 dark:border-ocean-800 hover:shadow-lg transition-all duration-300 hover:scale-105">
                  <Waves class="w-4 h-4 mx-auto mb-0.5 text-ocean-600 dark:text-ocean-400" />
                  <div class="text-sm font-bold tabular-nums text-ocean-700 dark:text-ocean-300">{boat.capsizeScreeningFormula.toFixed(2)}</div>
                  <div class="text-[10px] font-medium text-ocean-600 dark:text-ocean-400">Capsize</div>
                </div>
              </Tooltip.Trigger>
              <Tooltip.Content><p>Capsize Screening — below 2.0 is considered safer offshore</p></Tooltip.Content>
            </Tooltip.Root>
          {/if}

          {#if boat.hullSpeed}
            <Tooltip.Root>
              <Tooltip.Trigger>
                <div class="text-center p-2 rounded-xl bg-gradient-to-br from-amber-50 to-amber-100 dark:from-amber-950/50 dark:to-amber-900/30 border border-amber-200 dark:border-amber-800 hover:shadow-lg transition-all duration-300 hover:scale-105">
                  <Gauge class="w-4 h-4 mx-auto mb-0.5 text-amber-600 dark:text-amber-400" />
                  <div class="text-sm font-bold tabular-nums text-amber-700 dark:text-amber-300">{boat.hullSpeed.toFixed(1)}</div>
                  <div class="text-[10px] font-medium text-amber-600 dark:text-amber-400">Hull Spd</div>
                </div>
              </Tooltip.Trigger>
              <Tooltip.Content><p>Theoretical hull speed in knots</p></Tooltip.Content>
            </Tooltip.Root>
          {/if}

          {#if boat.phrfRating}
            <Tooltip.Root>
              <Tooltip.Trigger>
                <div class="text-center p-2 rounded-xl bg-gradient-to-br from-green-50 to-green-100 dark:from-green-950/50 dark:to-green-900/30 border border-green-200 dark:border-green-800 hover:shadow-lg transition-all duration-300 hover:scale-105">
                  <Target class="w-4 h-4 mx-auto mb-0.5 text-green-600 dark:text-green-400" />
                  <div class="text-sm font-bold tabular-nums text-green-700 dark:text-green-300">{boat.phrfRating}</div>
                  <div class="text-[10px] font-medium text-green-600 dark:text-green-400">PHRF</div>
                </div>
              </Tooltip.Trigger>
              <Tooltip.Content><p>PHRF handicap rating — lower means faster</p></Tooltip.Content>
            </Tooltip.Root>
          {/if}
        </div>
      </Card.Content>
    {/if}

    <!-- Action Buttons -->
    <Card.Content class="pt-0 pb-4 mt-auto relative z-10">
      <div class="flex flex-col gap-2">
        <Button.Root
          size="lg"
          class="w-full min-h-[40px] px-4 py-2 bg-gradient-to-r from-ocean-500 to-aqua-500 hover:from-ocean-600 hover:to-aqua-600 text-white shadow-lg hover:shadow-xl transition-all duration-300 relative z-20 pointer-events-auto font-medium text-sm"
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
            class="flex-1 min-h-[36px] px-3 py-1.5 border-2 border-ocean-200 dark:border-ocean-700 text-ocean-600 dark:text-ocean-400 hover:bg-ocean-50 dark:hover:bg-ocean-900/30 hover:border-ocean-300 transition-all duration-300 relative z-20 pointer-events-auto font-medium text-xs"
            onclick={handleCompareClick}
          >
            <GitCompare class="w-3.5 h-3.5 mr-1.5 flex-shrink-0" />
            <span>Compare</span>
          </Button.Root>

          {#if onFindListings}
            <Button.Root
              variant="outline"
              size="sm"
              class="flex-1 min-h-[36px] px-3 py-1.5 border-2 border-green-200 dark:border-green-700 text-green-600 dark:text-green-400 hover:bg-green-50 dark:hover:bg-green-900/30 hover:border-green-300 transition-all duration-300 relative z-20 pointer-events-auto font-medium text-xs"
              onclick={handleFindListingsClick}
            >
              <Search class="w-3.5 h-3.5 mr-1.5 flex-shrink-0" />
              <span>Listings for Sale</span>
            </Button.Root>
          {/if}
        </div>
      </div>
    </Card.Content>
  </Card.Root>
{:else if viewMode === 'list'}
  <BoatModelCardList
    {boat}
    {mainImage}
    {allImagesFailed}
    {productionYears}
    {isSelected}
    onCardClick={handleCardClick}
    onCompare={handleCompareClick}
    onFindListings={onFindListings ? handleFindListingsClick : undefined}
    onImageError={handleImageError}
    showFindListings={!!onFindListings}
  />
{/if}