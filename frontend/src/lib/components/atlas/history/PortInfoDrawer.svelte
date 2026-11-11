<script lang="ts">
  import { fade, fly } from 'svelte/transition';
  import { MapPin, BookOpen, X } from '@lucide/svelte';
  import type { HistoricalPortDto } from '$lib/types/atlas';
  import type { EraDefinition } from './historyEras';
  import { formatYear } from './historyEras';

  interface Props {
    port: HistoricalPortDto;
    era: EraDefinition;
    onClose: () => void;
  }

  let { port, era, onClose }: Props = $props();
</script>

<div
  class="absolute top-4 right-4 z-20 w-80 max-w-[calc(100vw-2rem)] rounded-2xl bg-ocean-950/95 border border-ocean-700/60 shadow-2xl backdrop-blur-xl text-white overflow-hidden"
  in:fly={{ x: 24, duration: 350, delay: 50 }}
  out:fade={{ duration: 200 }}
>
  <div class="h-1" style="background: linear-gradient(90deg, {era.color}, {era.fillColor});"></div>

  <div class="p-5">
    <!-- Header -->
    <div class="flex items-start justify-between gap-2 mb-3">
      <div class="flex-1 min-w-0">
        <div class="flex items-center gap-2 mb-1.5">
          <MapPin class="w-4 h-4 flex-shrink-0" style="color: {era.fillColor};" />
          <h3 class="font-bold text-lg maritime-font truncate">{port.name}</h3>
        </div>
        <div class="flex items-center gap-2">
          <span
            class="inline-flex items-center px-2 py-0.5 rounded-full text-[10px] font-semibold uppercase tracking-wider"
            style="background: {era.colorDim}; color: {era.fillColor}; border: 1px solid {era.color}40;"
          >
            {era.name}
          </span>
          <span class="text-xs text-ocean-400">
            {formatYear(port.eraStartYear)} &ndash; {formatYear(port.eraEndYear)}
          </span>
        </div>
      </div>
      <button
        type="button"
        onclick={onClose}
        class="p-1.5 rounded-lg hover:bg-ocean-800 transition-colors text-ocean-400 hover:text-white"
        aria-label="Close port details"
      >
        <X class="w-4 h-4" />
      </button>
    </div>

    <!-- Summary -->
    <p class="text-sm text-ocean-200 leading-relaxed mb-4">{port.summary}</p>

    <!-- Cultural artwork -->
    {#if port.culturalArtworkUrl}
      <img
        src={port.culturalArtworkUrl}
        alt={port.name}
        class="rounded-xl w-full h-32 object-cover mb-2"
      />
      {#if port.culturalArtworkAttribution}
        <div class="text-[10px] text-ocean-500 mb-3 italic">
          {port.culturalArtworkAttribution}
        </div>
      {/if}
    {/if}

    <!-- Codex link -->
    {#if port.linkedCodexEntrySlug}
      <a
        href={`/app/atlas/entry/${port.linkedCodexEntrySlug}`}
        class="inline-flex items-center gap-1.5 text-sm font-medium transition-colors hover:underline"
        style="color: {era.fillColor};"
      >
        <BookOpen class="w-3.5 h-3.5" />
        Read the full story
      </a>
    {/if}
  </div>
</div>
