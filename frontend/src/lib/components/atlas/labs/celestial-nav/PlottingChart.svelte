<script lang="ts">
  import { fly } from 'svelte/transition';
  import { ChevronRight, Crosshair } from '@lucide/svelte';
  import type { Exercise, PlotPoint } from './types';
  import { CHART_PAD, CHART_SIZE } from './types';
  import { actualChartOffset, chartGridLines } from './calculations';

  interface Props {
    exercise: Exercise;
    plotPoints: PlotPoint[];
    fixPlotted: boolean;
    plotSvgEl?: SVGSVGElement;
    onPlotClick: (e: MouseEvent) => void;
    onAdvance: () => void;
  }

  let {
    exercise,
    plotPoints,
    fixPlotted,
    plotSvgEl = $bindable(),
    onPlotClick,
    onAdvance
  }: Props = $props();

  const apChartPos = { x: CHART_SIZE / 2, y: CHART_SIZE / 2 };
  const offset = $derived(actualChartOffset(exercise));
</script>

<div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-[#0c1425]/80 p-5" in:fly={{ y: 10, duration: 300 }}>
  <h3 class="text-base font-bold text-neutral-900 dark:text-white maritime-font mb-3 flex items-center gap-2">
    <Crosshair class="w-4 h-4 text-ocean-400" />
    Position Plot
  </h3>
  <p class="text-xs text-neutral-500 mb-3">
    {#if exercise.id === 2}
      Click on the chart to plot two points defining your Line of Position (LOP) perpendicular to the azimuth ({exercise.azimuth}°) through the intercept distance ({exercise.intercept} nm) from the assumed position (AP).
    {:else}
      Click to plot two LOPs (two points each). The intersection is your fix. Place it within 5nm of the actual position.
    {/if}
  </p>

  <!-- svelte-ignore a11y_click_events_have_key_events -->
  <!-- svelte-ignore a11y_no_static_element_interactions -->
  <svg
    bind:this={plotSvgEl}
    viewBox="0 0 {CHART_SIZE} {CHART_SIZE}"
    class="w-full max-w-[300px] mx-auto select-none rounded-lg border border-neutral-700 bg-[#0a1628]"
    style="cursor: {fixPlotted ? 'default' : 'crosshair'};"
    onclick={onPlotClick}
  >
    {#each chartGridLines() as line}
      <line x1={line.x1} y1={line.y1} x2={line.x2} y2={line.y2} stroke="#1e3a5f" stroke-width="0.5" opacity="0.5" />
    {/each}

    <text x={CHART_PAD} y={CHART_PAD - 5} fill="#4a90b8" font-size="8" opacity="0.6">N</text>
    <text x={CHART_SIZE - CHART_PAD} y={CHART_SIZE - 5} fill="#4a90b8" font-size="8" text-anchor="end" opacity="0.6">S</text>
    <text x={5} y={CHART_SIZE / 2} fill="#4a90b8" font-size="8" opacity="0.6">W</text>
    <text x={CHART_SIZE - 5} y={CHART_SIZE / 2} fill="#4a90b8" font-size="8" text-anchor="end" opacity="0.6">E</text>

    <circle cx={apChartPos.x} cy={apChartPos.y} r="5" fill="none" stroke="#f59e0b" stroke-width="1.5" />
    <line x1={apChartPos.x - 8} y1={apChartPos.y} x2={apChartPos.x + 8} y2={apChartPos.y} stroke="#f59e0b" stroke-width="1" />
    <line x1={apChartPos.x} y1={apChartPos.y - 8} x2={apChartPos.x} y2={apChartPos.y + 8} stroke="#f59e0b" stroke-width="1" />
    <text x={apChartPos.x + 10} y={apChartPos.y - 8} fill="#f59e0b" font-size="9" font-weight="600">AP</text>

    {#each plotPoints as pt, i}
      <circle cx={pt.x} cy={pt.y} r="3" fill="#38bdf8" />
      {#if i > 0 && i % 2 !== 0}
        <line
          x1={plotPoints[i - 1].x} y1={plotPoints[i - 1].y}
          x2={pt.x} y2={pt.y}
          stroke="#38bdf8"
          stroke-width="1.5"
          stroke-dasharray="6 3"
        />
        <text x={(plotPoints[i - 1].x + pt.x) / 2 + 5} y={(plotPoints[i - 1].y + pt.y) / 2 - 5} fill="#38bdf8" font-size="8">LOP {Math.ceil((i + 1) / 2)}</text>
      {/if}
    {/each}

    {#if fixPlotted}
      {@const ax = apChartPos.x + offset.x}
      {@const ay = apChartPos.y + offset.y}
      <circle cx={ax} cy={ay} r="4" fill="#22c55e" opacity="0.8" />
      <circle cx={ax} cy={ay} r="8" fill="none" stroke="#22c55e" stroke-width="1" opacity="0.5" />
      <text x={ax + 12} y={ay + 3} fill="#22c55e" font-size="9" font-weight="600">ACTUAL</text>
    {/if}

    <text x={CHART_SIZE / 2} y={15} text-anchor="middle" fill="#64748b" font-size="9">
      {exercise.id === 2 ? 'Morning Sight LOP Plot' : 'Star Fix Plot'}
    </text>
  </svg>

  <div class="mt-3 text-center">
    {#if fixPlotted}
      <p class="text-sm text-green-400 font-medium">Position plotted. Actual position shown for comparison.</p>
      <button
        type="button"
        onclick={onAdvance}
        class="mt-3 inline-flex items-center gap-2 px-4 py-2 text-sm font-medium rounded-lg bg-ocean-600 hover:bg-ocean-500 text-white transition-colors"
      >
        Complete Exercise
        <ChevronRight class="w-4 h-4" />
      </button>
    {:else}
      <p class="text-xs text-neutral-500">
        {exercise.id === 2
          ? `Click to place LOP endpoints (${plotPoints.length}/2 points)`
          : `Click to place two LOPs (${plotPoints.length}/4 points)`
        }
      </p>
    {/if}
  </div>
</div>
