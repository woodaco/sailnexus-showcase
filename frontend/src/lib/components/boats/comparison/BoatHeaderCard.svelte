<script lang="ts">
  import { X, Crown, Eye, Heart, MapPin, Sailboat } from '@lucide/svelte';
  import type { BoatListing } from '$lib/types/boat';
  import { formatPrice, formatLength } from '$lib/types/boat';
  import * as Card from '$lib/components/ui/card';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import * as Button from '$lib/components/ui/button';
  import { scale } from 'svelte/transition';
  import { cubicOut } from 'svelte/easing';

  interface Props {
    boat: BoatListing;
    index: number;
    isWinner: boolean;
    onRemove?: (boatId: number) => void;
    onViewDetails?: (boat: BoatListing) => void;
  }

  let { boat, index, isWinner, onRemove, onViewDetails }: Props = $props();
</script>

<div in:scale={{ duration: 400, delay: index * 100, easing: cubicOut }}>
  <Card.Root
    class="w-80 flex-shrink-0 relative overflow-hidden bg-gradient-to-br from-white to-slate-50 dark:from-slate-800 dark:to-slate-900 border-2 {isWinner ? 'border-yellow-400 shadow-yellow-500/20 shadow-2xl' : 'border-border hover:border-ocean-300 dark:hover:border-ocean-700'} transition-all duration-300 hover:scale-105"
  >
    {#if onRemove}
      <Button.Root
        onclick={() => onRemove?.(boat.id)}
        variant="ghost"
        size="icon"
        class="absolute top-3 right-3 z-10 w-8 h-8 bg-white/80 dark:bg-slate-800/80 backdrop-blur-sm hover:bg-red-50 dark:hover:bg-red-950 transition-all duration-200"
      >
        <X class="w-4 h-4 text-muted-foreground hover:text-red-500" />
      </Button.Root>
    {/if}

    {#if isWinner}
      <div class="absolute top-3 left-3 z-10">
        <Badge class="bg-gradient-to-r from-yellow-400 to-orange-500 text-white border-0 shadow-lg animate-pulse">
          <Crown class="w-3 h-3 mr-1" />
          Winner
        </Badge>
      </div>
    {/if}

    <Card.Content class="p-0">
      <div class="relative h-48 overflow-hidden">
        {#if boat.images && boat.images.length > 0}
          <img
            src={boat.images.find((img) => img.isPrimary)?.url || boat.images[0]?.url}
            alt="{boat.make} {boat.model}"
            class="w-full h-full object-cover transition-transform duration-500 hover:scale-110"
          />
        {:else}
          <div class="w-full h-full bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-900 dark:to-aqua-900 flex items-center justify-center">
            <Sailboat class="w-12 h-12 text-ocean-400 dark:text-ocean-600" />
          </div>
        {/if}

        <div class="absolute bottom-3 right-3">
          <div class="bg-black/80 backdrop-blur-md text-white px-4 py-2 rounded-xl shadow-lg border border-white/20">
            <div class="text-xl font-bold">{formatPrice(boat.price || 0)}</div>
            {#if boat.price && boat.lengthOverall}
              <div class="text-sm opacity-90">{formatPrice(boat.price / boat.lengthOverall)}/ft</div>
            {/if}
          </div>
        </div>
      </div>

      <div class="p-6 space-y-4">
        <div class="text-center">
          <h3 class="text-xl font-bold text-foreground mb-1">
            {boat.year} {boat.make}
          </h3>
          <p class="text-lg text-muted-foreground font-medium">{boat.model}</p>
          {#if boat.city && boat.state}
            <p class="text-sm text-muted-foreground flex items-center justify-center gap-1 mt-2">
              <MapPin class="w-3 h-3" />
              {boat.city}, {boat.state}
            </p>
          {/if}
        </div>

        <div class="grid grid-cols-2 gap-3">
          {#if boat.lengthOverall}
            <div class="text-center bg-ocean-50 dark:bg-ocean-950/50 rounded-lg p-3">
              <div class="text-sm font-medium text-ocean-600 dark:text-ocean-400">Length</div>
              <div class="text-lg font-bold text-ocean-800 dark:text-ocean-200">{formatLength(boat.lengthOverall)}</div>
            </div>
          {/if}
          {#if boat.year}
            <div class="text-center bg-aqua-50 dark:bg-aqua-950/50 rounded-lg p-3">
              <div class="text-sm font-medium text-aqua-600 dark:text-aqua-400">Age</div>
              <div class="text-lg font-bold text-aqua-800 dark:text-aqua-200">{new Date().getFullYear() - boat.year} yrs</div>
            </div>
          {/if}
        </div>

        <div class="flex gap-2">
          {#if onViewDetails}
            <Button.Root
              onclick={() => onViewDetails?.(boat)}
              class="flex-1 bg-gradient-to-r from-ocean-500 to-aqua-500 hover:from-ocean-600 hover:to-aqua-600 text-white transition-all duration-300"
              size="sm"
            >
              <Eye class="w-4 h-4 mr-2" />
              Details
            </Button.Root>
          {/if}
          <Button.Root variant="outline" size="sm" class="flex-1">
            <Heart class="w-4 h-4 mr-2" />
            Save
          </Button.Root>
        </div>
      </div>
    </Card.Content>
  </Card.Root>
</div>
