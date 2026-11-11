<script lang="ts">
  import {
    Chart,
    LineController,
    CategoryScale,
    LinearScale,
    PointElement,
    LineElement,
    Title,
    Tooltip,
    Legend,
    TimeScale,
    Filler
  } from 'chart.js';
  import type { TooltipItem, ScriptableContext, Tick } from 'chart.js';
  import 'chartjs-adapter-date-fns';
  import { onMount, onDestroy } from 'svelte';
  import { animations } from '../../utils/animations';
  import { getChartThemeColors, getDatasetColor, setupThemeWatcher } from '$lib/utils/chartColors';
  import type { PriceTrendDataPoint } from '$lib/types/charts';

  interface Props {
    data?: PriceTrendDataPoint[];
    title?: string;
    height?: number;
    timeRange?: '1M' | '3M' | '6M' | '1Y' | 'ALL';
  }

  let { data = [], title = 'Price Trends', height = 400, timeRange = '6M' }: Props = $props();

  let canvas = $state<HTMLCanvasElement>();
  let chart: Chart;
  let containerElement: HTMLElement;
  let isDark = $state(false);
  let cleanupThemeWatch: (() => void) | undefined;
  let viewportWidth = $state(typeof window !== 'undefined' ? window.innerWidth : 1024);
  let isMobile = $derived(viewportWidth < 640);

  Chart.register(
    LineController,
    CategoryScale,
    LinearScale,
    PointElement,
    LineElement,
    Title,
    Tooltip,
    Legend,
    TimeScale,
    Filler
  );

  // Transform real data from backend into chart format.
  // We drop zero-priced rows so days that legitimately had no priced
  // activity don't drag the chart-level average down to a meaningless
  // figure (the bug behind "Avg Price = $5K" when individual makes
  // averaged $12K–$34K).
  const chartData = $derived.by(() => {
    if (!data || data.length === 0) return [];

    return data
      .map((point) => ({
        x: new Date(point.date || point.x?.toString() || Date.now()).getTime(),
        y: point.y ?? 0,
        avgLength: typeof point.avgLength === 'number' ? point.avgLength : 0,
        volume: typeof point.volume === 'number' ? point.volume : 0
      }))
      .filter((p) => p.y > 0);
  });

  function createChart() {
    if (!canvas || chartData.length === 0) return;

    // Destroy existing chart before reusing the canvas
    if (chart) {
      chart.destroy();
    }

    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    const currentData = chartData;
    const colors = getChartThemeColors(isDark);
    const ds = getDatasetColor(isDark, 0);

    chart = new Chart(ctx, {
      type: 'line',
      data: {
        datasets: [
          {
            label: 'Average Price',
            data: currentData.map(d => ({ x: d.x, y: d.y })),
            borderColor: ds.border,
            backgroundColor: ds.bgSubtle,
            borderWidth: 3,
            fill: true,
            tension: 0.4,
            pointBackgroundColor: ds.border,
            pointBorderColor: colors.pointBorder,
            pointBorderWidth: 2,
            pointRadius: 4,
            pointHoverRadius: 8,
            pointHoverBorderColor: colors.pointBorder,
            pointHoverBorderWidth: 3
          }
        ]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          title: {
            display: true,
            text: title,
            font: {
              size: 18,
              weight: 'bold',
              family: 'Inter'
            },
            color: colors.text
          },
          legend: {
            position: isMobile ? 'bottom' : 'top',
            labels: {
              font: {
                family: 'Inter',
                size: 12
              },
              usePointStyle: true,
              pointStyle: 'circle',
              padding: isMobile ? 10 : 20
            }
          },
          tooltip: {
            backgroundColor: colors.tooltipBg,
            titleColor: colors.tooltipText,
            bodyColor: colors.tooltipText,
            borderColor: colors.tooltipBorder,
            borderWidth: 1,
            cornerRadius: 8,
            displayColors: true,
            callbacks: {
              title: (context: TooltipItem<'line'>[]) => {
                const date = new Date(context[0].parsed.x ?? 0);
                return date.toLocaleDateString('en-US', {
                  weekday: 'long',
                  year: 'numeric',
                  month: 'long',
                  day: 'numeric'
                });
              },
              label: (context: TooltipItem<'line'>) => {
                const value = context.parsed.y ?? 0;
                const formatted = new Intl.NumberFormat('en-US', {
                  style: 'currency',
                  currency: 'USD',
                  minimumFractionDigits: 0,
                  maximumFractionDigits: 0
                }).format(value);
                return `${context.dataset.label}: ${formatted}`;
              },
              afterBody: (context: TooltipItem<'line'>[]) => {
                const dataPoint = currentData[context[0].dataIndex];
                if (!dataPoint) return [];
                return [
                  // Remove synthetic metrics that backend doesn't provide
                ];
              }
            }
          }
        },
        scales: {
          x: {
            type: 'time',
            time: {
              displayFormats: {
                day: 'MMM dd',
                week: 'MMM dd',
                month: 'MMM yyyy'
              }
            },
            grid: {
              color: colors.grid,
            },
            ticks: {
              font: {
                family: 'Inter',
                size: 11
              },
              color: colors.textMuted
            }
          },
          y: {
            beginAtZero: false,
            grid: {
              color: colors.grid,
            },
            ticks: {
              callback: function (this: import('chart.js').Scale, tickValue: number | string) {
                return new Intl.NumberFormat('en-US', {
                  style: 'currency',
                  currency: 'USD',
                  minimumFractionDigits: 0,
                  maximumFractionDigits: 0,
                  notation: 'compact'
                }).format(Number(tickValue));
              },
              font: {
                family: 'Inter',
                size: 11
              },
              color: colors.textMuted
            }
          }
        },
        interaction: {
          intersect: false,
          mode: 'index'
        },
        elements: {
          point: {
            hoverBorderWidth: 3
          }
        },
        animation: {
          duration: 1500,
          easing: 'easeOutQuart',
          delay: (context: ScriptableContext<'line'>) => {
            return context.type === 'data' && context.mode === 'default'
              ? context.dataIndex * 10
              : 0;
          }
        }
      }
    });
  }

  function updateChart() {
    if (!chart) return;

    const currentData = chartData;
    chart.data.datasets[0].data = currentData.map(d => ({ x: d.x, y: d.y }));

    chart.update('active');
  }

  function handleResize() {
    const w = window.innerWidth;
    const wasMobile = isMobile;
    viewportWidth = w;
    // Rebuild chart only when crossing the 640px breakpoint to avoid churn.
    if (chart && wasMobile !== (w < 640)) {
      createChart();
    }
  }

  onMount(() => {
    const result = setupThemeWatcher((dark) => {
      isDark = dark;
      if (chart) createChart();
    });
    isDark = result.isDark;
    cleanupThemeWatch = result.cleanup;
    viewportWidth = window.innerWidth;
    window.addEventListener('resize', handleResize, { passive: true });
  });

  $effect(() => {
    if (containerElement) {
      animations.scrollReveal(containerElement, {
        animation: 'slideUp'
      });
    }

    // Re-render the chart whenever the dataset transitions to a non-empty
    // state (or the data itself changes). The canvas is only inserted into
    // the DOM by the `{#if chartData.length > 0}` block below, so this
    // effect must fire AFTER that conditional has mounted the element —
    // queueMicrotask ensures DOM commit completes before createChart runs.
    if (chartData.length > 0) {
      queueMicrotask(() => {
        if (canvas) createChart();
      });
    }
  });

  onDestroy(() => {
    if (chart) {
      chart.destroy();
    }
    cleanupThemeWatch?.();
    if (typeof window !== 'undefined') {
      window.removeEventListener('resize', handleResize);
    }
  });

  $effect(() => {
    if (chart && timeRange) {
      updateChart();
    }
  });
