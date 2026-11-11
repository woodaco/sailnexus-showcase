<script lang="ts">
  import { formatLatLng, type LatLng, type LegKind } from './journeyGeoUtils';

  let {
    position,
    nearestPort,
    bearing = 0,
    legKind = null,
    label = "Captain's log"
  }: {
    position: LatLng | null;
    nearestPort: string | null;
    bearing?: number;
    legKind?: LegKind | null;
    label?: string;
  } = $props();

  const coords = $derived(formatLatLng(position));
  const isFlying = $derived(legKind === 'fly');
</script>

<div
  class="journey-hud absolute bottom-4 left-4 z-[450] pointer-events-none select-none
    min-w-[220px] max-w-[320px]"
  aria-hidden="true"
>
  <div class="flex items-center gap-2 mb-1.5">
    <div class="w-1.5 h-1.5 rounded-full {isFlying ? 'bg-amber-400' : 'bg-ocean-400'} animate-pulse"></div>
    <span class="text-xs uppercase tracking-[0.15em] {isFlying ? 'text-amber-200' : 'text-ocean-200'} font-semibold">
      {isFlying ? 'In flight' : label}
    </span>
  </div>

  <div class="text-sm font-bold text-white tabular-nums mb-0.5">
    {coords}
  </div>

  {#if isFlying}
    <div class="text-xs text-amber-100 truncate">
      35,000 ft · transit
    </div>
  {:else if nearestPort}
    <div class="text-xs text-ocean-100 truncate">
      near {nearestPort}
    </div>
  {/if}

  <div class="mt-1 pt-1 border-t border-white/10 flex items-center justify-between text-xs text-ocean-100">
    <span>{isFlying ? 'HDG' : 'BRG'} {Math.round(bearing).toString().padStart(3, '0')}°</span>
    <span class="text-white/50">{isFlying ? 'Over land' : 'Current position'}</span>
  </div>
</div>
