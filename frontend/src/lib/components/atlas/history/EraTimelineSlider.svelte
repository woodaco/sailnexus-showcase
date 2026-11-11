<script lang="ts">
  import { Clock } from '@lucide/svelte';
  import type { EraDefinition } from './historyEras';
  import { ERAS, ERA_MIN, ERA_MAX } from './historyEras';

  interface Props {
    eraYear: number;
    currentEra: EraDefinition;
    eraLabel: string;
    sliderProgress: number;
    timelineEl?: HTMLDivElement;
  }

  let {
    eraYear = $bindable(),
    currentEra,
    eraLabel,
    sliderProgress,
    timelineEl = $bindable()
  }: Props = $props();

  function eraBandStyle(era: EraDefinition): string {
    const totalRange = ERA_MAX - ERA_MIN;
    const left = ((era.start - ERA_MIN) / totalRange) * 100;
    const width = ((era.end - era.start) / totalRange) * 100;
    return `left: ${left}%; width: ${width}%;`;
  }
</script>

<div class="absolute bottom-0 inset-x-0 z-10 pt-16 pb-5 px-4 bg-gradient-to-t from-ocean-950 via-ocean-950/90 to-transparent pointer-events-none">
  <div bind:this={timelineEl} class="max-w-3xl mx-auto pointer-events-auto">

    <!-- Current year display -->
    <div class="flex items-center justify-center mb-3">
      <div
        class="inline-flex items-center gap-2 px-4 py-1.5 rounded-full border"
        style="background: {currentEra.colorDim}; border-color: {currentEra.color};"
      >
        <Clock class="w-3.5 h-3.5" style="color: {currentEra.color};" />
        <span class="text-2xl font-bold text-white maritime-font tabular-nums">{eraLabel}</span>
        <span class="text-xs font-medium uppercase tracking-wider" style="color: {currentEra.fillColor};">
          {currentEra.name}
        </span>
      </div>
    </div>

    <!-- Timeline bar with era bands -->
    <div class="relative h-3 rounded-full bg-ocean-900/80 border border-ocean-800/50 overflow-hidden mb-1.5">
      {#each ERAS as era}
        <div
          class="absolute top-0 bottom-0 transition-opacity duration-300"
          style="{eraBandStyle(era)} background: {era.colorDim}; opacity: {currentEra.name === era.name ? 1 : 0.4};"
        ></div>
      {/each}

      <div
        class="absolute top-0 bottom-0 left-0 rounded-full transition-all duration-75"
        style="width: {sliderProgress}%; background: linear-gradient(90deg, {ERAS[0].color}, {currentEra.color});"
      ></div>
    </div>

    <!-- Range input overlaid on the bar -->
    <input
      type="range"
      min={ERA_MIN}
      max={ERA_MAX}
      step="10"
      bind:value={eraYear}
      class="era-slider"
      aria-label="Era year slider"
    />

    <!-- Era labels -->
    <div class="relative h-5 mt-0.5">
      {#each ERAS as era}
        {@const totalRange = ERA_MAX - ERA_MIN}
        {@const midPct = ((((era.start + era.end) / 2) - ERA_MIN) / totalRange) * 100}
        <button
          type="button"
          class="absolute -translate-x-1/2 text-[10px] font-medium tracking-wide transition-all duration-200 px-1 py-0.5 rounded hover:scale-110"
          style="left: {midPct}%; color: {currentEra.name === era.name ? era.fillColor : 'rgb(148 163 184)'}; opacity: {currentEra.name === era.name ? 1 : 0.6};"
          onclick={() => (eraYear = Math.floor((era.start + era.end) / 2))}
        >
          {era.name}
        </button>
      {/each}
    </div>

    <div class="flex items-center justify-between text-[10px] text-ocean-500 mt-0.5 px-0.5">
      <span>500 BC</span>
      <span>2026 AD</span>
    </div>
  </div>
</div>

<style>
  .era-slider {
    display: block;
    width: 100%;
    height: 28px;
    margin-top: -22px;
    position: relative;
    z-index: 2;
    -webkit-appearance: none;
    appearance: none;
    background: transparent;
    cursor: pointer;
  }

  .era-slider::-webkit-slider-runnable-track {
    height: 12px;
    background: transparent;
    border-radius: 9999px;
  }

  .era-slider::-webkit-slider-thumb {
    -webkit-appearance: none;
    appearance: none;
    width: 20px;
    height: 20px;
    border-radius: 50%;
    background: #38bdf8;
    border: 3px solid white;
    box-shadow: 0 0 12px rgba(56, 189, 248, 0.5), 0 2px 8px rgba(0, 0, 0, 0.4);
    margin-top: -4px;
    cursor: grab;
    transition: transform 0.15s ease;
  }

  .era-slider::-webkit-slider-thumb:hover {
    transform: scale(1.15);
  }

  .era-slider::-webkit-slider-thumb:active {
    cursor: grabbing;
    transform: scale(1.1);
  }

  .era-slider::-moz-range-track {
    height: 12px;
    background: transparent;
    border-radius: 9999px;
  }

  .era-slider::-moz-range-thumb {
    width: 20px;
    height: 20px;
    border-radius: 50%;
    background: #38bdf8;
    border: 3px solid white;
    box-shadow: 0 0 12px rgba(56, 189, 248, 0.5), 0 2px 8px rgba(0, 0, 0, 0.4);
    cursor: grab;
    transition: transform 0.15s ease;
  }

  .era-slider::-moz-range-thumb:hover {
    transform: scale(1.15);
  }

  .era-slider::-moz-range-thumb:active {
    cursor: grabbing;
  }

  .era-slider:focus-visible::-webkit-slider-thumb {
    outline: 2px solid #38bdf8;
    outline-offset: 3px;
  }

  .era-slider:focus-visible::-moz-range-thumb {
    outline: 2px solid #38bdf8;
    outline-offset: 3px;
  }
</style>
