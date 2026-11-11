<script lang="ts">
  import { BarChart3, Package, Calendar, Activity } from '@lucide/svelte';
  import Card from '$lib/components/ui/Card.svelte';
  import { formatPriceCompact } from '$lib/utils/boat';
  import type { MarketInsightsData, MarketTrendsData, InventoryAnalysisData } from './types';

  interface Props {
    marketInsights: MarketInsightsData | null;
    marketTrends: MarketTrendsData | null;
    inventoryAnalysis: InventoryAnalysisData | null;
  }

  const { marketInsights, marketTrends, inventoryAnalysis }: Props = $props();

  const formatPrice = (price: number) => formatPriceCompact(price);
</script>

<div class="space-y-6">
  {#if marketTrends}
    <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
      <!-- Price Distribution -->
      <Card class="hover:shadow-md transition-shadow duration-300">
        <div class="p-6">
          <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Price Distribution</h3>
          <div class="space-y-4">
            <div class="flex justify-between items-center">
              <span class="text-sm text-neutral-600 dark:text-neutral-400">Minimum</span>
              <span class="font-bold text-neutral-900 dark:text-white">
                {formatPrice(marketInsights?.minPrice || 0)}
              </span>
            </div>
            <div class="flex justify-between items-center">
              <span class="text-sm text-neutral-600 dark:text-neutral-400">Average</span>
              <span class="font-bold text-neutral-900 dark:text-white">
                {formatPrice(marketInsights?.avgPrice || 0)}
              </span>
            </div>
            <div class="flex justify-between items-center">
              <span class="text-sm text-neutral-600 dark:text-neutral-400">Median</span>
              <span class="font-bold text-neutral-900 dark:text-white">
                {formatPrice(marketInsights?.medianPrice || 0)}
              </span>
            </div>
            <div class="flex justify-between items-center">
              <span class="text-sm text-neutral-600 dark:text-neutral-400">Maximum</span>
              <span class="font-bold text-neutral-900 dark:text-white">
                {formatPrice(marketInsights?.maxPrice || 0)}
              </span>
            </div>
          </div>
        </div>
      </Card>

      <!-- Top Manufacturers -->
      <Card class="hover:shadow-md transition-shadow duration-300">
        <div class="p-6">
          <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Top Manufacturers</h3>
          <div class="space-y-3">
            {#if marketInsights?.topMakes && marketInsights.topMakes.length > 0}
              {@const maxCount = Math.max(...marketInsights.topMakes.map(m => m.count || 0))}
              {#each marketInsights.topMakes.slice(0, 5) as make}
                <div class="flex items-center justify-between">
                  <span class="text-sm font-medium text-neutral-700 dark:text-neutral-300">{make.name}</span>
                  <div class="flex items-center space-x-2">
                    <span class="text-sm text-neutral-600 dark:text-neutral-400">{make.count}</span>
                    <div class="w-24 h-2 bg-neutral-200 dark:bg-neutral-700 rounded">
                      <div
                        class="h-full bg-ocean-600 rounded"
                        style="width: {maxCount > 0 ? (make.count / maxCount) * 100 : 0}%"
                      ></div>
                    </div>
                  </div>
                </div>
              {/each}
            {:else}
              <p class="text-sm text-neutral-500 text-center py-4">No data available</p>
            {/if}
          </div>
        </div>
      </Card>
    </div>

    <!-- Inventory Analysis -->
    {#if inventoryAnalysis}
      <Card>
        <div class="p-6">
          <h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Inventory Analysis</h3>
          <div class="grid grid-cols-1 md:grid-cols-3 gap-4">
            <div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-4">
              <div class="flex items-center space-x-2 mb-2">
                <Package class="w-5 h-5 text-blue-600" />
                <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">Total Inventory</span>
              </div>
              <div class="text-2xl font-bold text-neutral-900 dark:text-white">
                {inventoryAnalysis.totalInventory?.toLocaleString() || '0'}
              </div>
            </div>
            <div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-4">
              <div class="flex items-center space-x-2 mb-2">
                <Calendar class="w-5 h-5 text-green-600" />
                <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">Avg Days on Market</span>
              </div>
              <div class="text-2xl font-bold text-neutral-900 dark:text-white">
                {inventoryAnalysis.averageDaysOnMarket || '--'}
              </div>
            </div>
            <div class="bg-neutral-50 dark:bg-neutral-900 rounded-lg p-4">
              <div class="flex items-center space-x-2 mb-2">
                <Activity class="w-5 h-5 text-purple-600" />
                <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">Turnover Rate</span>
              </div>
              <div class="text-2xl font-bold text-neutral-900 dark:text-white">
                {inventoryAnalysis.turnoverRate || '--'}
              </div>
            </div>
          </div>
        </div>
      </Card>
    {/if}
  {:else}
    <div class="text-center py-12">
      <BarChart3 class="w-12 h-12 text-neutral-400 mx-auto mb-4" />
      <p class="text-neutral-600 dark:text-neutral-400">Loading market insights...</p>
    </div>
  {/if}
</div>
