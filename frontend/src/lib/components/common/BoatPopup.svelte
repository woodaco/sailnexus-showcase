<script lang="ts">
  import { formatPriceCompact } from '$lib/utils/boat';
  import {
    X,
    Heart,
    GitCompare,
    ExternalLink,
    Eye,
    Anchor,
    Ruler,
    Calendar,
    MapPin,
    Star,
    Fuel,
    ChevronLeft,
    ChevronRight
  } from '@lucide/svelte';
  import type { BoatListing } from '../../types/boat';
  import { boatStore } from '../../stores/boatStore.svelte';
  import BoatDescription from '$lib/components/boats/BoatDescription.svelte';

  interface Props {
    boat: BoatListing;
    onclose?: () => void;
    onviewdetails?: () => void;
    onaddtocomparison?: () => void;
    ontogglefavorite?: () => void;
  }

  let { boat, onclose, onviewdetails, onaddtocomparison, ontogglefavorite }: Props = $props();
  
  let isFavorite = $derived(boatStore.favoriteBoats.includes(boat.id.toString()));
  let currentImageIndex = $state(0);
  let imageLoading = $state(false);
  
  function handleImageLoad() {
    imageLoading = false;
  }
  
  function handleImageError() {
    imageLoading = false;
  }
  
  function nextImage() {
    if (boat.images && boat.images.length > 1) {
      imageLoading = true;
      currentImageIndex = (currentImageIndex + 1) % boat.images.length;
    }
  }

  function prevImage() {
    if (boat.images && boat.images.length > 1) {
      imageLoading = true;
      currentImageIndex = currentImageIndex === 0 ? boat.images.length - 1 : currentImageIndex - 1;
    }
  }
  
  function handleKeydown(e: KeyboardEvent) {
    if (e.key === 'ArrowLeft') {
      e.preventDefault();
      prevImage();
    } else if (e.key === 'ArrowRight') {
      e.preventDefault();
      nextImage();
    } else if (e.key === 'Escape') {
      e.preventDefault();
      handleClose();
    }
  }

  function handleClose() {
    onclose?.();
  }

  function handleViewDetails() {
    onviewdetails?.();
  }

  function handleAddToComparison() {
    onaddtocomparison?.();
  }

  function handleToggleFavorite() {
    ontogglefavorite?.();
  }

  const formatPrice = (price: number) => formatPriceCompact(price);

  // Helper function to get overall score from rating (handles both number and object types)
  function getOverallScore(rating: number | undefined): number | undefined {
    if (!rating) return undefined;
    if (typeof rating === 'number') return rating;
    return undefined;
  }

  // Helper function to get location display text
  function getLocationText(boat: BoatListing): string {
    // Location is flattened in the DTO, no nested Location object
    if (boat.city && boat.state) {
      return `${boat.city}, ${boat.state}`;
    }
    return '';
  }

  // Helper function to format length safely
  function formatLengthDisplay(length: number | undefined): string {
    if (!length) return 'N/A';
    return `${length.toFixed(0)}'`;
  }

  function getRatingColor(score: number): string {
    if (score >= 8) return 'text-green-600';
    if (score >= 6) return 'text-yellow-600';
    if (score >= 4) return 'text-orange-600';
    return 'text-red-600';
  }

  function getRatingBg(score: number): string {
    if (score >= 8) return 'bg-green-100';
    if (score >= 6) return 'bg-yellow-100';
    if (score >= 4) return 'bg-orange-100';
    return 'bg-red-100';
  }
</script>

