<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import {
    Chart,
    CategoryScale,
    LinearScale,
    PointElement,
    LineElement,
    LineController,
    BarElement,
    BarController,
    Title,
    Tooltip,
    Legend,
    TimeScale,
    Filler
  } from 'chart.js';
  import 'chartjs-adapter-date-fns';
  import { onMount, onDestroy } from 'svelte';
  import { apiService } from '$lib/services/apiService';
  import { getDatasetColor, getChartThemeColors, setupThemeWatcher } from '$lib/utils/chartColors';

  interface Props {
    timeRange?: '24h' | '7d' | '30d';
  }

  let { timeRange = '7d' }: Props = $props();

  let canvas = $state<HTMLCanvasElement>();
  let chart: Chart<'line', any[], unknown>;
  let loading = $state(true);
  let error = $state<string | null>(null);
  let isDark = $state(false);
  let cleanupThemeWatch: (() => void) | undefined;

  interface ScraperRunSummary {
    id: number;
    scraperConfigurationId: number;
    scraperName: string;
    status: string;
    startTime: string;
    endTime?: string;
    durationMinutes?: number;
    itemsProcessed: number;
    itemsFound: number;
    itemsAdded: number;
    itemsUpdated: number;
    itemsErrored: number;
  }

  interface PerformanceDataPoint {
    date: string;
    displayDate: string;
    successRate: number;
    itemsProcessed: number;
    itemsFound: number;
    activeScrapers: number;
    failedRuns: number;
    completedRuns: number;
    totalRuns: number;
    avgDuration: number;
    newListings: number;
    updatedListings: number;
  }

  // Summary stats
  let summaryStats = $state({
    totalItemsProcessed: 0,
    totalRuns: 0,
    successRate: 0,
    avgItemsPerRun: 0,
    totalNewListings: 0,
    totalUpdatedListings: 0,
    peakDay: '',
    peakItems: 0
  });

  let performanceData = $state<PerformanceDataPoint[]>([]);

  Chart.register(
    CategoryScale,
    LinearScale,
    PointElement,
    LineElement,
    LineController,
    BarElement,
    BarController,
    Title,
    Tooltip,
    Legend,
    TimeScale,
    Filler
  );

  async function loadPerformanceData() {
    loading = true;
    error = null;

    try {
      // Calculate days based on time range
      let days: number;
      let intervalType: 'hour' | 'day';
      let intervalCount: number;

      switch (timeRange) {
        case '24h':
          days = 1;
          intervalCount = 24;
          intervalType = 'hour';
          break;
        case '7d':
          days = 7;
          intervalCount = 7;
          intervalType = 'day';
          break;
        case '30d':
          days = 30;
          intervalCount = 30;
          intervalType = 'day';
          break;
        default:
          days = 7;
          intervalCount = 7;
          intervalType = 'day';
      }

      // Fetch all scraper runs from the new endpoint
      const response = await apiService.get(`/api/admin/analytics/scraper-runs?days=${days}`);
      let allRuns: ScraperRunSummary[] = [];

      if (response?.success && response.data) {
        const data = response.data as { items?: ScraperRunSummary[] };
        allRuns = data.items ?? [];
      }

      // Calculate date range
      const now = new Date();
      const startDate = new Date();

      if (intervalType === 'hour') {
        startDate.setHours(startDate.getHours() - 24);
      } else {
        startDate.setDate(startDate.getDate() - days);
      }

      const dataByDate = new Map<string, PerformanceDataPoint>();

      for (let i = 0; i < intervalCount; i++) {
        const date = new Date(startDate);
        if (intervalType === 'hour') {
          date.setHours(startDate.getHours() + i);
        } else {
          date.setDate(startDate.getDate() + i);
        }

        const dateKey = intervalType === 'hour'
          ? date.toISOString().slice(0, 13)
          : date.toISOString().slice(0, 10);

        const displayDate = intervalType === 'hour'
          ? date.toLocaleTimeString('en-US', { hour: '2-digit', minute: '2-digit' })
          : date.toLocaleDateString('en-US', { month: 'short', day: 'numeric' });

        dataByDate.set(dateKey, {
          date: dateKey,
          displayDate,
          successRate: 100,
          itemsProcessed: 0,
          itemsFound: 0,
          activeScrapers: 0,
          failedRuns: 0,
          completedRuns: 0,
          totalRuns: 0,
          avgDuration: 0,
          newListings: 0,
          updatedListings: 0
        });
      }

      // Process all runs
      let totalDurations: Map<string, number[]> = new Map();

      for (const run of allRuns) {
        const runDate = new Date(run.startTime);
        if (isNaN(runDate.getTime())) continue;

        if (runDate >= startDate && runDate <= now) {
          const dateKey = intervalType === 'hour'
            ? runDate.toISOString().slice(0, 13)
            : runDate.toISOString().slice(0, 10);

          const dataPoint = dataByDate.get(dateKey);
          if (dataPoint) {
            dataPoint.totalRuns++;
            dataPoint.itemsProcessed += run.itemsProcessed || 0;
            dataPoint.itemsFound += run.itemsFound || 0;
            dataPoint.newListings += run.itemsAdded || 0;
            dataPoint.updatedListings += run.itemsUpdated || 0;

            const status = (run.status || '').toLowerCase();
            if (status === 'completed' || status === 'success') {
              dataPoint.completedRuns++;
            } else if (status === 'failed' || status === 'error') {
              dataPoint.failedRuns++;
            }

            // Track durations for averaging
            const duration = run.durationMinutes || 0;
            if (duration > 0) {
              if (!totalDurations.has(dateKey)) {
                totalDurations.set(dateKey, []);
              }
              totalDurations.get(dateKey)!.push(duration);
            }
          }
        }
      }

      // Calculate averages and success rates
      let totalProcessed = 0;
      let totalRuns = 0;
      let totalSuccess = 0;
      let totalNew = 0;
      let totalUpdated = 0;
      let peakDay = '';
      let peakItems = 0;

      for (const [dateKey, dataPoint] of dataByDate) {
        // Calculate success rate for this period
        if (dataPoint.totalRuns > 0) {
          dataPoint.successRate = Math.round((dataPoint.completedRuns / dataPoint.totalRuns) * 100);
        }

        // Calculate average duration
        const durations = totalDurations.get(dateKey);
        if (durations && durations.length > 0) {
          dataPoint.avgDuration = Math.round(durations.reduce((a, b) => a + b, 0) / durations.length);
        }

        // Accumulate totals
        totalProcessed += dataPoint.itemsProcessed;
        totalRuns += dataPoint.totalRuns;
        totalSuccess += dataPoint.completedRuns;
        totalNew += dataPoint.newListings;
        totalUpdated += dataPoint.updatedListings;

        if (dataPoint.itemsProcessed > peakItems) {
          peakItems = dataPoint.itemsProcessed;
          peakDay = dataPoint.displayDate;
        }
      }

      // Update summary stats
      summaryStats = {
        totalItemsProcessed: totalProcessed,
        totalRuns,
        successRate: totalRuns > 0 ? Math.round((totalSuccess / totalRuns) * 100) : 100,
        avgItemsPerRun: totalRuns > 0 ? Math.round(totalProcessed / totalRuns) : 0,
        totalNewListings: totalNew,
        totalUpdatedListings: totalUpdated,
        peakDay: peakDay || 'N/A',
        peakItems
      };

      // Sort and set data
      performanceData = Array.from(dataByDate.values()).sort((a, b) => a.date.localeCompare(b.date));
      loading = false;

      setTimeout(createChart, 100);
    } catch (err) {
      logger.error('Error loading performance data:', err);
      error = err instanceof Error ? err.message : 'Failed to load performance data';
      loading = false;
    }
  }

  function createChart() {
    if (!canvas) return;

    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    if (chart) {
      chart.destroy();
    }

    const theme = getChartThemeColors(isDark);
    const emeraldColor = getDatasetColor(isDark, 1);  // Emerald - Success Rate
    const cyanColor = getDatasetColor(isDark, 6);     // Cyan - Items Processed
    const redColor = getDatasetColor(isDark, 4);       // Red - Failed Runs

    const labels = performanceData.length > 0
      ? performanceData.map(d => d.displayDate)
      : ['No Data'];

    const successData = performanceData.length > 0
      ? performanceData.map(d => d.successRate)
      : [100];

    const processedData = performanceData.length > 0
      ? performanceData.map(d => d.itemsProcessed)
      : [0];

    const failedData = performanceData.length > 0
      ? performanceData.map(d => d.failedRuns)
      : [0];

    chart = new Chart(ctx, {
      type: 'line',
      data: {
        labels,
        datasets: [
          {
            label: 'Success Rate (%)',
            data: successData,
            borderColor: emeraldColor.border,
            backgroundColor: emeraldColor.bgSubtle,
            borderWidth: 3,
            fill: true,
            tension: 0.4,
            yAxisID: 'y',
            pointRadius: 4,
            pointHoverRadius: 6,
            pointBackgroundColor: emeraldColor.border,
            pointBorderColor: theme.pointBorder,
            pointBorderWidth: 2
          },
          {
            label: 'Items Processed',
            data: processedData,
            borderColor: cyanColor.border,
            backgroundColor: cyanColor.bgSubtle,
            borderWidth: 3,
            fill: false,
            tension: 0.4,
            yAxisID: 'y1',
            pointRadius: 4,
            pointHoverRadius: 6,
            pointBackgroundColor: cyanColor.border,
            pointBorderColor: theme.pointBorder,
            pointBorderWidth: 2
          },
          {
            label: 'Failed Runs',
            data: failedData,
            borderColor: redColor.border,
            backgroundColor: redColor.bgSubtle,
            borderWidth: 2,
            fill: false,
            tension: 0.4,
            yAxisID: 'y1',
            pointRadius: 3,
            pointHoverRadius: 5,
            pointBackgroundColor: redColor.border,
            pointBorderColor: theme.pointBorder,
            pointBorderWidth: 1,
            borderDash: [5, 5]
          }
        ]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        interaction: {
          intersect: false,
          mode: 'index'
        },
        plugins: {
          legend: {
            position: 'top',
            labels: {
              color: theme.legendText,
              font: { size: 11 },
              usePointStyle: true,
              pointStyle: 'circle',
              padding: 15
            }
          },
          tooltip: {
            backgroundColor: theme.tooltipBg,
            titleColor: theme.tooltipText,
            bodyColor: theme.tooltipText,
            borderColor: theme.tooltipBorder,
            borderWidth: 1,
            cornerRadius: 8,
            padding: 12,
            callbacks: {
              afterBody: (context) => {
                const idx = context[0].dataIndex;
                if (performanceData[idx]) {
                  const d = performanceData[idx];
                  return [
                    '',
                    `Total Runs: ${d.totalRuns}`,
                    `Completed: ${d.completedRuns}`,
                    `New Listings: ${d.newListings}`,
                    `Updated: ${d.updatedListings}`,
                    `Avg Duration: ${d.avgDuration}m`
                  ];
                }
                return [];
              }
            }
          }
        },
        scales: {
          x: {
            grid: { color: theme.grid },
            ticks: {
              color: theme.textSecondary,
              font: { size: 10 },
              maxRotation: 45,
              minRotation: 0
            }
          },
          y: {
            type: 'linear',
            display: true,
            position: 'left',
            min: 0,
            max: 100,
            grid: { color: theme.grid },
            ticks: {
              callback: (value) => `${value}%`,
              color: emeraldColor.border,
              font: { size: 10 }
            },
            title: {
              display: true,
              text: 'Success Rate',
              color: emeraldColor.border,
              font: { size: 11 }
            }
          },
          y1: {
            type: 'linear',
            display: true,
            position: 'right',
            beginAtZero: true,
            grid: { drawOnChartArea: false },
            ticks: {
              color: cyanColor.border,
              font: { size: 10 }
            },
            title: {
              display: true,
              text: 'Count',
              color: cyanColor.border,
              font: { size: 11 }
            }
          }
        }
      }
    });
  }

  onMount(() => {
    const result = setupThemeWatcher((dark) => {
      isDark = dark;
      if (chart) createChart();
    });
    isDark = result.isDark;
    cleanupThemeWatch = result.cleanup;

    loadPerformanceData();
  });

  onDestroy(() => {
    cleanupThemeWatch?.();
    if (chart) chart.destroy();
  });

  $effect(() => {
    if (timeRange) {
      loadPerformanceData();
    }
  });
