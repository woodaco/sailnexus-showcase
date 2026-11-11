<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { formatPriceCompact } from '$lib/utils/boat';
  import {
    Chart,
    CategoryScale,
    LinearScale,
    BarElement,
    BarController,
    LineElement,
    LineController,
    PointElement,
    Title,
    Tooltip,
    Legend,
    Filler
  } from 'chart.js';
  import { onMount, onDestroy } from 'svelte';
  import { apiService } from '$lib/services/apiService';
  import { getDatasetColor, getChartThemeColors, getChartPalette, setupThemeWatcher } from '$lib/utils/chartColors';

  interface Props {
    dataType?: 'processed' | 'loaded' | 'updated';
  }

  let { dataType = 'processed' }: Props = $props();

  let canvas = $state<HTMLCanvasElement>();
  let chart: Chart<'bar' | 'line', number[], string> | null = null;
  let loading = $state(true);
  let error = $state<string | null>(null);
  let isDark = $state(false);
  let cleanupThemeWatch: (() => void) | undefined;

  interface ListingStats {
    totalListings: number;
    activeListings: number;
    newToday: number;
    newThisWeek: number;
    avgPrice: number;
    priceRange: { min: number; max: number };
    bySource: { source: string; count: number; avgPrice: number; color: string }[];
    byMake: { make: string; count: number; avgPrice: number }[];
    priceDistribution: { range: string; count: number }[];
    recentTrend: { date: string; count: number; avgPrice: number }[];
  }

  let stats = $state<ListingStats>({
    totalListings: 0,
    activeListings: 0,
    newToday: 0,
    newThisWeek: 0,
    avgPrice: 0,
    priceRange: { min: 0, max: 0 },
    bySource: [],
    byMake: [],
    priceDistribution: [],
    recentTrend: []
  });

  Chart.register(
    CategoryScale,
    LinearScale,
    BarElement,
    BarController,
    LineElement,
    LineController,
    PointElement,
    Title,
    Tooltip,
    Legend,
    Filler
  );

  function getSourceColors(): string[] {
    const palette = getChartPalette(isDark);
    return palette.map(c => c.border);
  }

  async function loadListingStats() {
    loading = true;
    error = null;

    try {
      // Get database stats from admin endpoint - use the status endpoint which has accurate counts
      let dbStats: Record<string, unknown> | null = null;
      try {
        const statsResponse = await apiService.get('/api/admin/database/status');
        if (statsResponse?.success && statsResponse.data) {
          dbStats = statsResponse.data as Record<string, unknown>;
        }
      } catch (err) {
        logger.warn('Database status endpoint unavailable', { error: String(err) });
      }

      // Get recent listings for trend analysis
      interface ListingRecord { [key: string]: unknown; }
      let listings: ListingRecord[] = [];
      try {
        const result = await apiService.getPaged<ListingRecord>(
          '/api/listings',
          { PageSize: 500, SortBy: 'lastUpdatedDate', SortDirection: 'desc' }
        );
        listings = result.items ?? [];
      } catch (err) {
        logger.warn('Listings endpoint unavailable', { error: String(err) });
      }

      // Process listing data
      const now = new Date();
      const todayStart = new Date(now.getFullYear(), now.getMonth(), now.getDate());
      const weekStart = new Date(todayStart);
      weekStart.setDate(weekStart.getDate() - 7);

      // Count by source
      const sourceMap = new Map<string, { count: number; totalPrice: number }>();
      // Count by make
      const makeMap = new Map<string, { count: number; totalPrice: number }>();
      // Price distribution
      const priceRanges = [
        { label: '$0-25K', min: 0, max: 25000, count: 0 },
        { label: '$25-50K', min: 25000, max: 50000, count: 0 },
        { label: '$50-100K', min: 50000, max: 100000, count: 0 },
        { label: '$100-250K', min: 100000, max: 250000, count: 0 },
        { label: '$250K+', min: 250000, max: Infinity, count: 0 }
      ];
      // Daily trend (last 7 days)
      const trendMap = new Map<string, { count: number; totalPrice: number }>();

      // Initialize trend map for last 7 days
      for (let i = 6; i >= 0; i--) {
        const date = new Date(todayStart);
        date.setDate(date.getDate() - i);
        const dateKey = date.toISOString().slice(0, 10);
        trendMap.set(dateKey, { count: 0, totalPrice: 0 });
      }

      let totalPrice = 0;
      let priceCount = 0;
      let minPrice = Infinity;
      let maxPrice = 0;
      let newToday = 0;
      let newThisWeek = 0;

      const sourceColors = getSourceColors();

      for (const listing of listings) {
        const price = (listing['price'] || listing['Price'] || 0) as number;
        const source = (listing['source'] || listing['Source'] || 'Unknown') as string;
        const make = (listing['make'] || listing['Make'] || 'Unknown') as string;
        const firstSeen = new Date((listing['firstSeenDate'] || listing['FirstSeenDate'] || listing['createdAt'] || listing['CreatedAt'] || '') as string | number);

        // Source aggregation
        if (!sourceMap.has(source)) {
          sourceMap.set(source, { count: 0, totalPrice: 0 });
        }
        const sourceData = sourceMap.get(source)!;
        sourceData.count++;
        if (price > 0) sourceData.totalPrice += price;

        // Make aggregation
        if (make && make !== 'Unknown') {
          if (!makeMap.has(make)) {
            makeMap.set(make, { count: 0, totalPrice: 0 });
          }
          const makeData = makeMap.get(make)!;
          makeData.count++;
          if (price > 0) makeData.totalPrice += price;
        }

        // Price tracking
        if (price > 0) {
          totalPrice += price;
          priceCount++;
          if (price < minPrice) minPrice = price;
          if (price > maxPrice) maxPrice = price;

          // Price distribution
          for (const range of priceRanges) {
            if (price >= range.min && price < range.max) {
              range.count++;
              break;
            }
          }
        }

        // New listings tracking
        if (!isNaN(firstSeen.getTime())) {
          if (firstSeen >= todayStart) {
            newToday++;
          }
          if (firstSeen >= weekStart) {
            newThisWeek++;

            // Add to trend
            const dateKey = firstSeen.toISOString().slice(0, 10);
            if (trendMap.has(dateKey)) {
              const trendData = trendMap.get(dateKey)!;
              trendData.count++;
              if (price > 0) trendData.totalPrice += price;
            }
          }
        }
      }

      // Build stats object
      const bySource = Array.from(sourceMap.entries())
        .map(([source, data], idx) => ({
          source,
          count: data.count,
          avgPrice: data.count > 0 ? Math.round(data.totalPrice / data.count) : 0,
          color: sourceColors[idx % sourceColors.length]
        }))
        .sort((a, b) => b.count - a.count)
        .slice(0, 8);

      const byMake = Array.from(makeMap.entries())
        .map(([make, data]) => ({
          make,
          count: data.count,
          avgPrice: data.count > 0 ? Math.round(data.totalPrice / data.count) : 0
        }))
        .sort((a, b) => b.count - a.count)
        .slice(0, 10);

      const recentTrend = Array.from(trendMap.entries())
        .map(([date, data]) => ({
          date: new Date(date).toLocaleDateString('en-US', { month: 'short', day: 'numeric' }),
          count: data.count,
          avgPrice: data.count > 0 ? Math.round(data.totalPrice / data.count) : 0
        }));

      // Use API stats if available, otherwise use calculated
      // Note: backend returns 'listingsToday' not 'listingsAddedToday'
      stats = {
        totalListings: (dbStats?.['totalListings'] as number) || listings.length,
        activeListings: (dbStats?.['activeListings'] as number) || listings.filter(l => l['isActive'] !== false).length,
        newToday: (dbStats?.['listingsToday'] as number) ?? newToday,
        newThisWeek: newThisWeek > 0 ? newThisWeek : ((dbStats?.['listingsToday'] as number) || 0),
        avgPrice: (dbStats?.['avgPrice'] as number) || (priceCount > 0 ? Math.round(totalPrice / priceCount) : 0),
        priceRange: {
          min: minPrice === Infinity ? 0 : minPrice,
          max: maxPrice
        },
        bySource,
        byMake,
        priceDistribution: priceRanges.map(r => ({ range: r.label, count: r.count })),
        recentTrend
      };

      loading = false;
      setTimeout(createChart, 100);
    } catch (err) {
      logger.error('Error loading listing stats:', err);
      error = err instanceof Error ? err.message : 'Failed to load cargo data';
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
    const sourceColors = getSourceColors();
    const cyanColor = getDatasetColor(isDark, 6);     // Cyan
    const emeraldColor = getDatasetColor(isDark, 1);   // Emerald

    let chartData: { labels: string[]; data: number[]; colors: string[] };

    switch (dataType) {
      case 'processed':
        // Show by source
        chartData = {
          labels: stats.bySource.map(s => s.source),
          data: stats.bySource.map(s => s.count),
          colors: stats.bySource.map(s => s.color)
        };
        break;
      case 'loaded':
        // Show price distribution
        chartData = {
          labels: stats.priceDistribution.map(p => p.range),
          data: stats.priceDistribution.map(p => p.count),
          colors: sourceColors.slice(0, 5)
        };
        break;
      case 'updated':
        // Show recent trend
        chartData = {
          labels: stats.recentTrend.map(t => t.date),
          data: stats.recentTrend.map(t => t.count),
          colors: stats.recentTrend.map(() => cyanColor.border)
        };
        break;
      default:
        chartData = { labels: [], data: [], colors: [] };
    }

    if (chartData.labels.length === 0) {
      chartData = { labels: ['No Data'], data: [0], colors: [isDark ? 'rgb(100, 100, 100)' : 'rgb(156, 163, 175)'] };
    }

    chart = new Chart(ctx, {
      type: dataType === 'updated' ? 'line' : 'bar',
      data: {
        labels: chartData.labels,
        datasets: [
          {
            label: dataType === 'processed' ? 'Listings by Source' :
                   dataType === 'loaded' ? 'Price Distribution' : 'Daily Additions',
            data: chartData.data,
            backgroundColor: dataType === 'updated'
              ? cyanColor.bgSubtle
              : chartData.colors.map(c => c.replace('rgb', 'rgba').replace(')', ', 0.7)')),
            borderColor: dataType === 'updated' ? cyanColor.border : chartData.colors,
            borderWidth: dataType === 'updated' ? 3 : 2,
            borderRadius: dataType === 'updated' ? 0 : 6,
            fill: dataType === 'updated',
            tension: 0.4,
            pointRadius: dataType === 'updated' ? 5 : 0,
            pointBackgroundColor: cyanColor.border,
            pointBorderColor: theme.pointBorder,
            pointBorderWidth: 2
          }
        ]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        indexAxis: dataType === 'processed' ? 'y' : 'x',
        plugins: {
          legend: { display: false },
          tooltip: {
            backgroundColor: theme.tooltipBg,
            titleColor: theme.tooltipText,
            bodyColor: theme.tooltipText,
            borderColor: emeraldColor.border,
            borderWidth: 1,
            cornerRadius: 8,
            padding: 12,
            callbacks: {
              label: (context) => {
                const value = context.parsed.y ?? context.parsed.x ?? 0;
                if (dataType === 'processed') {
                  const sourceData = stats.bySource[context.dataIndex];
                  return [
                    `Count: ${value.toLocaleString()}`,
                    `Avg Price: $${sourceData?.avgPrice?.toLocaleString() || 0}`
                  ];
                }
                return `Count: ${value.toLocaleString()}`;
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
              callback: dataType === 'processed'
                ? (value) => {
                    const num = Number(value);
                    if (num >= 1000) return `${(num / 1000).toFixed(0)}K`;
                    return num.toString();
                  }
                : undefined
            }
          },
          y: {
            grid: { color: dataType === 'processed' ? 'transparent' : theme.grid },
            ticks: {
              color: theme.textSecondary,
              font: { size: 10 },
              callback: function(value) {
                if (dataType === 'processed') {
                  const label = this.getLabelForValue(value as number);
                  return label.length > 15 ? label.substring(0, 12) + '...' : label;
                }
                return value;
              }
            },
            beginAtZero: true
          }
        }
      }
    });
  }

  const formatCurrency = (value: number) => formatPriceCompact(value);

  onMount(() => {
    const result = setupThemeWatcher((dark) => {
      isDark = dark;
      if (chart) createChart();
    });
    isDark = result.isDark;
    cleanupThemeWatch = result.cleanup;

    loadListingStats();
  });

  onDestroy(() => {
    cleanupThemeWatch?.();
    if (chart) chart.destroy();
  });

  $effect(() => {
    if (dataType && !loading && stats.totalListings > 0) {
      createChart();
    }
  });
</script>

<div class="relative w-full h-full flex flex-col">
  {#if loading}
    <div class="flex items-center justify-center h-full bg-muted/30 rounded-lg border border-emerald-500/20">
      <div class="text-center">
        <div class="animate-spin rounded-full h-8 w-8 border-b-2 border-emerald-500 dark:border-emerald-400 mx-auto mb-2"></div>
        <p class="text-muted-foreground text-sm">Analyzing cargo data...</p>
      </div>
    </div>
  {:else if error}
    <div class="flex items-center justify-center h-full bg-muted/30 rounded-lg border border-red-400/20">
      <div class="text-center text-red-500 dark:text-red-400">
        <svg class="w-8 h-8 mx-auto mb-2" fill="none" stroke="currentColor" viewBox="0 0 24 24">
          <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-3L13.732 4c-.77-1.333-2.694-1.333-3.464 0L3.34 16c-.77 1.333.192 3 1.732 3z" />
        </svg>
        <p class="text-sm">{error}</p>
        <button type="button" onclick={() => loadListingStats()} class="mt-2 text-xs text-primary hover:text-primary/80 underline">Retry</button>
      </div>
    </div>
  {:else}
    <!-- Summary Stats Bar -->
    <div class="grid grid-cols-4 gap-2 mb-3 text-xs">
      <div class="bg-sky-500/10 border border-sky-500/20 rounded px-2 py-1.5 text-center">
        <div class="text-sky-600 dark:text-sky-300 font-bold">{stats.totalListings.toLocaleString()}</div>
        <div class="text-sky-600/60 dark:text-sky-300/60">Total</div>
      </div>
      <div class="bg-emerald-500/10 border border-emerald-500/20 rounded px-2 py-1.5 text-center">
        <div class="text-emerald-600 dark:text-emerald-300 font-bold">+{stats.newToday}</div>
        <div class="text-emerald-600/60 dark:text-emerald-300/60">Today</div>
      </div>
      <div class="bg-purple-500/10 border border-purple-500/20 rounded px-2 py-1.5 text-center">
        <div class="text-purple-600 dark:text-purple-300 font-bold">+{stats.newThisWeek}</div>
        <div class="text-purple-600/60 dark:text-purple-300/60">This Week</div>
      </div>
      <div class="bg-amber-500/10 border border-amber-500/20 rounded px-2 py-1.5 text-center">
        <div class="text-amber-600 dark:text-amber-300 font-bold">{formatCurrency(stats.avgPrice)}</div>
        <div class="text-amber-600/60 dark:text-amber-300/60">Avg Price</div>
      </div>
    </div>

    <!-- Chart -->
    <div class="flex-1 min-h-0">
      <canvas bind:this={canvas}></canvas>
    </div>

    <!-- Bottom Info -->
    <div class="grid grid-cols-2 gap-2 mt-3 text-xs">
      <div class="flex items-center justify-center gap-1 text-muted-foreground">
        <span class="w-2 h-2 bg-sky-500 dark:bg-sky-400 rounded-full"></span>
        <span>Range: {formatCurrency(stats.priceRange.min)} - {formatCurrency(stats.priceRange.max)}</span>
      </div>
      <div class="flex items-center justify-center gap-1 text-muted-foreground">
        <span class="w-2 h-2 bg-emerald-500 dark:bg-emerald-400 rounded-full"></span>
        <span>Sources: {stats.bySource.length} | Makes: {stats.byMake.length}</span>
      </div>
    </div>

    <!-- Top Makes Mini List -->
    {#if stats.byMake.length > 0 && dataType === 'processed'}
      <div class="mt-2 pt-2 border-t border-border">
        <div class="text-xs text-muted-foreground mb-1">Top Makes:</div>
        <div class="flex flex-wrap gap-1">
          {#each stats.byMake.slice(0, 5) as make}
            <span class="px-2 py-0.5 bg-emerald-500/10 border border-emerald-500/20 rounded text-emerald-700 dark:text-emerald-300 text-xs">
              {make.make} ({make.count})
            </span>
          {/each}
        </div>
      </div>
    {/if}
  {/if}
</div>