<div class="fixed inset-0 flex items-center justify-center p-4 pointer-events-auto z-50" onkeydown={handleKeydown} tabindex="-1" role="dialog" aria-modal="true">
  <!-- Overlay -->
  <div 
    class="absolute inset-0 bg-black/50 backdrop-blur-sm"
    role="button"
    tabindex="0"
    aria-label="Close boat popup"
    onclick={handleClose}
    onkeydown={(e) => {
      if (e.key === 'Enter' || e.key === ' ') {
        e.preventDefault();
        handleClose();
      }
    }}
  ></div>
  
  <!-- Popup Content -->
  <div class="relative bg-card dark:bg-neutral-900 rounded-2xl shadow-2xl max-w-md w-full max-h-[90vh] overflow-hidden animate-scale-in hover:shadow-[0_25px_60px_-12px_rgb(0_0_0/0.35)] transition-shadow duration-300">
    <!-- Header Image -->
    <div class="relative h-48 bg-gradient-to-br from-ocean-500 to-aqua-600 overflow-hidden">
      {#if boat.images && boat.images.length > 0}
        <img
          src={boat.images[currentImageIndex]?.url || boat.images[0].url}
          alt={boat.title}
          class="w-full h-full object-cover transition-opacity duration-300 {imageLoading ? 'opacity-50' : 'opacity-100'}"
          onload={handleImageLoad}
          onerror={handleImageError}
        />

        {#if imageLoading}
          <div class="absolute inset-0 flex items-center justify-center bg-black/20">
            <div class="animate-spin w-8 h-8 border-2 border-white border-t-transparent rounded-full"></div>
          </div>
        {/if}
        <div class="absolute inset-0 bg-gradient-to-t from-black/50 to-transparent"></div>

        <!-- Image Navigation -->
        {#if boat.images.length > 1}
          <button type="button"
            onclick={prevImage}
            class="absolute left-2 top-1/2 -translate-y-1/2 p-2 bg-black/60 text-white rounded-full hover:bg-black/80 hover:scale-110 active:scale-90 transition-all duration-200"
          >
            <ChevronLeft class="w-4 h-4" />
          </button>
          
          <button type="button"
            onclick={nextImage}
            class="absolute right-2 top-1/2 -translate-y-1/2 p-2 bg-black/60 text-white rounded-full hover:bg-black/80 hover:scale-110 active:scale-90 transition-all duration-200"
          >
            <ChevronRight class="w-4 h-4" />
          </button>
          
          <!-- Image Counter -->
          <div class="absolute bottom-2 right-2 px-2 py-1 bg-black/60 text-white rounded text-xs">
            {currentImageIndex + 1} / {boat.images.length}
          </div>
        {/if}
      {:else}
        <div class="flex items-center justify-center h-full">
          <Anchor class="w-16 h-16 text-white/50" />
        </div>
      {/if}
      
      <!-- Close Button -->
      <button type="button"
        onclick={handleClose}
        class="absolute top-4 right-4 p-2 rounded-full bg-black/30 text-white hover:bg-black/50 hover:scale-110 active:scale-90 transition-all duration-200"
      >
        <X class="w-5 h-5" />
      </button>

      <!-- Price Badge -->
      <div class="absolute top-4 left-4 px-3 py-1 bg-card/90 dark:bg-neutral-800/90 backdrop-blur-sm rounded-full">
        <span class="text-lg font-bold text-ocean-700 dark:text-ocean-300">{formatPrice(boat.price)}</span>
      </div>

      <!-- Bluewater Rating -->
      {#if boat.blueWaterRating}
        {@const overallScore = getOverallScore(typeof boat.blueWaterRating === 'number' ? boat.blueWaterRating : boat.blueWaterRating?.overallScore || 0)}
        {#if overallScore}
          <div class="absolute bottom-4 left-4 px-2 py-1 rounded-lg {getRatingBg(overallScore)} backdrop-blur-sm">
            <div class="flex items-center space-x-1">
              <Star class="w-4 h-4 {getRatingColor(overallScore)}" />
              <span class="text-sm font-semibold {getRatingColor(overallScore)}">
                {overallScore.toFixed(1)}
              </span>
              <span class="text-xs text-gray-600">Bluewater</span>
            </div>
          </div>
        {/if}
      {/if}
    </div>

    <!-- Content -->
    <div class="p-6">
      <!-- Title and Basic Info -->
      <div class="mb-4">
        <h3 class="text-xl font-bold text-aqua-800 dark:text-white mb-1">
          {boat.year} {boat.make} {boat.model}
        </h3>
        <div class="flex items-center space-x-1 text-sm text-aqua-600 dark:text-neutral-400">
          <MapPin class="w-4 h-4" />
          <span>{getLocationText(boat)}</span>
        </div>
      </div>

      <!-- Key Specs -->
      <div class="grid grid-cols-3 gap-4 mb-6 p-4 bg-aqua-50 dark:bg-neutral-800 rounded-lg">
        <div class="text-center">
          <div class="flex items-center justify-center mb-1">
            <Ruler class="w-4 h-4 text-aqua-500 dark:text-neutral-400" />
          </div>
          <div class="text-lg font-semibold text-aqua-800 dark:text-white">
            {formatLengthDisplay(boat.lengthOverall)}
          </div>
          <div class="text-xs text-aqua-600 dark:text-neutral-400">Length</div>
        </div>

        <div class="text-center">
          <div class="flex items-center justify-center mb-1">
            <Calendar class="w-4 h-4 text-aqua-500 dark:text-neutral-400" />
          </div>
          <div class="text-lg font-semibold text-aqua-800 dark:text-white">{boat.year}</div>
          <div class="text-xs text-aqua-600 dark:text-neutral-400">Year</div>
        </div>

        <div class="text-center">
          <div class="flex items-center justify-center mb-1">
            <Fuel class="w-4 h-4 text-aqua-500 dark:text-neutral-400" />
          </div>
          <div class="text-lg font-semibold text-aqua-800 dark:text-white">{boat.condition || 'Unknown'}</div>
          <div class="text-xs text-aqua-600 dark:text-neutral-400">Condition</div>
        </div>
      </div>

      <!-- Additional Details -->
      <div class="space-y-3 mb-6">
        {#if boat.beam}
          <div class="flex justify-between text-sm">
            <span class="text-aqua-600 dark:text-neutral-400">Beam:</span>
            <span class="font-medium text-aqua-800 dark:text-white">{boat.beam.toFixed(1)}'</span>
          </div>
        {/if}

        {#if boat.draft}
          <div class="flex justify-between text-sm">
            <span class="text-aqua-600 dark:text-neutral-400">Draft:</span>
            <span class="font-medium text-aqua-800 dark:text-white">{boat.draft.toFixed(1)}'</span>
          </div>
        {/if}

        {#if boat.displacement}
          <div class="flex justify-between text-sm">
            <span class="text-aqua-600 dark:text-neutral-400">Displacement:</span>
            <span class="font-medium text-aqua-800 dark:text-white">{boat.displacement.toLocaleString()} lbs</span>
          </div>
        {/if}

        <div class="flex justify-between text-sm">
          <span class="text-aqua-600 dark:text-neutral-400">Hull:</span>
          <span class="font-medium text-aqua-800 dark:text-white">{boat.hullMaterial}</span>
        </div>

        <div class="flex justify-between text-sm">
          <span class="text-aqua-600 dark:text-neutral-400">Rig:</span>
          <span class="font-medium text-aqua-800 dark:text-white">{boat.rigType}</span>
        </div>

        {#if boat.berths}
          <div class="flex justify-between text-sm">
            <span class="text-aqua-600 dark:text-neutral-400">Berths:</span>
            <span class="font-medium text-aqua-800 dark:text-white">{boat.berths}</span>
          </div>
        {/if}

        {#if boat.engineHP}
          <div class="flex justify-between text-sm">
            <span class="text-aqua-600 dark:text-neutral-400">Engine:</span>
            <span class="font-medium text-aqua-800 dark:text-white">{boat.engineHP} HP {boat.engineType}</span>
          </div>
        {/if}
      </div>

      <!-- Description Preview -->
      {#if boat.description}
        <div class="mb-6">
          <h4 class="text-sm font-semibold text-aqua-800 dark:text-white mb-2">Description</h4>
          <BoatDescription
            text={boat.description}
            class="text-sm text-aqua-600 dark:text-neutral-300 line-clamp-3"
          />
        </div>
      {/if}

      <!-- Key Features - Disabled until backend supports features -->
      <!-- {#if boat.features && boat.features.length > 0}
        <div class="mb-6">
          <h4 class="text-sm font-semibold text-aqua-800 mb-2">Key Features</h4>
          <div class="flex flex-wrap gap-1">
            {#each boat.features.slice(0, 6) as feature}
              <span class="px-2 py-1 bg-ocean-100 text-ocean-700 text-xs rounded-full">
                {feature}
              </span>
            {/each}
            {#if boat.features.length > 6}
              <span class="px-2 py-1 bg-aqua-100 text-aqua-600 text-xs rounded-full">
                +{boat.features.length - 6} more
              </span>
            {/if}
          </div>
        </div>
      {/if} -->

      <!-- Action Buttons -->
      <div class="space-y-3">
        <button type="button"
          onclick={handleViewDetails}
          class="w-full btn-primary flex items-center justify-center space-x-2 active:scale-[0.97] transition-transform duration-150"
        >
          <Eye class="w-4 h-4" />
          <span>View Full Details</span>
        </button>
        
        <div class="grid grid-cols-2 gap-3">
          <button type="button"
            onclick={handleToggleFavorite}
            class="flex items-center justify-center space-x-2 px-4 py-2 border rounded-lg transition-all duration-200 active:scale-[0.97] {isFavorite
              ? 'border-coral-300 dark:border-coral-600 text-coral-600 dark:text-coral-400 bg-coral-50 dark:bg-coral-900/20'
              : 'border-aqua-300 dark:border-neutral-600 text-aqua-600 dark:text-neutral-300 hover:bg-coral-50 dark:hover:bg-coral-900/20 hover:border-coral-300 dark:hover:border-coral-600 hover:text-coral-600 dark:hover:text-coral-400'}"
          >
            <Heart class="w-4 h-4 transition-all duration-200 {isFavorite ? 'fill-current' : ''}" />
            <span class="text-sm">{isFavorite ? 'Unfavorite' : 'Favorite'}</span>
          </button>
          
          <button type="button"
            onclick={handleAddToComparison}
            class="flex items-center justify-center space-x-2 px-4 py-2 border border-aqua-300 dark:border-neutral-600 text-aqua-600 dark:text-neutral-300 rounded-lg hover:bg-aqua-50 dark:hover:bg-neutral-800 hover:border-aqua-400 dark:hover:border-neutral-500 active:scale-[0.97] transition-all duration-200"
          >
            <GitCompare class="w-4 h-4 transition-all duration-200" />
            <span class="text-sm">Compare</span>
          </button>
        </div>

        <!-- External Link -->
        {#if boat.sourceUrl}
          <a
            href={boat.sourceUrl}
            target="_blank"
            rel="noopener noreferrer"
            class="w-full flex items-center justify-center space-x-2 px-4 py-2 bg-aqua-100 dark:bg-neutral-800 text-aqua-600 dark:text-neutral-300 rounded-lg hover:bg-aqua-200 dark:hover:bg-neutral-700 active:scale-[0.97] transition-all duration-200 text-sm"
          >
            <ExternalLink class="w-4 h-4" />
            <span>View on {boat.source}</span>
          </a>
        {/if}
      </div>
    </div>
  </div>
</div>

<style>
  .line-clamp-3 {
    display: -webkit-box;
    -webkit-line-clamp: 3;
    line-clamp: 3;
    -webkit-box-orient: vertical;
    overflow: hidden;
  }

  .animate-scale-in {
    animation: scaleIn 0.2s ease-out;
  }

  @keyframes scaleIn {
    from {
      transform: scale(0.95);
      opacity: 0;
    }
    to {
      transform: scale(1);
      opacity: 1;
    }
  }
</style>
