<script lang="ts">
  import { onMount, onDestroy } from 'svelte';
  import {
    Chart,
    BarController,
    BarElement,
    CategoryScale,
    LinearScale,
    Tooltip,
  } from 'chart.js';
  import type { ChartConfiguration } from 'chart.js';
  import { getChartPalette, setupThemeWatcher } from '$lib/utils/chartColors';
  import type { DistributionBucket, SegmentDistributions } from '$lib/types/marketMap';

  interface Props {
    distributions: SegmentDistributions;
  }

  let { distributions }: Props = $props();

  Chart.register(BarController, BarElement, CategoryScale, LinearScale, Tooltip);

  let priceCanvas = $state<HTMLCanvasElement>();
  let yearCanvas = $state<HTMLCanvasElement>();
  let lengthCanvas = $state<HTMLCanvasElement>();
  let priceChart: Chart | undefined;
  let yearChart: Chart | undefined;
  let lengthChart: Chart | undefined;
  let isDark = $state(false);
  let cleanupTheme: (() => void) | undefined;

  function buildConfig(buckets: readonly DistributionBucket[], paletteIdx: number): ChartConfiguration<'bar'> {
    const palette = getChartPalette(isDark);
    const color = palette[paletteIdx % palette.length];
    return {
      type: 'bar',
      data: {
        labels: buckets.map((b) => b.label),
        datasets: [
          {
            data: buckets.map((b) => b.count),
            backgroundColor: color.bg,
            borderColor: color.border,
            borderWidth: 1,
            borderRadius: 4,
          },
        ],
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: { legend: { display: false } },
        scales: {
          x: { grid: { display: false } },
          y: { beginAtZero: true, ticks: { precision: 0 } },
        },
      },
    };
  }

  function recreate() {
    priceChart?.destroy();
    yearChart?.destroy();
    lengthChart?.destroy();
    if (priceCanvas) priceChart = new Chart(priceCanvas, buildConfig(distributions.price, 0));
    if (yearCanvas) yearChart = new Chart(yearCanvas, buildConfig(distributions.year, 1));
    if (lengthCanvas) lengthChart = new Chart(lengthCanvas, buildConfig(distributions.length, 2));
  }

  $effect(() => {
    void distributions;
    void isDark;
    recreate();
  });

  onMount(() => {
    const watcher = setupThemeWatcher((dark) => (isDark = dark));
    isDark = watcher.isDark;
    cleanupTheme = watcher.cleanup;
  });

  onDestroy(() => {
    priceChart?.destroy();
    yearChart?.destroy();
    lengthChart?.destroy();
    cleanupTheme?.();
  });
</script>

<div class="grid grid-cols-1 gap-4 md:grid-cols-3">
  <figure data-testid="segment-price-chart" class="rounded-2xl border border-border bg-card p-4">
    <figcaption class="mb-2 text-xs font-semibold uppercase tracking-wide text-muted-foreground">
      Price distribution
    </figcaption>
    <div class="relative h-40">
      <canvas bind:this={priceCanvas} aria-label="Price distribution histogram"></canvas>
    </div>
  </figure>
  <figure data-testid="segment-year-chart" class="rounded-2xl border border-border bg-card p-4">
    <figcaption class="mb-2 text-xs font-semibold uppercase tracking-wide text-muted-foreground">
      Year distribution
    </figcaption>
    <div class="relative h-40">
      <canvas bind:this={yearCanvas} aria-label="Year distribution histogram"></canvas>
    </div>
  </figure>
  <figure data-testid="segment-length-chart" class="rounded-2xl border border-border bg-card p-4">
    <figcaption class="mb-2 text-xs font-semibold uppercase tracking-wide text-muted-foreground">
      Length distribution
    </figcaption>
    <div class="relative h-40">
      <canvas bind:this={lengthCanvas} aria-label="Length distribution histogram"></canvas>
    </div>
  </figure>
</div>
