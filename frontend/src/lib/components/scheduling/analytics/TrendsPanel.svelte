<script lang="ts">
  import { LineChart, TrendingUp, CheckCircle } from '@lucide/svelte';
  import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
  import type { ScheduleAnalytics } from '$lib/types/scheduling';
  import type { DistributionData } from './analyticsHelpers';

  interface Props {
    analytics: ScheduleAnalytics | null | undefined;
    distributionData: DistributionData | null | undefined;
  }

  let { analytics, distributionData }: Props = $props();
</script>

<Card class="bg-gradient-to-br from-slate-800/90 to-slate-700/90 border-2 border-violet-500/30">
  <CardHeader>
    <div class="flex items-center space-x-3">
      <div class="p-2 bg-gradient-to-br from-violet-600 to-purple-600 rounded-lg">
        <LineChart class="w-5 h-5 text-white" />
      </div>
      <CardTitle class="text-lg font-bold text-transparent bg-gradient-to-r from-violet-300 to-purple-300 bg-clip-text">
        Performance Trends
      </CardTitle>
    </div>
  </CardHeader>
  <CardContent>
    <div class="space-y-6">
      <div class="grid grid-cols-2 gap-4">
        <div class="p-4 bg-gray-100 dark:bg-slate-700/50 rounded-lg">
          <div class="flex items-center justify-between mb-2">
            <span class="text-sm text-slate-300">Performance Trend</span>
            <TrendingUp class="w-4 h-4 text-green-400" />
          </div>
          <div class="text-2xl font-bold text-green-400">
            {analytics ? `+${analytics.performanceTrendScore.toFixed(1)}%` : '0%'}
          </div>
        </div>

        <div class="p-4 bg-gray-100 dark:bg-slate-700/50 rounded-lg">
          <div class="flex items-center justify-between mb-2">
            <span class="text-sm text-slate-300">Data Quality</span>
            <CheckCircle class="w-4 h-4 text-emerald-400" />
          </div>
          <div class="text-2xl font-bold text-emerald-400">
            {analytics ? `${(analytics.averageDataQualityScore * 100).toFixed(1)}%` : '0%'}
          </div>
        </div>
      </div>

      {#if analytics?.capacityForecast}
        {@const forecastData = (() => {
          try {
            return JSON.parse(analytics.capacityForecast);
          } catch {
            return null;
          }
        })()}
        <div class="p-4 bg-gray-50 dark:bg-slate-700/30 rounded-lg">
          <h4 class="text-sm font-bold text-violet-300 mb-3">Capacity Forecast</h4>
          {#if forecastData && Array.isArray(forecastData)}
            <div class="text-xs text-slate-300 space-y-1">
              {#each forecastData.slice(0, 5) as forecast}
                <p>• {forecast}</p>
              {/each}
            </div>
          {:else if typeof forecastData === 'object' && forecastData}
            <div class="grid grid-cols-2 gap-3 text-sm">
              {#if forecastData.peakHours}
                <div>
                  <span class="text-slate-400">Peak Hours:</span>
                  <div class="font-mono text-violet-400">{forecastData.peakHours}</div>
                </div>
              {/if}
              {#if forecastData.expectedLoad}
                <div>
                  <span class="text-slate-400">Expected Load:</span>
                  <div class="font-mono text-violet-400">{forecastData.expectedLoad}</div>
                </div>
              {/if}
              {#if forecastData.recommendation}
                <div class="col-span-2">
                  <span class="text-slate-400">Recommendation:</span>
                  <div class="font-mono text-green-400">{forecastData.recommendation}</div>
                </div>
              {/if}
            </div>
          {:else}
            <p class="text-xs text-slate-300">{analytics.capacityForecast}</p>
          {/if}
        </div>
      {:else}
        <div class="p-4 bg-gray-50 dark:bg-slate-700/30 rounded-lg">
          <h4 class="text-sm font-bold text-violet-300 mb-3">Capacity Forecast</h4>
          <div class="text-center text-slate-400 py-4">
            <LineChart class="w-6 h-6 mx-auto mb-2 opacity-50" />
            <p class="text-xs font-mono">Insufficient data for forecasting</p>
            <p class="text-xs text-slate-500 mt-1">More job executions needed</p>
          </div>
        </div>
      {/if}

      {#if distributionData && Object.keys(distributionData.hourly || {}).length > 0}
        {@const hourlyData = distributionData.hourly}
        {@const morningJobs = [6, 7, 8, 9, 10, 11].reduce((sum, h) => sum + (hourlyData[h.toString()] || 0), 0)}
        {@const afternoonJobs = [12, 13, 14, 15, 16, 17].reduce((sum, h) => sum + (hourlyData[h.toString()] || 0), 0)}
        {@const eveningJobs = [18, 19, 20, 21, 22, 23].reduce((sum, h) => sum + (hourlyData[h.toString()] || 0), 0)}
        {@const nightJobs = [0, 1, 2, 3, 4, 5].reduce((sum, h) => sum + (hourlyData[h.toString()] || 0), 0)}
        {@const total = morningJobs + afternoonJobs + eveningJobs + nightJobs || 1}
        <div class="p-4 bg-gray-50 dark:bg-slate-700/30 rounded-lg">
          <h4 class="text-sm font-bold text-cyan-300 mb-3">Daily Distribution Analysis</h4>
          <div class="grid grid-cols-4 gap-2 text-center">
            <div class="p-2 bg-slate-600/50 rounded">
              <div class="text-lg font-bold text-blue-400">{((morningJobs / total) * 100).toFixed(0)}%</div>
              <div class="text-xs text-slate-400">Morning</div>
              <div class="text-xs text-slate-500">6am-12pm</div>
            </div>
            <div class="p-2 bg-slate-600/50 rounded">
              <div class="text-lg font-bold text-yellow-400">{((afternoonJobs / total) * 100).toFixed(0)}%</div>
              <div class="text-xs text-slate-400">Afternoon</div>
              <div class="text-xs text-slate-500">12pm-6pm</div>
            </div>
            <div class="p-2 bg-slate-600/50 rounded">
              <div class="text-lg font-bold text-orange-400">{((eveningJobs / total) * 100).toFixed(0)}%</div>
              <div class="text-xs text-slate-400">Evening</div>
              <div class="text-xs text-slate-500">6pm-12am</div>
            </div>
            <div class="p-2 bg-slate-600/50 rounded">
              <div class="text-lg font-bold text-purple-400">{((nightJobs / total) * 100).toFixed(0)}%</div>
              <div class="text-xs text-slate-400">Night</div>
              <div class="text-xs text-slate-500">12am-6am</div>
            </div>
          </div>
        </div>
      {/if}
    </div>
  </CardContent>
</Card>