</script>

<div class="relative w-full h-full flex flex-col">
  {#if loading}
    <div class="flex items-center justify-center h-full bg-muted/30 rounded-lg border border-primary/20">
      <div class="text-center">
        <div class="animate-spin rounded-full h-8 w-8 border-b-2 border-primary mx-auto mb-2"></div>
        <p class="text-muted-foreground text-sm">Analyzing fleet performance...</p>
      </div>
    </div>
  {:else if error}
    <div class="flex items-center justify-center h-full bg-muted/30 rounded-lg border border-red-400/20 dark:border-red-400/20">
      <div class="text-center text-red-500 dark:text-red-400">
        <svg class="w-8 h-8 mx-auto mb-2" fill="none" stroke="currentColor" viewBox="0 0 24 24">
          <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-3L13.732 4c-.77-1.333-2.694-1.333-3.464 0L3.34 16c-.77 1.333.192 3 1.732 3z" />
        </svg>
        <p class="text-sm">{error}</p>
        <button type="button" onclick={() => loadPerformanceData()} class="mt-2 text-xs text-primary hover:text-primary/80 underline">Retry</button>
      </div>
    </div>
  {:else}
    <!-- Summary Stats Bar -->
    <div class="grid grid-cols-4 gap-2 mb-3 text-xs">
      <div class="bg-emerald-500/10 border border-emerald-500/20 rounded px-2 py-1.5 text-center">
        <div class="text-emerald-600 dark:text-emerald-300 font-bold">{summaryStats.successRate}%</div>
        <div class="text-emerald-600/60 dark:text-emerald-300/60">Success</div>
      </div>
      <div class="bg-sky-500/10 border border-sky-500/20 rounded px-2 py-1.5 text-center">
        <div class="text-sky-600 dark:text-sky-300 font-bold">{summaryStats.totalItemsProcessed.toLocaleString()}</div>
        <div class="text-sky-600/60 dark:text-sky-300/60">Processed</div>
      </div>
      <div class="bg-purple-500/10 border border-purple-500/20 rounded px-2 py-1.5 text-center">
        <div class="text-purple-600 dark:text-purple-300 font-bold">{summaryStats.totalRuns}</div>
        <div class="text-purple-600/60 dark:text-purple-300/60">Total Runs</div>
      </div>
      <div class="bg-amber-500/10 border border-amber-500/20 rounded px-2 py-1.5 text-center">
        <div class="text-amber-600 dark:text-amber-300 font-bold">{summaryStats.avgItemsPerRun}</div>
        <div class="text-amber-600/60 dark:text-amber-300/60">Avg/Run</div>
      </div>
    </div>

    <!-- Chart -->
    <div class="flex-1 min-h-0">
      <canvas bind:this={canvas}></canvas>
    </div>

    <!-- Bottom Stats -->
    <div class="grid grid-cols-3 gap-2 mt-3 text-xs">
      <div class="flex items-center justify-center gap-1 text-muted-foreground">
        <span class="w-2 h-2 bg-emerald-500 dark:bg-emerald-400 rounded-full"></span>
        <span>New: {summaryStats.totalNewListings.toLocaleString()}</span>
      </div>
      <div class="flex items-center justify-center gap-1 text-muted-foreground">
        <span class="w-2 h-2 bg-blue-500 dark:bg-blue-400 rounded-full"></span>
        <span>Updated: {summaryStats.totalUpdatedListings.toLocaleString()}</span>
      </div>
      <div class="flex items-center justify-center gap-1 text-muted-foreground">
        <span class="w-2 h-2 bg-amber-500 dark:bg-amber-400 rounded-full"></span>
        <span>Peak: {summaryStats.peakDay} ({summaryStats.peakItems})</span>
      </div>
    </div>
  {/if}
</div>
