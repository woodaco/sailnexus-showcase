<script lang="ts">
  import {
    Chart,
    CategoryScale,
    LinearScale,
    PointElement,
    LineElement,
    BarElement,
    BubbleController,
    Title,
    Tooltip,
    Legend,
    Filler
  } from 'chart.js';
  import type { TooltipItem, ScriptableContext } from 'chart.js';
  import { onMount, onDestroy } from 'svelte';
  import { animations } from '../../utils/animations';
  import { getChartThemeColors, getDatasetColor, getChartPalette, getCategoryColors, setupThemeWatcher } from '$lib/utils/chartColors';
  import type { ClusterDataPoint } from '$lib/types/charts';

  interface Props {
    data?: ClusterDataPoint[];
    title?: string;
    height?: number;
    chartType?: 'bubble' | 'scatter' | 'bar';
    colorByCategory?: boolean;
  }

  let {
    data = [],
    title = 'Cluster Analysis',
    height = 400,
    chartType = 'bubble',
    colorByCategory = true
  }: Props = $props();

  let canvas = $state<HTMLCanvasElement>();
  let chart: Chart;
  let containerElement: HTMLElement;
  let isDark = $state(false);
  let cleanupThemeWatch: (() => void) | undefined;
  let viewportWidth = $state(typeof window !== 'undefined' ? window.innerWidth : 1024);
  let isMobile = $derived(viewportWidth < 640);

  Chart.register(
    CategoryScale,
    LinearScale,
    PointElement,
    LineElement,
    BarElement,
    BubbleController,
    Title,
    Tooltip,
    Legend,
    Filler
  );

  // Local interfaces for chart data shapes
  interface BarDataPoint {
    x: string;
    y: number;
    coherence: number;
    category: string;
  }

  interface BubbleScatterDataPoint {
    x: number;
    y: number;
    r: number;
    label: string;
    category: string;
    characteristics: string;
  }

  // Transform cluster data into chart format
  const chartData = $derived.by(() => {
    if (!data || data.length === 0) return [];

    if (chartType === 'bar') {
      // Bar chart showing cluster sizes
      return data.map((cluster, index) => ({
        x: cluster.clusterLabel || `Cluster ${index + 1}`,
        y: cluster.size ?? 0,
        coherence: cluster.coherenceScore ?? 0,
        category: cluster.marketCategory || 'General'
      }));
    }

    // Bubble/scatter chart data
    return data.map((cluster, index) => ({
      x: cluster.coherenceScore || Math.random(), // Coherence score on X axis
      y: cluster.size || Math.random() * 100, // Cluster size on Y axis
      r: chartType === 'bubble' ? Math.max(5, (cluster.size || 10) / 2) : 5, // Bubble size
      label: cluster.clusterLabel || `Cluster ${index + 1}`,
      category: cluster.marketCategory || 'General',
      characteristics: (cluster.keyCharacteristics || []).join(', ')
    }));
  });

  // Group data by category for colored datasets
  const categoryDatasets = $derived.by(() => {
    if (!colorByCategory || chartType === 'bar') return null;

    const catColors = getCategoryColors(isDark);
    const grouped = chartData.reduce((acc: Record<string, BubbleScatterDataPoint[]>, point) => {
      const bsPoint = point as BubbleScatterDataPoint;
      const category = bsPoint.category || 'General';
      if (!acc[category]) {
        acc[category] = [];
      }
      acc[category].push(bsPoint);
      return acc;
    }, {} as Record<string, BubbleScatterDataPoint[]>);

    return Object.entries(grouped).map(([category, points]) => {
      const color = catColors[category] || catColors.Default;
      return {
        label: category,
        data: points,
        backgroundColor: color.bg,
        borderColor: color.border,
        borderWidth: 2,
        pointRadius: chartType === 'bubble' ? undefined : 6,
        pointHoverRadius: chartType === 'bubble' ? undefined : 8
      };
    });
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
    const catColors = getCategoryColors(isDark);
    const palette = getChartPalette(isDark);

    if (chartType === 'bar') {
      // Bar chart for cluster sizes
      chart = new Chart(ctx, {
        type: 'bar',
        data: {
          labels: currentData.map((d) => ('x' in d ? String(d.x) : '')),
          datasets: [{
            label: 'Cluster Size',
            data: currentData.map((d) => ('y' in d ? d.y : 0)),
            backgroundColor: currentData.map((d) => {
              const cat = 'category' in d ? (d as BarDataPoint).category : 'Default';
              const color = catColors[cat] || catColors.Default;
              return color.bg;
            }),
            borderColor: currentData.map((d) => {
              const cat = 'category' in d ? (d as BarDataPoint).category : 'Default';
              const color = catColors[cat] || catColors.Default;
              return color.border;
            }),
            borderWidth: 2,
            borderRadius: 4,
            borderSkipped: false
          }]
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
              display: false
            },
            tooltip: {
              backgroundColor: colors.tooltipBg,
              titleColor: colors.tooltipText,
              bodyColor: colors.tooltipText,
              borderColor: colors.tooltipBorder,
              borderWidth: 1,
              cornerRadius: 8,
              callbacks: {
                label: (context: TooltipItem<'bar'>) => {
                  const dataPoint = currentData[context.dataIndex] as BarDataPoint | undefined;
                  return [
                    `Size: ${context.parsed.y} items`,
                    `Coherence: ${((dataPoint?.coherence ?? 0) * 100).toFixed(1)}%`,
                    `Category: ${dataPoint?.category}`
                  ];
                }
              }
            }
          },
          scales: {
            x: {
              grid: {
                color: colors.grid,
              },
              ticks: {
                font: {
                  family: 'Inter',
                  size: 11
                },
                color: colors.textMuted,
                maxRotation: 45
              }
            },
            y: {
              beginAtZero: true,
              grid: {
                color: colors.grid,
              },
              ticks: {
                font: {
                  family: 'Inter',
                  size: 11
                },
                color: colors.textMuted
              },
              title: {
                display: true,
                text: 'Cluster Size',
                color: colors.textMuted
              }
            }
          },
          animation: {
            duration: 1500,
            easing: 'easeOutQuart',
            delay: (context: ScriptableContext<'bar'>) => {
              return context.type === 'data' && context.mode === 'default'
                ? context.dataIndex * 100
                : 0;
            }
          }
        }
      });
    } else {
      // Bubble or scatter chart
      const defaultColor = getDatasetColor(isDark, 2);
      const datasets = colorByCategory && categoryDatasets
        ? categoryDatasets
        : [{
            label: 'Clusters',
            data: currentData,
            backgroundColor: defaultColor.bg,
            borderColor: defaultColor.border,
            borderWidth: 2,
            pointRadius: chartType === 'bubble' ? undefined : 6,
            pointHoverRadius: chartType === 'bubble' ? undefined : 8
          }];

      // Data points carry extra metadata (label, category, characteristics) accessed via tooltip context.raw
      const chartConfig = {
        type: (chartType === 'bubble' ? 'bubble' : 'scatter') as 'bubble' | 'scatter',
        data: {
          datasets: datasets!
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
              display: colorByCategory,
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
                title: (context: TooltipItem<'bubble'>[] | TooltipItem<'scatter'>[]) => {
                  const dataPoint = context[0].raw as BubbleScatterDataPoint;
                  return dataPoint.label || 'Cluster';
                },
                label: (context: TooltipItem<'bubble'> | TooltipItem<'scatter'>) => {
                  const dataPoint = context.raw as BubbleScatterDataPoint;
                  const lines = [
                    `Coherence: ${((dataPoint.x as number) * 100).toFixed(1)}%`,
                    `Size: ${dataPoint.y} items`
                  ];

                  if (chartType === 'bubble' && 'r' in dataPoint) {
                    lines.push(`Radius: ${dataPoint.r}`);
                  }

                  return lines;
                },
                afterBody: (context: TooltipItem<'bubble'>[] | TooltipItem<'scatter'>[]) => {
                  const dataPoint = context[0].raw as BubbleScatterDataPoint;
                  const lines = [`Category: ${dataPoint.category}`];

                  if (dataPoint.characteristics) {
                    lines.push(`Characteristics: ${dataPoint.characteristics.substring(0, 50)}...`);
                  }

                  return lines;
                }
              }
            }
          },
          scales: {
            x: {
              type: 'linear',
              position: 'bottom',
              min: 0,
              max: 1,
              grid: {
                color: colors.grid,
              },
              ticks: {
                callback: (tickValue: number | string) => `${(Number(tickValue) * 100).toFixed(0)}%`,
                font: {
                  family: 'Inter',
                  size: 11
                },
                color: colors.textMuted
              },
              title: {
                display: true,
                text: 'Coherence Score',
                color: colors.textMuted
              }
            },
            y: {
              beginAtZero: true,
              grid: {
                color: colors.grid,
              },
              ticks: {
                font: {
                  family: 'Inter',
                  size: 11
                },
                color: colors.textMuted
              },
              title: {
                display: true,
                text: 'Cluster Size',
                color: colors.textMuted
              }
            }
          },
          interaction: {
            intersect: false,
            mode: 'nearest'
          },
          animation: {
            duration: 1500,
            easing: 'easeOutQuart'
          }
        }
      };
      chart = new Chart(ctx, chartConfig as ConstructorParameters<typeof Chart>[1]) as Chart;
    }
  }

  function updateChart() {
    if (!chart) return;

    const currentData = chartData;

    if (chartType === 'bar') {
      chart.data.labels = currentData.map((d) => ('x' in d ? String(d.x) : ''));
      chart.data.datasets[0].data = currentData.map((d) => ('y' in d ? d.y : 0));
    } else {
      if (colorByCategory && categoryDatasets) {
        chart.data.datasets = categoryDatasets!;
      } else {
        // Scatter/bubble datasets need the full data objects for tooltip access via context.raw
        (chart.data.datasets[0] as { data: typeof currentData }).data = currentData;
      }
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
      <p class="text-sm text-muted-foreground">Semantic clustering visualization</p>
    </div>

    <!-- Chart Controls -->
    <div class="flex items-center space-x-4">
      <!-- Chart Type Selector -->
      <div class="flex bg-muted rounded-lg p-1">
        <button type="button"
          onclick={() => chartType = 'bubble'}
          class="px-3 py-1 text-sm font-medium rounded-md transition-all duration-200"
          class:bg-card={chartType === 'bubble'}
          class:shadow-sm={chartType === 'bubble'}
          class:text-primary={chartType === 'bubble'}
          class:text-muted-foreground={chartType !== 'bubble'}
        >
          Bubble
        </button>
        <button type="button"
          onclick={() => chartType = 'scatter'}
          class="px-3 py-1 text-sm font-medium rounded-md transition-all duration-200"
          class:bg-card={chartType === 'scatter'}
          class:shadow-sm={chartType === 'scatter'}
          class:text-primary={chartType === 'scatter'}
          class:text-muted-foreground={chartType !== 'scatter'}
        >
          Scatter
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

      <!-- Color by Category Toggle -->
      {#if chartType !== 'bar'}
        <label class="flex items-center space-x-2 text-sm text-muted-foreground">
          <input
            type="checkbox"
            bind:checked={colorByCategory}
            class="w-4 h-4 text-primary bg-card border-border rounded focus:ring-primary"
          >
          <span>Color by Category</span>
        </label>
      {/if}
    </div>
  </div>

  <!-- Chart Container -->
  <div class="relative" style="height: {height}px;">
    {#if chartData.length > 0}
      <canvas bind:this={canvas}></canvas>
    {:else}
      <div class="flex items-center justify-center h-full bg-muted rounded-lg">
        <div class="text-center text-muted-foreground">
          <div class="text-4xl mb-4">&#x1F517;</div>
          <div class="text-lg font-medium">No cluster data available</div>
          <div class="text-sm mt-1">Semantic clusters will appear here</div>
        </div>
      </div>
    {/if}
  </div>

  <!-- Chart Statistics -->
  {#if chartData.length > 0}
    {@const totalClusters = chartData.length}
    {@const avgCoherence = chartType === 'bar'
      ? chartData.reduce((sum, point) => sum + ('coherence' in point ? (point as BarDataPoint).coherence : 0), 0) / chartData.length * 100
      : chartData.reduce((sum, point) => sum + ('x' in point ? Number(point.x) : 0), 0) / chartData.length * 100}
    {@const avgSize = chartData.reduce((sum, point) => sum + ('y' in point ? point.y : 0), 0) / chartData.length}
    {@const categories = [...new Set(chartData.map((point) => ('category' in point ? point.category : 'General')))].length}

    <div class="grid grid-cols-4 gap-4 mt-6 pt-6 border-t border-border">
      <div class="text-center">
        <div class="text-2xl font-bold text-purple-600 dark:text-purple-400">
          {totalClusters}
        </div>
        <div class="text-sm text-muted-foreground">Total Clusters</div>
      </div>
      <div class="text-center">
        <div class="text-2xl font-bold text-indigo-600 dark:text-indigo-400">
          {avgCoherence.toFixed(1)}%
        </div>
        <div class="text-sm text-muted-foreground">Avg Coherence</div>
      </div>
      <div class="text-center">
        <div class="text-2xl font-bold text-green-600 dark:text-green-400">
          {Math.round(avgSize)}
        </div>
        <div class="text-sm text-muted-foreground">Avg Size</div>
      </div>
      <div class="text-center">
        <div class="text-2xl font-bold text-orange-600 dark:text-orange-400">
          {categories}
        </div>
        <div class="text-sm text-muted-foreground">Categories</div>
      </div>
    </div>
  {/if}
</div>