<script lang="ts">
  import {
    Chart,
    LineController,
    BarController,
    CategoryScale,
    LinearScale,
    PointElement,
    LineElement,
    BarElement,
    Title,
    Tooltip,
    Legend,
    TimeScale,
    Filler
  } from 'chart.js';
  import type { TooltipItem, ScriptableContext } from 'chart.js';
  import 'chartjs-adapter-date-fns';
  import { onMount, onDestroy } from 'svelte';
  import { animations } from '../../utils/animations';
  import { getChartThemeColors, getDatasetColor, setupThemeWatcher } from '$lib/utils/chartColors';
  import type { SemanticDataPoint } from '$lib/types/charts';

  interface Props {
    data?: SemanticDataPoint[];
    title?: string;
    height?: number;
    chartType?: 'line' | 'bar';
    showConfidenceScore?: boolean;
  }

  let {
    data = [],
    title = 'Semantic Analysis Performance',
    height = 400,
    chartType = 'line',
    showConfidenceScore = true
  }: Props = $props();

  let canvas = $state<HTMLCanvasElement>();
  let chart: Chart;
  let containerElement: HTMLElement;
  let isDark = $state(false);
  let cleanupThemeWatch: (() => void) | undefined;
  let viewportWidth = $state(typeof window !== 'undefined' ? window.innerWidth : 1024);
  let isMobile = $derived(viewportWidth < 640);

  Chart.register(
    LineController,
    BarController,
    CategoryScale,
    LinearScale,
    PointElement,
    LineElement,
    BarElement,
    Title,
    Tooltip,
    Legend,
    TimeScale,
    Filler
  );

  // Transform semantic analysis data into chart format
  const chartData = $derived.by(() => {
    if (!data || data.length === 0) return [];

    return data.map(point => ({
      x: new Date(point.createdAt || point.timestamp || Date.now()).getTime(),
      y: point.processingTimeMs ?? point.processingTime ?? 0,
      confidence: point.confidence ?? 0,
      success: point.success ?? false,
      analysisType: point.analysisType || 'Unknown'
    }));
  });

  function createChart() {
    if (!canvas || chartData.length === 0) return;

    if (chart) {
      chart.destroy();
    }

    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    const currentData = chartData;
    const colors = getChartThemeColors(isDark);
    const ds0 = getDatasetColor(isDark, 2); // indigo
    const ds1 = getDatasetColor(isDark, 1); // emerald

    interface SemanticDataset {
      label: string;
      data: { x: number; y: number }[];
      borderColor: string;
      backgroundColor: string;
      borderWidth: number;
      fill: boolean;
      tension: number;
      pointBackgroundColor: string;
      pointBorderColor: string;
      pointBorderWidth: number;
      pointRadius: number;
      pointHoverRadius: number;
      yAxisID: string;
    }

    const datasets: SemanticDataset[] = [
      {
        label: 'Processing Time (ms)',
        data: currentData.map(d => ({ x: d.x, y: d.y })),
        borderColor: ds0.border,
        backgroundColor: chartType === 'bar' ? ds0.bg : ds0.bgSubtle,
        borderWidth: 3,
        fill: chartType === 'line',
        tension: 0.4,
        pointBackgroundColor: ds0.border,
        pointBorderColor: colors.pointBorder,
        pointBorderWidth: 2,
        pointRadius: 4,
        pointHoverRadius: 8,
        yAxisID: 'y'
      }
    ];

    if (showConfidenceScore) {
      datasets.push({
        label: 'Confidence Score',
        data: currentData
          .filter(d => (d.confidence ?? 0) > 0)
          .map((d) => ({
            x: d.x,
            y: (d.confidence ?? 0) * 100 // Convert to percentage
          })),
        borderColor: ds1.border,
        backgroundColor: chartType === 'bar' ? ds1.bg : ds1.bgSubtle,
        borderWidth: 3,
        fill: chartType === 'line',
        tension: 0.4,
        pointBackgroundColor: ds1.border,
        pointBorderColor: colors.pointBorder,
        pointBorderWidth: 2,
        pointRadius: 4,
        pointHoverRadius: 8,
        yAxisID: 'y1'
      });
    }

    chart = new Chart(ctx, {
      type: chartType,
      data: {
        datasets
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
              color: colors.legendText,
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
              title: (context: TooltipItem<'line'>[] | TooltipItem<'bar'>[]) => {
                const date = new Date(context[0].parsed.x ?? 0);
                return date.toLocaleDateString('en-US', {
                  weekday: 'short',
                  year: 'numeric',
                  month: 'short',
                  day: 'numeric',
                  hour: '2-digit',
                  minute: '2-digit'
                });
              },
              label: (context: TooltipItem<'line'> | TooltipItem<'bar'>) => {
                const dataPoint = currentData[context.dataIndex];
                if (!dataPoint) return '';

                if (context.datasetIndex === 0) {
                  return `Processing Time: ${context.parsed.y ?? 0}ms`;
                } else {
                  return `Confidence: ${(context.parsed.y ?? 0).toFixed(1)}%`;
                }
              },
              afterBody: (context: TooltipItem<'line'>[] | TooltipItem<'bar'>[]) => {
                const dataPoint = currentData[context[0].dataIndex];
                if (!dataPoint) return [];
                return [
                  `Analysis Type: ${dataPoint.analysisType}`,
                  `Status: ${dataPoint.success ? 'Success' : 'Failed'}`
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
                minute: 'HH:mm',
                hour: 'MMM dd HH:mm',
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
            type: 'linear',
            display: true,
            position: 'left',
            beginAtZero: true,
            grid: {
              color: colors.grid,
            },
            ticks: {
              callback: (tickValue: number | string) => `${Number(tickValue)}ms`,
              font: {
                family: 'Inter',
                size: 11
              },
              color: colors.textMuted
            },
            title: {
              display: true,
              text: 'Processing Time (ms)',
              color: colors.textMuted
            }
          },
          ...(showConfidenceScore ? {
            y1: {
              type: 'linear' as const,
              display: true,
              position: 'right' as const,
              min: 0,
              max: 100,
              grid: {
                drawOnChartArea: false,
              },
              ticks: {
                callback: (tickValue: number | string) => `${Number(tickValue)}%`,
                font: {
                  family: 'Inter',
                  size: 11
                },
                color: colors.textMuted
              },
              title: {
                display: true,
                text: 'Confidence (%)',
                color: colors.textMuted
              }
            }
          } : {})
        },
        interaction: {
          intersect: false,
          mode: 'index'
        },
        animation: {
          duration: 1500,
          easing: 'easeOutQuart',
          delay: (context: ScriptableContext<'line'> | ScriptableContext<'bar'>) => {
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

    if (showConfidenceScore && chart.data.datasets[1]) {
      chart.data.datasets[1].data = currentData
        .filter(d => (d.confidence ?? 0) > 0)
        .map(d => ({
          x: d.x,
          y: (d.confidence ?? 0) * 100
        }));
    }

    chart.update('active');
  }

  function handleResize() {
    const w = window.innerWidth;
    const wasMobile = isMobile;
    viewportWidth = w;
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

    if (chartData.length > 0) {
      setTimeout(createChart, 100);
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
    if (chart && data) {
      updateChart();
    }
  });
</script>

<div
  bind:this={containerElement}
  class="bg-card rounded-xl shadow-lg p-6 transform-gpu"
  style="opacity: 0;"
>
  <!-- Chart Header -->
  <div class="flex items-center justify-between mb-6">
    <div>
      <h3 class="text-lg font-semibold text-foreground">{title}</h3>
      <p class="text-sm text-muted-foreground">AI processing performance metrics</p>
    </div>

    <!-- Chart Type Selector -->
    <div class="flex bg-muted rounded-lg p-1">
      <button type="button"
        onclick={() => chartType = 'line'}
        class="px-3 py-1 text-sm font-medium rounded-md transition-all duration-200"
        class:bg-card={chartType === 'line'}
        class:shadow-sm={chartType === 'line'}
        class:text-primary={chartType === 'line'}
        class:text-muted-foreground={chartType !== 'line'}
      >
        Line
      </button>
      <button type="button"
        onclick={() => chartType = 'bar'}
        class="px-3 py-1 text-sm font-medium rounded-md transition-all duration-200"
        class:bg-card={chartType === 'bar'}
        class:shadow-sm={chartType === 'bar'}
        class:text-primary={chartType === 'bar'}
        class:text-muted-foreground={chartType !== 'bar'}
      >
        Bar
      </button>
    </div>
  </div>

  <!-- Chart Container -->
  <div class="relative" style="height: {height}px;">
    {#if chartData.length > 0}
      <canvas bind:this={canvas}></canvas>
    {:else}
      <div class="flex items-center justify-center h-full bg-muted rounded-lg">
        <div class="text-center text-neutral-500">
          <div class="text-4xl mb-4">🧠</div>
          <div class="text-lg font-medium">No analysis data available</div>
          <div class="text-sm mt-1">Semantic analysis results will appear here</div>
        </div>
      </div>
    {/if}
  </div>

  <!-- Chart Statistics -->
  {#if chartData.length > 0}
    {@const avgProcessingTime = chartData.reduce((sum, point) => sum + point.y, 0) / chartData.length}
    {@const successRate = (chartData.filter((point) => point.success).length / chartData.length) * 100}
    {@const avgConfidence = chartData.reduce((sum, point) => sum + (point.confidence ?? 0), 0) / chartData.length * 100}

    <div class="grid grid-cols-3 gap-4 mt-6 pt-6 border-t border-border">
      <div class="text-center">
        <div class="text-2xl font-bold text-indigo-600">
          {Math.round(avgProcessingTime)}ms
        </div>
        <div class="text-sm text-muted-foreground">Avg Processing</div>
      </div>
      <div class="text-center">
        <div class="text-2xl font-bold text-green-600">
          {successRate.toFixed(1)}%
        </div>
        <div class="text-sm text-muted-foreground">Success Rate</div>
      </div>
      <div class="text-center">
        <div class="text-2xl font-bold text-purple-600">
          {avgConfidence.toFixed(1)}%
        </div>
        <div class="text-sm text-muted-foreground">Avg Confidence</div>
      </div>
    </div>
  {/if}
</div>
