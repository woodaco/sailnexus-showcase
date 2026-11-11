<script lang="ts">
  import { X, MapPin, ChevronRight, TrendingDown, Star } from '@lucide/svelte';
  import type { BoatListing } from '$lib/types/boat';
  import { formatPriceCompact } from '$lib/utils/boat';
  import { fly, fade } from 'svelte/transition';
  import { colorForPrice } from './priceColor';
  import { boatStore } from '$lib/stores/boatStore.svelte';
  import { tick } from 'svelte';

  interface Props {
    boats: BoatListing[];
    locationName?: string;
    isOpen: boolean;
    onClose: () => void;
    onBoatSelect: (boat: BoatListing) => void;
    onBoatHover?: (boat: BoatListing | null) => void;
  }

  let {
    boats = [],
    locationName = '',
    isOpen = false,
    onClose,
    onBoatSelect,
    onBoatHover
  }: Props = $props();

  // Derived location name from first boat if not provided
  let displayLocationName = $derived(
    locationName ||
    (boats[0]?.city ? `${boats[0].city}${boats[0].country ? `, ${boats[0].country}` : ''}` : 'This Location')
  );

  let sortedBoats = $derived([...boats].sort((a, b) => a.price - b.price));

  // Calculate aggregate stats
  let avgPrice = $derived(boats.reduce((sum, b) => sum + b.price, 0) / boats.length);
  let minPrice = $derived(Math.min(...boats.map(b => b.price)));
  let maxPrice = $derived(Math.max(...boats.map(b => b.price)));
  let priceReducedCount = $derived(boats.filter(b => b.hasPriceReduction).length);

  const formatPrice = (price: number) => formatPriceCompact(price);

  function handleBoatClick(boat: BoatListing) {
    onBoatSelect(boat);
    onClose();
  }

  function handleKeyDown(e: KeyboardEvent) {
    if (e.key === 'Escape') {
      onClose();
    }
  }

  // T-0206: keep this sidebar list in sync with map selection. The
  // shared boatStore.selectedBoat is the source of truth — when the
  // user clicks a marker on the map (or selects from any other surface)
  // we highlight the matching row and scroll it into view.
  const selectedBoatId = $derived(boatStore.selectedBoat?.id ?? null);
  const rowRefs = new Map<string | number, HTMLLIElement>();

  function registerRow(node: HTMLLIElement, id: string | number) {
    rowRefs.set(id, node);
    return {
      destroy() {
        rowRefs.delete(id);
      }
    };
  }

  $effect(() => {
    const id = selectedBoatId;
    if (!isOpen || id == null) return;
    void tick().then(() => {
      const node = rowRefs.get(id);
      node?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
    });
  });
</script>

<svelte:window onkeydown={handleKeyDown} />

