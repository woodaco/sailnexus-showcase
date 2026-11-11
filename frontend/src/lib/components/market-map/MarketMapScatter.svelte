<script lang="ts">
  import { onMount, onDestroy } from 'svelte';
  import {
    Chart,
    LinearScale,
    LogarithmicScale,
    PointElement,
    BubbleController,
    Tooltip,
    Legend,
  } from 'chart.js';
  import type { ChartConfiguration } from 'chart.js';
  import { getChartPalette, setupThemeWatcher } from '$lib/utils/chartColors';
  import type { MarketSegmentSummary } from '$lib/types/marketMap';

  interface Props {
    segments: readonly MarketSegmentSummary[];
    highlightedSegmentId?: string | null;
    favoriteBoatIds?: ReadonlySet<number>;
    favoriteSegmentIds?: ReadonlySet<string>;
    height?: number;
    onSelectBoat?: (boatId: number) => void;
    onSelectSegment?: (segmentId: string) => void;
  }

  let {
    segments,
    highlightedSegmentId = null,
    favoriteBoatIds = new Set<number>(),
    favoriteSegmentIds = new Set<string>(),
    height = 520,
    onSelectBoat,
    onSelectSegment,
  }: Props = $props();

  Chart.register(LinearScale, LogarithmicScale, PointElement, BubbleController, Tooltip, Legend);

  let canvas = $state<HTMLCanvasElement>();
  let chart: Chart | undefined;
  let isDark = $state(false);
  let cleanupTheme: (() => void) | undefined;
  let prefersReducedMotion = $state(false);

  interface ScatterPoint {
    x: number;
    y: number;
    r: number;
    boatId: number;
    segmentId: string;
    segmentLabel: string;
    title: string;
    isFavorite: boolean;
    isFavoriteSegment: boolean;
  }

  function buildDatasets(palette: ReturnType<typeof getChartPalette>) {
    const datasets = segments.map((segment, idx) => {
      const color = palette[idx % palette.length];
      const isHighlighted = highlightedSegmentId === null || highlightedSegmentId === segment.id;
      const data: ScatterPoint[] = segment.samplePoints
        .filter((p) => p.price != null && p.lengthFt != null && p.price > 0 && p.lengthFt > 0)
        .map((p) => ({
          x: Number(p.lengthFt),
          y: Number(p.price),
          // Radius from coherence: 4–10px. Smaller clusters muted via baseAlpha.
          r: 4 + Math.min(6, Math.round(segment.coherenceScore * 6)),
          boatId: p.boatId,
          segmentId: segment.id,
          segmentLabel: segment.label,
          title: [p.year, p.make, p.model].filter(Boolean).join(' ') || `Listing ${p.boatId}`,
          isFavorite: favoriteBoatIds.has(p.boatId),
          isFavoriteSegment: favoriteSegmentIds.has(segment.id),
        }));
      const fill = isHighlighted ? color.bg : color.bgSubtle;
      const stroke = color.border;
      return {
        label: segment.label,
        data,
        backgroundColor: data.map((pt) => (pt.isFavorite ? stroke : fill)),
        borderColor: data.map((pt) => (pt.isFavoriteSegment ? stroke : 'transparent')),
        borderWidth: data.map((pt) => (pt.isFavoriteSegment ? 2 : 0)),
        pointStyle: data.map((pt) => (pt.isFavorite ? 'star' : 'circle')) as readonly ('star' | 'circle')[],
      };
    });
    return datasets;
  }

  function ensureChart() {
    if (!canvas) return;
    const palette = getChartPalette(isDark);

    if (chart) {
      chart.data.datasets = buildDatasets(palette);
      chart.update(prefersReducedMotion ? 'none' : 'active');
      return;
    }

    const config: ChartConfiguration<'bubble', ScatterPoint[], string> = {
      type: 'bubble',
      data: { datasets: buildDatasets(palette) },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        animation: prefersReducedMotion ? false : { duration: 600, easing: 'easeOutQuart' },
        plugins: {
          legend: { display: false },
          tooltip: {
            callbacks: {
              title: (items) => {
                const p = items[0]?.raw as ScatterPoint | undefined;
                return p ? p.title : '';
              },
              label: (item) => {
                const p = item.raw as ScatterPoint;
                const price = p.y >= 1_000_000 ? `$${(p.y / 1_000_000).toFixed(2)}M` : `$${Math.round(p.y).toLocaleString()}`;
                return [`${p.x.toFixed(1)} ft · ${price}`, `Segment: ${p.segmentLabel}`];
              },
            },
          },
        },
        scales: {
          x: {
            type: 'linear',
            title: { display: true, text: 'Length overall (ft)' },
            min: 15,
          },
          y: {
            type: 'logarithmic',
            title: { display: true, text: 'Asking price (USD)' },
            ticks: {
              callback: (value) => {
                const n = Number(value);
                if (n >= 1_000_000) return `$${(n / 1_000_000).toFixed(0)}M`;
                if (n >= 1000) return `$${Math.round(n / 1000)}k`;
                return `$${n}`;
              },
            },
          },
        },
        onClick: (_event, elements) => {
          if (!elements.length) return;
          const el = elements[0];
          const p = chart?.data.datasets[el.datasetIndex]?.data[el.index] as ScatterPoint | undefined;
          if (!p) return;
          if (onSelectBoat) onSelectBoat(p.boatId);
          else if (onSelectSegment) onSelectSegment(p.segmentId);
        },
      },
    };

    chart = new Chart(canvas, config);
  }

  $effect(() => {
    // Re-render when inputs change.
    void segments;
    void highlightedSegmentId;
    void favoriteBoatIds;
    void favoriteSegmentIds;
    void isDark;
    ensureChart();
  });

  onMount(() => {
    if (typeof window !== 'undefined' && window.matchMedia) {
      const mq = window.matchMedia('(prefers-reduced-motion: reduce)');
      prefersReducedMotion = mq.matches;
      const handler = (e: MediaQueryListEvent) => {
        prefersReducedMotion = e.matches;
      };
      mq.addEventListener('change', handler);
      const watcher = setupThemeWatcher((dark) => (isDark = dark));
      isDark = watcher.isDark;
      cleanupTheme = watcher.cleanup;
      return () => {
        mq.removeEventListener('change', handler);
        cleanupTheme?.();
      };
    }
  });

  onDestroy(() => {
    chart?.destroy();
    chart = undefined;
    cleanupTheme?.();
  });
</script>

<div
  data-testid="market-map-scatter"
  class="relative rounded-2xl border border-border bg-card p-4"
  style:height={`${height}px`}>
  <canvas
    bind:this={canvas}
    aria-label="Scatter chart of boats by length and asking price, colored by market segment"
  ></canvas>
</div>

<!-- A11y mirror: off-screen list so screen readers and keyboard users can navigate
     the same data the canvas presents visually. -->
<div class="sr-only">
  <h3>Market map data (accessible alternative)</h3>
  <ul>
    {#each segments as segment (segment.id)}
      <li>
        <strong>{segment.label}</strong>: {segment.boatCount} boats.
        {#if segment.centroidPriceP50 != null}
          Median price ${Math.round(Number(segment.centroidPriceP50)).toLocaleString()}.
        {/if}
        <button type="button" onclick={() => onSelectSegment?.(segment.id)}>Open segment detail</button>
      </li>
    {/each}
  </ul>
</div>
