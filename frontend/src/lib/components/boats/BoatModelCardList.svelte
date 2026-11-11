<script lang="ts">
  import {
    Calendar, Ruler, Search, DollarSign,
    Award, Ship, MoveHorizontal, ArrowDownToLine,
    Shield, GitCompare
  } from '@lucide/svelte';
  import type { Boat, BoatImage } from '$lib/types/boat';
  import { formatLength } from '$lib/types/boat';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { cn } from '$lib/utils';
  import { getFocalPointStyle } from '$lib/utils/image';

  interface Props {
    boat: Boat;
    mainImage: BoatImage | undefined;
    allImagesFailed: boolean;
    productionYears: string | null;
    isSelected: boolean;
    onCardClick: () => void;
    onCompare: (e: Event) => void;
    onFindListings?: (e: Event) => void;
    onImageError: (idx: number) => void;
    showFindListings: boolean;
  }

  let {
    boat,
    mainImage,
    allImagesFailed,
    productionYears,
    isSelected,
    onCardClick,
    onCompare,
    onFindListings,
    onImageError,
    showFindListings
  }: Props = $props();
</script>

<Card.Root
  class={cn(
    "group relative overflow-hidden transition-all duration-300 hover:shadow-ocean-lg",
    "bg-card hover:bg-gradient-to-r hover:from-card hover:to-card/95 cursor-pointer",
    "border-2 border-transparent hover:border-ocean-200/50 dark:hover:border-ocean-800/50",
    isSelected && "ring-2 ring-primary ring-offset-2 border-primary/30"
  )}
  data-testid="boat-card"
  data-boat-id={boat.id}
  onclick={onCardClick}
>
  <div class="flex gap-4 p-4">
    <!-- Image -->
    <div class="relative w-32 h-24 flex-shrink-0 overflow-hidden rounded-lg bg-muted">
      {#if boat.images && boat.images.length > 0 && !allImagesFailed}
        <img
          src={mainImage?.processedSizes?.small || mainImage?.url}
          alt="{boat.make} {boat.model}"
          class="w-full h-full object-cover transition-all duration-300 group-hover:scale-110"
          style="object-position: {getFocalPointStyle(mainImage?.focalPointX, mainImage?.focalPointY)}"
          onerror={() => {
            const idx = boat.images?.indexOf(mainImage!) ?? 0;
            onImageError(idx >= 0 ? idx : 0);
          }}
          loading="lazy"
        />
      {:else}
        <div class="w-full h-full bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-900 dark:to-aqua-900 flex items-center justify-center">
          <Ship class="w-8 h-8 text-ocean-400 dark:text-ocean-600" />
        </div>
      {/if}
    </div>

    <!-- Content -->
    <div class="flex-1 min-w-0">
      <div class="flex items-start justify-between gap-4">
        <div class="flex-1 min-w-0">
          <h3 class="font-semibold text-lg line-clamp-1 group-hover:text-primary transition-colors" data-testid="boat-title">
            {boat.make} {boat.model}
          </h3>
          {#if boat.builder || productionYears}
            <div class="flex items-center gap-4 text-sm text-muted-foreground mt-1">
              {#if boat.builder}
                <span class="flex items-center gap-1">
                  <Award class="w-3.5 h-3.5" />
                  {boat.builder}
                </span>
              {/if}
              {#if productionYears}
                <span class="flex items-center gap-1">
                  <Calendar class="w-3.5 h-3.5" />
                  {productionYears}
                </span>
              {/if}
            </div>
          {/if}

          {#if boat.lengthOverall || boat.beam || boat.draft || boat.hullMaterial}
            <div class="flex items-center gap-4 text-sm mt-2">
              {#if boat.lengthOverall}
                <span class="flex items-center gap-1">
                  <Ruler class="w-3.5 h-3.5 text-muted-foreground" />
                  {formatLength(boat.lengthOverall)}
                </span>
              {/if}
              {#if boat.beam}
                <span class="flex items-center gap-1">
                  <MoveHorizontal class="w-3.5 h-3.5 text-muted-foreground" />
                  {boat.beam}' beam
                </span>
              {/if}
              {#if boat.draft}
                <span class="flex items-center gap-1">
                  <ArrowDownToLine class="w-3.5 h-3.5 text-muted-foreground" />
                  {boat.draft}' draft
                </span>
              {/if}
              {#if boat.hullMaterial}
                <span class="flex items-center gap-1">
                  <Shield class="w-3.5 h-3.5 text-muted-foreground" />
                  {boat.hullMaterial}
                </span>
              {/if}
            </div>
          {/if}

          {#if boat.listingCount > 0 || boat.averageListingPrice}
            <div class="flex items-center gap-2 flex-wrap mt-2">
              {#if boat.listingCount > 0}
                <Badge class="bg-green-100 text-green-800 dark:bg-green-900/50 dark:text-green-300 border-green-200 dark:border-green-800 text-xs">
                  <Search class="w-3 h-3 mr-1" />
                  {boat.listingCount} for sale
                </Badge>
              {/if}
              {#if boat.averageListingPrice}
                <Badge variant="secondary" class="bg-blue-50 text-blue-700 dark:bg-blue-900/50 dark:text-blue-300 border-blue-200 dark:border-blue-800 text-xs">
                  <DollarSign class="w-3 h-3 mr-0.5" />
                  Avg ${boat.averageListingPrice.toLocaleString(undefined, { maximumFractionDigits: 0 })}
                </Badge>
              {/if}
            </div>
          {/if}
        </div>

        <!-- Actions -->
        <div class="flex items-start gap-2">
          <Button.Root
            variant="outline"
            size="sm"
            onclick={onCompare}
            class={cn(
              "transition-colors",
              isSelected && "bg-primary text-primary-foreground"
            )}
          >
            <GitCompare class="w-4 h-4 mr-2" />
            Compare
          </Button.Root>

          {#if showFindListings && onFindListings}
            <Button.Root
              size="sm"
              class="bg-gradient-to-r from-ocean-500 to-aqua-500 hover:from-ocean-600 hover:to-aqua-600 text-white"
              onclick={onFindListings}
            >
              <Search class="w-4 h-4 mr-2" />
              Listings for Sale
            </Button.Root>
          {/if}
        </div>
      </div>
    </div>
  </div>
</Card.Root>
