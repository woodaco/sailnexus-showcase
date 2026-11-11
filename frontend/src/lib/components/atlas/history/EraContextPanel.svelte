<script lang="ts">
  import type { EraDefinition, TimelineEvent } from './historyEras';
  import { ERA_DESCRIPTIONS, formatYear } from './historyEras';

  interface Props {
    currentEra: EraDefinition;
    eraYear: number;
    nearbyEvents: TimelineEvent[];
    visiblePortsCount: number;
    visibleVoyagesCount: number;
  }

  let {
    currentEra,
    eraYear,
    nearbyEvents,
    visiblePortsCount,
    visibleVoyagesCount
  }: Props = $props();
</script>

<div
  class="absolute bottom-44 left-4 z-10 w-72 max-w-[calc(100vw-2rem)]
         rounded-xl bg-ocean-950/90 border border-ocean-800/50
         backdrop-blur-md shadow-xl text-white p-4
         transition-all duration-300 hidden sm:block"
  style="border-left: 3px solid {currentEra.color};"
>
  <div class="flex items-center gap-2 mb-2">
    <div class="w-2 h-2 rounded-full flex-shrink-0" style="background: {currentEra.fillColor};"></div>
    <h4 class="text-sm font-bold uppercase tracking-wider" style="color: {currentEra.fillColor};">
      {currentEra.name} Era
    </h4>
  </div>
  <p class="text-xs text-ocean-300 leading-relaxed mb-3">
    {ERA_DESCRIPTIONS[currentEra.name]}
  </p>

  {#if nearbyEvents.length > 0}
    <div class="border-t border-ocean-800/50 pt-2">
      <span class="text-[10px] uppercase tracking-wider text-ocean-500 font-medium">
        Nearby events
      </span>
      <ul class="mt-1.5 space-y-1">
        {#each nearbyEvents as evt}
          {@const dist = Math.abs(evt.year - eraYear)}
          <li class="flex items-start gap-2 text-xs">
            <span
              class="tabular-nums font-medium flex-shrink-0 w-14 text-right"
              style="color: {dist <= 10 ? currentEra.fillColor : 'rgb(148 163 184)'};"
            >
              {formatYear(evt.year)}
            </span>
            <span class="text-ocean-200" style="opacity: {dist <= 10 ? 1 : 0.7};">
              {evt.label}
            </span>
          </li>
        {/each}
      </ul>
    </div>
  {/if}

  <div class="mt-3 pt-2 border-t border-ocean-800/50 text-[10px] text-ocean-500">
    Showing {visiblePortsCount} port{visiblePortsCount !== 1 ? 's' : ''} and {visibleVoyagesCount} voyage{visibleVoyagesCount !== 1 ? 's' : ''}
  </div>
</div>