</script>

<div
  bind:this={containerElement}
  class="bg-card rounded-xl shadow-lg p-6 transform-gpu"
  style="opacity: 0;"
>
  <!-- Chart Controls -->
  <div class="flex items-center justify-between mb-6">
    <div>
      <h3 class="text-lg font-semibold text-foreground">{title}</h3>
      <p class="text-sm text-muted-foreground">Historical average prices from listings data</p>
    </div>

    <!-- Time Range Selector -->
    <div class="flex bg-muted rounded-lg p-1">
      {#each ['1M', '3M', '6M', '1Y', 'ALL'] as range}
        <button type="button"
          onclick={() => timeRange = range as '1M' | '3M' | '6M' | '1Y' | 'ALL'}
          class="px-3 py-1 text-sm font-medium rounded-md transition-all duration-200"
          class:bg-card={timeRange === range}
          class:shadow-sm={timeRange === range}
          class:text-primary={timeRange === range}
          class:text-muted-foreground={timeRange !== range}
        >
          {range}
        </button>
      {/each}
    </div>
  </div>

  <!-- Chart Container -->
  <div class="relative" style="height: {height}px;">
    {#if chartData.length > 0}
      <canvas bind:this={canvas}></canvas>
    {:else}
      <div class="flex items-center justify-center h-full bg-muted rounded-lg">
        <div class="text-center text-muted-foreground">
          <div class="text-lg font-medium">No price trend data available</div>
          <div class="text-sm mt-1">Data will appear here when backend provides price history</div>
        </div>
      </div>
    {/if}
  </div>

  <!-- Chart Stats - calculated from real data.
       Avg Price is volume-weighted when the backend supplied per-day
       volume, so a few high-volume days don't get drowned out by many
       low-volume days. Falls back to simple mean when volume is absent.
       Price-change chip is suppressed when the dataset is too thin to
       support a credible period-over-period delta (< 7 priced days). -->
  {#if chartData.length > 0}
    {@const totalVolume = chartData.reduce((sum, p) => sum + (p.volume ?? 0), 0)}
    {@const avgPrice = totalVolume > 0
      ? chartData.reduce((sum, p) => sum + p.y * (p.volume ?? 0), 0) / totalVolume
      : chartData.reduce((sum, point) => sum + point.y, 0) / chartData.length}
    {@const firstPrice = chartData[0]?.y || 0}
    {@const lastPrice = chartData[chartData.length - 1]?.y || 0}
    {@const priceChange = firstPrice > 0 ? ((lastPrice - firstPrice) / firstPrice) * 100 : 0}
    {@const hasReliableDelta = chartData.length >= 7 && Math.abs(priceChange) > 0.01}

    <div class="grid grid-cols-3 gap-4 mt-6 pt-6 border-t border-border">
      <div class="text-center">
        <div class="text-2xl font-bold text-foreground">
          ${avgPrice >= 1000 ? `${Math.round(avgPrice / 1000)}K` : Math.round(avgPrice).toLocaleString()}
        </div>
        <div class="text-sm text-muted-foreground">Avg Price</div>
      </div>
      <div class="text-center">
        {#if hasReliableDelta}
          <div class="text-2xl font-bold" class:text-green-600={priceChange >= 0} class:text-red-600={priceChange < 0}>
            {priceChange >= 0 ? '+' : ''}{priceChange.toFixed(1)}%
          </div>
        {:else}
          <div class="text-2xl font-bold text-muted-foreground" title="Not enough priced days to compute a reliable period-over-period change">—</div>
        {/if}
        <div class="text-sm text-muted-foreground">Price Change</div>
      </div>
      <div class="text-center">
        <div class="text-2xl font-bold text-primary">{chartData.length}</div>
        <div class="text-sm text-muted-foreground">Priced Days</div>
      </div>
    </div>
  {/if}
</div>