{#if isOpen}
  <!-- Backdrop -->
  <div
    class="fixed inset-0 bg-black/40 backdrop-blur-sm z-[600]"
    onclick={onClose}
    onkeydown={(e) => e.key === 'Enter' && onClose()}
    role="button"
    tabindex="-1"
    aria-label="Close location popup"
    transition:fade={{ duration: 200 }}
  ></div>

  <!-- Popup Panel -->
  <div
    class="fixed top-1/2 left-1/2 -translate-x-1/2 -translate-y-1/2 z-[650] w-full max-w-md max-h-[80vh] pointer-events-auto"
    transition:fly={{ y: 20, duration: 300 }}
  >
    <div class="bg-slate-900/95 backdrop-blur-xl rounded-2xl shadow-2xl border border-ocean-500/30 overflow-hidden flex flex-col max-h-[80vh]">
      <!-- Header -->
      <div class="flex-shrink-0 p-4 border-b border-white/10 bg-gradient-to-r from-ocean-600/20 to-aqua-600/20">
        <div class="flex items-start justify-between gap-3">
          <div class="flex-1 min-w-0">
            <div class="flex items-center gap-2 mb-1">
              <MapPin class="w-5 h-5 text-ocean-400 flex-shrink-0" />
              <h3 class="text-lg font-semibold text-white truncate">{displayLocationName}</h3>
            </div>
            <p class="text-sm text-white/70">
              {boats.length} boats available
            </p>
          </div>
          <button type="button"
            onclick={onClose}
            class="p-2 rounded-lg bg-white/5 hover:bg-white/10 transition-colors"
            aria-label="Close"
          >
            <X class="w-5 h-5 text-white/70" />
          </button>
        </div>

        <!-- Stats bar -->
        <div class="flex items-center gap-4 mt-3 text-xs text-white/60">
          <div>
            <span class="text-white/40">Price range:</span>
            <span class="text-ocean-300 ml-1">{formatPrice(minPrice)} - {formatPrice(maxPrice)}</span>
          </div>
          {#if priceReducedCount > 0}
            <div class="flex items-center gap-1 text-green-400">
              <TrendingDown class="w-3 h-3" />
              {priceReducedCount} price reduced
            </div>
          {/if}
        </div>
      </div>

      <!-- Boat List (scrollable) -->
      <div class="flex-1 overflow-y-auto overscroll-contain">
        <ul class="divide-y divide-white/5">
          {#each sortedBoats as boat, index (boat.id)}
            {@const isSelected = boat.id === selectedBoatId}
            <li
              use:registerRow={boat.id}
              class={isSelected
                ? 'bg-ocean-500/15 border-l-2 border-ocean-400 ring-1 ring-ocean-400/30'
                : 'border-l-2 border-transparent'}
              aria-current={isSelected ? 'true' : undefined}
              data-testid="location-boat-row"
              data-selected={isSelected ? 'true' : 'false'}
            >
              <button type="button"
                class="w-full p-3 flex items-center gap-3 hover:bg-white/5 transition-colors text-left group"
                onclick={() => handleBoatClick(boat)}
                onmouseenter={() => onBoatHover?.(boat)}
                onmouseleave={() => onBoatHover?.(null)}
              >
                <!-- Thumbnail -->
                <div class="relative flex-shrink-0 w-16 h-12 rounded-lg overflow-hidden bg-slate-800">
                  {#if boat.mainImageUrl}
                    <img
                      src={boat.mainImageUrl}
                      alt="{boat.make} {boat.model}"
                      class="w-full h-full object-cover"
                      loading="lazy"
                    />
                  {:else}
                    <div class="w-full h-full flex items-center justify-center text-white/20">
                      <svg class="w-6 h-6" viewBox="0 0 32 32" fill="none" stroke="currentColor" stroke-width="1.5">
                        <path d="M6 24 L10 28 L22 28 L26 24 M15 6 L15 22 M17 7 L17 20 L26 20 Q24 14, 17 7 Z" />
                      </svg>
                    </div>
                  {/if}

                  <!-- Price color indicator -->
                  <div
                    class="absolute bottom-0 left-0 right-0 h-1"
                    style="background: {colorForPrice(boat.price)};"
                  ></div>
                </div>

                <!-- Info -->
                <div class="flex-1 min-w-0">
                  <div class="flex items-center gap-2">
                    <span class="text-sm font-medium text-white truncate">
                      {boat.year || ''} {boat.make || ''} {boat.model || ''}
                    </span>
                    {#if boat.hasPriceReduction}
                      <span class="flex-shrink-0 px-1.5 py-0.5 text-[10px] font-medium bg-green-500/20 text-green-400 rounded">
                        Reduced
                      </span>
                    {/if}
                  </div>
                  <div class="flex items-center gap-2 mt-0.5">
                    <span class="text-sm font-semibold" style="color: {colorForPrice(boat.price)};">
                      {formatPrice(boat.price)}
                    </span>
                    {#if boat.lengthOverall}
                      <span class="text-xs text-white/50">
                        {boat.lengthOverall}'
                      </span>
                    {/if}
                    {#if boat.dealScore && boat.dealScore > 7}
                      <div class="flex items-center gap-0.5 text-yellow-400">
                        <Star class="w-3 h-3 fill-current" />
                        <span class="text-[10px]">{boat.dealScore.toFixed(1)}</span>
                      </div>
                    {/if}
                  </div>
                </div>

                <!-- Arrow indicator -->
                <ChevronRight class="w-4 h-4 text-white/30 group-hover:text-white/60 transition-colors flex-shrink-0" />
              </button>
            </li>
          {/each}
        </ul>
      </div>

      <!-- Footer -->
      <div class="flex-shrink-0 p-3 border-t border-white/10 bg-slate-900/50">
        <p class="text-xs text-white/40 text-center">
          Click a boat to view details
        </p>
      </div>
    </div>
  </div>
{/if}

<style>
  /* Custom scrollbar for boat list */
  .overflow-y-auto::-webkit-scrollbar {
    width: 6px;
  }

  .overflow-y-auto::-webkit-scrollbar-track {
    background: rgba(255, 255, 255, 0.05);
  }

  .overflow-y-auto::-webkit-scrollbar-thumb {
    background: rgba(255, 255, 255, 0.2);
    border-radius: 3px;
  }

  .overflow-y-auto::-webkit-scrollbar-thumb:hover {
    background: rgba(255, 255, 255, 0.3);
  }
</style>
