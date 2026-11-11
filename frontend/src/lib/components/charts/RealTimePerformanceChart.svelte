<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import {
    Chart,
    CategoryScale,
    LinearScale,
    PointElement,
    LineElement,
    LineController,
    Title,
    Tooltip,
    Legend,
    TimeScale,
    Filler
  } from 'chart.js';
  import type { TooltipItem } from 'chart.js';
  import 'chartjs-adapter-date-fns';
  import { onDestroy, onMount } from 'svelte';
  import { animations } from '../../utils/animations';
  import { apiService, extractResponseData } from '$lib/services/apiService';
  import { scraperStore } from '$lib/stores/scraperStore.svelte';
  import { signalrService } from '$lib/services/signalrService.svelte';
  import { getChartThemeColors, getDatasetColor, setupThemeWatcher } from '$lib/utils/chartColors';

  interface ScrapingMetricsDto {
    activeScrapers: number;
    totalRunsToday: number;
    totalItemsScraped: number;
    successRate: number;
    averageRunTime: number;
    recentErrors: Array<{
      scraperName: string;
      errorMessage: string;
      timestamp: string;
    }>;
  }

  interface Props {
    title?: string;
    height?: number;
    maxDataPoints?: number;
    updateInterval?: number;
    showLiveIndicator?: boolean;
    metrics?: string[];
  }

  let {
    title = 'Real-time System Performance',
    height = 400,
    maxDataPoints = 50,
    updateInterval = 5000, // 5 second update interval for real API calls
    showLiveIndicator = true,
    metrics = ['processingTime', 'errorCount', 'successRate']
  }: Props = $props();

  let canvas = $state<HTMLCanvasElement>();
  let chart: Chart;
  let containerElement: HTMLElement;
  let updateTimer: ReturnType<typeof setInterval>;
  let isLive = $state(false);
  let loading = $state(false);
  let error = $state<string | null>(null);
  let isDark = $state(false);
  let cleanupThemeWatch: (() => void) | undefined;
  let viewportWidth = $state(typeof window !== 'undefined' ? window.innerWidth : 1024);
  let isMobile = $derived(viewportWidth < 640);

  // Real-time data storage
  let performanceData = $state<Array<{
    timestamp: Date;
    processingTime: number;
    errorCount: number;
    successRate: number;
    activeScrapers: number;
    itemsScraped: number;
  }>>([]);

  // Store previous metrics for computing deltas
  let lastMetrics = $state<ScrapingMetricsDto | null>(null);

  Chart.register(
    CategoryScale,
    LinearScale,
    PointElement,
    LineElement,
    LineController,
    Title,
    Tooltip,
    Legend,
    TimeScale,
    Filler
  );

  async function fetchRealMetrics(): Promise<{
    timestamp: Date;
    processingTime: number;
    errorCount: number;
    successRate: number;
    activeScrapers: number;
    itemsScraped: number;
  } | null> {
    try {
      const response = await apiService.get('/api/admin/analytics/scrapers/metrics', {
        headers: apiService.getAuthHeaders()
      });

      if (response.success && response.data) {
        const metricsData = response.data as ScrapingMetricsDto;

        const now = new Date();

        const processingTimeMs = (metricsData.averageRunTime || 0) * 60 * 1000;
        const successRate = metricsData.successRate || 1.0;
        const errorCount = metricsData.recentErrors?.length || 0;
        const activeScrapers = metricsData.activeScrapers || 0;
        const itemsScraped = metricsData.totalItemsScraped || 0;

        lastMetrics = metricsData;

        return {
          timestamp: now,
          processingTime: processingTimeMs,
          errorCount,
          successRate,
          activeScrapers,
          itemsScraped
        };
      }

      return null;
    } catch (err) {
      logger.error('Error fetching real metrics:', err);
      error = err instanceof Error ? err.message : 'Failed to fetch metrics';
      return null;
    }
  }

  async function addDataPoint() {
    loading = true;
    error = null;

    const newPoint = await fetchRealMetrics();

    if (newPoint) {
      performanceData = [...performanceData, newPoint].slice(-maxDataPoints);

      if (chart) {
        updateChart();
      }
    }

    loading = false;
  }

  function toggleLive() {
    isLive = !isLive;

    if (isLive) {
      updateTimer = setInterval(addDataPoint, updateInterval);
    } else {
      if (updateTimer) {
        clearInterval(updateTimer);
      }
    }
  }

  // Chart dataset configurations
  interface PerfDataPoint {
    timestamp: Date | string;
    processingTime: number;
    errorCount: number;
    successRate: number;
    activeScrapers: number;
    itemsScraped: number;
  }

  function getDatasetConfigs() {
    const indigo = getDatasetColor(isDark, 2);   // processingTime
    const red = getDatasetColor(isDark, 4);       // errorCount
    const amber = getDatasetColor(isDark, 3);     // successRate
    const violet = getDatasetColor(isDark, 5);    // activeScrapers
    const emerald = getDatasetColor(isDark, 1);   // itemsScraped

    return {
      processingTime: {
        label: 'Processing Time (ms)',
        borderColor: indigo.border,
        backgroundColor: indigo.bgSubtle,
        yAxisID: 'y',
        getValue: (point: PerfDataPoint) => point.processingTime
      },
      errorCount: {
        label: 'Error Count',
        borderColor: red.border,
        backgroundColor: red.bgSubtle,
        yAxisID: 'y2',
        getValue: (point: PerfDataPoint) => point.errorCount
      },
      successRate: {
        label: 'Success Rate (%)',
        borderColor: amber.border,
        backgroundColor: amber.bgSubtle,
        yAxisID: 'y1',
        getValue: (point: PerfDataPoint) => point.successRate * 100
      },
      activeScrapers: {
        label: 'Active Scrapers',
        borderColor: violet.border,
        backgroundColor: violet.bgSubtle,
        yAxisID: 'y2',
        getValue: (point: PerfDataPoint) => point.activeScrapers
      },
      itemsScraped: {
        label: 'Items Scraped',
        borderColor: emerald.border,
        backgroundColor: emerald.bgSubtle,
        yAxisID: 'y2',
        getValue: (point: PerfDataPoint) => point.itemsScraped
      }
    };
  }

  function createChart() {
    if (!canvas || performanceData.length === 0) return;

    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    const colors = getChartThemeColors(isDark);
    const datasetConfigs = getDatasetConfigs();

    const datasets = metrics.map(metric => {
      const config = datasetConfigs[metric as keyof typeof datasetConfigs];
      if (!config) return null;

      return {
        label: config.label,
        data: performanceData.map(point => ({
          x: point.timestamp instanceof Date ? point.timestamp.getTime() : new Date(point.timestamp).getTime(),
          y: config.getValue(point)
        })),
        borderColor: config.borderColor,
        backgroundColor: config.backgroundColor,
        borderWidth: 2,
        fill: true,
        tension: 0.4,
        pointRadius: 0,
        pointHoverRadius: 6,
        yAxisID: config.yAxisID
      };
    }).filter((ds): ds is NonNullable<typeof ds> => ds !== null);

    chart = new Chart(ctx, {
      type: 'line',
      data: {
        datasets
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        animation: {
          duration: isLive ? 0 : 1000 // No animation during live updates
        },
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
              padding: isMobile ? 10 : 15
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
                return date.toLocaleTimeString('en-US', {
                  hour12: false,
                  hour: '2-digit',
                  minute: '2-digit',
                  second: '2-digit'
                });
              },
              label: (context: TooltipItem<'line'>) => {
                const value = context.parsed.y ?? 0;
                const label = context.dataset.label || '';

                if (label.includes('ms')) {
                  return `${label}: ${Math.round(value)}ms`;
                } else if (label.includes('%')) {
                  return `${label}: ${value.toFixed(1)}%`;
                } else {
                  return `${label}: ${Math.round(value)}`;
                }
              }
            }
          }
        },
        scales: {
          x: {
            type: 'time',
            time: {
              displayFormats: {
                second: 'HH:mm:ss',
                minute: 'HH:mm',
                hour: 'HH:mm'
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
              color: colors.textMuted,
              maxTicksLimit: 8
            }
          },
          y: {
            type: 'linear',
            display: metrics.includes('processingTime'),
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
              display: metrics.includes('processingTime'),
              text: 'Processing Time (ms)',
              color: colors.textMuted
            }
          },
          y1: {
            type: 'linear',
            display: metrics.includes('successRate'),
            position: 'right',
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
              display: metrics.includes('successRate'),
              text: 'Percentage (%)',
              color: colors.textMuted
            }
          },
          y2: {
            type: 'linear',
            display: metrics.some(m => ['activeScrapers', 'itemsScraped', 'errorCount'].includes(m)),
            position: 'right',
            beginAtZero: true,
            grid: {
              drawOnChartArea: false,
            },
            ticks: {
              font: {
                family: 'Inter',
                size: 11
              },
              color: colors.textMuted
            },
            title: {
              display: metrics.some(m => ['activeScrapers', 'itemsScraped', 'errorCount'].includes(m)),
              text: 'Count',
              color: colors.textMuted
            }
          }
        },
        interaction: {
          intersect: false,
          mode: 'index'
        }
      }
    });
  }

  function updateChart() {
    if (!chart) return;

    const datasetConfigs = getDatasetConfigs();

    chart.data.datasets.forEach((dataset, index) => {
      const metric = metrics[index];
      const config = datasetConfigs[metric as keyof typeof datasetConfigs];
      if (config) {
        dataset.data = performanceData.map(point => ({
          x: point.timestamp instanceof Date ? point.timestamp.getTime() : new Date(point.timestamp).getTime(),
          y: config.getValue(point)
        }));
      }
    });

    chart.update('none'); // No animation for real-time updates
  }

  function handleResize() {
    const w = window.innerWidth;
    const wasMobile = isMobile;
    viewportWidth = w;
    if (chart && wasMobile !== (w < 640)) {
      chart.destroy();
      setTimeout(createChart, 0);
    }
  }

  onMount(async () => {
    const result = setupThemeWatcher((dark) => {
      isDark = dark;
      if (chart) {
        chart.destroy();
        setTimeout(createChart, 100);
      }
    });
    isDark = result.isDark;
    cleanupThemeWatch = result.cleanup;
    viewportWidth = window.innerWidth;
    window.addEventListener('resize', handleResize, { passive: true });

    // Initialize with real data from backend
    loading = true;

    const initialPoint = await fetchRealMetrics();
    if (initialPoint) {
      performanceData = [initialPoint];
    }

    // Set up SignalR for real-time updates if available
    if (signalrService.scraperConnection) {
      signalrService.scraperConnection.on('ScraperMetricsUpdate', (metrics: { averageRunTime?: number; recentErrors?: unknown[]; successRate?: number; activeScrapers?: number; totalItemsScraped?: number }) => {
        const newPoint = {
          timestamp: new Date(),
          processingTime: (metrics.averageRunTime || 0) * 60 * 1000,
          errorCount: metrics.recentErrors?.length || 0,
          successRate: metrics.successRate || 1.0,
          activeScrapers: metrics.activeScrapers || 0,
          itemsScraped: metrics.totalItemsScraped || 0
        };

        performanceData = [...performanceData, newPoint].slice(-maxDataPoints);

        if (chart) {
          updateChart();
        }
      });
    }

    loading = false;

    if (containerElement) {
      animations.scrollReveal(containerElement, {
        animation: 'slideUp'
      });
    }

    setTimeout(createChart, 100);
  });

  onDestroy(() => {
    cleanupThemeWatch?.();
    if (typeof window !== 'undefined') {
      window.removeEventListener('resize', handleResize);
    }
    if (updateTimer) {
      clearInterval(updateTimer);
    }
    if (chart) {
      chart.destroy();
    }
  });

  $effect(() => {
    if (chart && metrics) {
      // Recreate chart when metrics change
      chart.destroy();
      setTimeout(createChart, 100);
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
    <div class="flex items-center space-x-3">
      <h3 class="text-lg font-semibold text-foreground">{title}</h3>
      {#if showLiveIndicator}
        <div class="flex items-center space-x-2">
          <div
            class="w-3 h-3 rounded-full transition-all duration-300"
            class:bg-green-500={isLive}
            class:bg-gray-400={!isLive}
            class:dark:bg-gray-600={!isLive}
            class:animate-pulse={isLive}
          ></div>
          <span class="text-sm text-muted-foreground">
            {isLive ? 'LIVE' : 'PAUSED'}
          </span>
        </div>
      {/if}
    </div>

    <!-- Controls -->
    <div class="flex items-center space-x-4">
      <!-- Live Toggle -->
      <button type="button"
        onclick={toggleLive}
        class="flex items-center space-x-2 px-4 py-2 text-sm font-medium rounded-lg border transition-all duration-200 {isLive ? 'bg-green-50 dark:bg-green-900/30 border-green-200 dark:border-green-700 text-green-700 dark:text-green-400 hover:bg-green-100 dark:hover:bg-green-900/50' : 'bg-muted border-border text-muted-foreground hover:bg-accent'}"
      >
        <div class="w-2 h-2 rounded-full" class:bg-green-500={isLive} class:bg-gray-400={!isLive} class:dark:bg-gray-600={!isLive}></div>
        <span>{isLive ? 'Stop Live' : 'Start Live'}</span>
      </button>

      <!-- Clear Data -->
      <button type="button"
        onclick={() => { performanceData = []; }}
        class="px-3 py-2 text-sm font-medium text-muted-foreground border border-border rounded-lg hover:bg-accent transition-all duration-200"
      >
        Clear
      </button>
    </div>
  </div>

  <!-- Chart Container -->
  <div class="relative" style="height: {height}px;">
    {#if performanceData.length > 0}
      <canvas bind:this={canvas}></canvas>
    {:else}
      <div class="flex items-center justify-center h-full bg-muted rounded-lg">
        <div class="text-center text-muted-foreground">
          <div class="text-4xl mb-4">📈</div>
          <div class="text-lg font-medium">No performance data</div>
          <div class="text-sm mt-1">Start live monitoring to see real-time metrics</div>
        </div>
      </div>
    {/if}
  </div>

  <!-- Real-time Statistics -->
  {#if performanceData.length > 0}
    {@const latestData = performanceData[performanceData.length - 1]}

    <div class="grid grid-cols-2 lg:grid-cols-4 gap-4 mt-6 pt-6 border-t border-border">
      <div class="text-center">
        <div class="text-xl font-bold text-indigo-600 dark:text-indigo-400">
          {Math.round(latestData.processingTime)}ms
        </div>
        <div class="text-sm text-muted-foreground">Processing Time</div>
      </div>
      <div class="text-center">
        <div class="text-xl font-bold text-amber-600 dark:text-amber-400">
          {(latestData.successRate * 100).toFixed(1)}%
        </div>
        <div class="text-sm text-muted-foreground">Success Rate</div>
      </div>
      <div class="text-center">
        <div class="text-xl font-bold text-red-600 dark:text-red-400">
          {latestData.errorCount}
        </div>
        <div class="text-sm text-muted-foreground">Error Count</div>
      </div>
      <div class="text-center">
        <div class="text-xl font-bold text-green-600 dark:text-green-400">
          {latestData.itemsScraped.toLocaleString()}
        </div>
        <div class="text-sm text-muted-foreground">Items Scraped</div>
      </div>
    </div>

    <!-- Update Info -->
    <div class="mt-4 text-center text-sm text-muted-foreground">
      {#if isLive}
        <span>Updating every {updateInterval / 1000}s • Showing last {maxDataPoints} data points</span>
      {:else}
        <span>Last updated: {latestData.timestamp.toLocaleTimeString()}</span>
      {/if}
    </div>
  {/if}
</div>
