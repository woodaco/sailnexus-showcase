<script lang="ts">
  import { Database, BarChart3, AlertTriangle, Info, CheckCircle } from '@lucide/svelte';
  import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
  import type { ScheduleAnalytics } from '$lib/types/scheduling';
  import type { DistributionData } from './analyticsHelpers';

  interface Props {
    analytics: ScheduleAnalytics | null | undefined;
    distributionData: DistributionData | null | undefined;
  }

  let { analytics, distributionData }: Props = $props();
</script>

<Card class="bg-gradient-to-br from-slate-800/90 to-slate-700/90 border-2 border-orange-500/30">
  <CardHeader>
    <div class="flex items-center space-x-3">
      <div class="p-2 bg-gradient-to-br from-orange-600 to-red-600 rounded-lg">
        <Database class="w-5 h-5 text-white" />
      </div>
      <CardTitle class="text-lg font-bold text-transparent bg-gradient-to-r from-orange-300 to-red-300 bg-clip-text">
        Resource Analysis
      </CardTitle>
    </div>
  </CardHeader>
  <CardContent>
    <div class="space-y-6">
      <div class="bg-gray-100 dark:bg-slate-700/50 rounded-lg p-4">
        <h4 class="text-sm font-bold text-orange-300 mb-3">Hourly Job Distribution</h4>
        {#if distributionData && Object.keys(distributionData.hourly || {}).length > 0}
          {@const hourlyData = distributionData.hourly}
          {@const maxValue = Math.max(1, ...Object.values(hourlyData) as number[])}
          <div class="h-32 flex items-end justify-between space-x-1">
            {#each Array(24) as _, i}
              {@const value = hourlyData[i.toString()] ?? hourlyData[i] ?? 0}
              {@const height = (value / maxValue) * 100}
              <div class="bg-gradient-to-t from-orange-600 to-orange-400 rounded-t flex-1 transition-all hover:from-orange-500 hover:to-orange-300 cursor-pointer"
                   style="height: {Math.max(4, height)}%"
                   title="{i}:00 - {value} job{value !== 1 ? 's' : ''}">
              </div>
            {/each}
          </div>
          <div class="flex justify-between text-xs text-slate-400 mt-2">
            <span>00:00</span>
            <span>06:00</span>
            <span>12:00</span>
            <span>18:00</span>
            <span>23:00</span>
          </div>
          <div class="mt-2 text-xs text-slate-400 text-center">
            Total: {Object.values(hourlyData).reduce((a: number, b: unknown) => a + (b as number), 0)} jobs tracked
          </div>
        {:else}
          <div class="h-32 flex items-center justify-center">
            <div class="text-center text-slate-400">
              <BarChart3 class="w-8 h-8 mx-auto mb-2 opacity-50" />
              <p class="text-sm font-mono">No hourly distribution data available</p>
              <p class="text-xs text-slate-500 mt-1">Run jobs to collect distribution metrics</p>
            </div>
          </div>
        {/if}
      </div>

      {#if distributionData && Object.keys(distributionData.priority || {}).length > 0}
        {@const priorityData = distributionData.priority}
        {@const priorityLabels = ['Low', 'Normal', 'High', 'Critical', 'Emergency']}
        {@const priorityColors = ['bg-slate-500', 'bg-blue-500', 'bg-yellow-500', 'bg-orange-500', 'bg-red-500']}
        {@const total = Math.max(1, Object.values(priorityData).reduce((a: number, b: unknown) => a + (b as number), 0) as number)}
        <div class="bg-gray-100 dark:bg-slate-700/50 rounded-lg p-4">
          <h4 class="text-sm font-bold text-purple-300 mb-3">Jobs by Priority</h4>
          <div class="space-y-2">
            {#each priorityLabels as label, i}
              {@const value = priorityData[(i + 1).toString()] ?? priorityData[label] ?? 0}
              {@const percentage = (value / total) * 100}
              <div class="flex items-center gap-2">
                <span class="w-16 text-xs text-slate-400">{label}</span>
                <div class="flex-1 h-4 bg-slate-600 rounded overflow-hidden">
                  <div class="{priorityColors[i]} h-full transition-all" style="width: {percentage}%"></div>
                </div>
                <span class="w-10 text-xs text-slate-300 text-right">{value}</span>
              </div>
            {/each}
          </div>
        </div>
      {/if}

      {#if analytics}
        <div class="space-y-3">
          <h4 class="text-sm font-bold text-cyan-300">System Insights</h4>

          {#if analytics.performanceBottlenecks}
            <div class="p-3 bg-red-900/20 border border-red-500/30 rounded-lg">
              <div class="flex items-center space-x-2 mb-2">
                <AlertTriangle class="w-4 h-4 text-red-400" />
                <span class="text-sm font-medium text-red-300">Performance Bottlenecks</span>
              </div>
              <p class="text-xs text-red-200">{analytics.performanceBottlenecks}</p>
            </div>
          {/if}

          {#if analytics.optimizationOpportunities}
            <div class="p-3 bg-blue-900/20 border border-blue-500/30 rounded-lg">
              <div class="flex items-center space-x-2 mb-2">
                <Info class="w-4 h-4 text-blue-400" />
                <span class="text-sm font-medium text-blue-300">Optimization Opportunities</span>
              </div>
              <p class="text-xs text-blue-200">{analytics.optimizationOpportunities}</p>
            </div>
          {/if}

          {#if analytics.recommendedActions}
            <div class="p-3 bg-green-900/20 border border-green-500/30 rounded-lg">
              <div class="flex items-center space-x-2 mb-2">
                <CheckCircle class="w-4 h-4 text-green-400" />
                <span class="text-sm font-medium text-green-300">Recommended Actions</span>
              </div>
              <p class="text-xs text-green-200">{analytics.recommendedActions}</p>
            </div>
          {/if}
        </div>
      {/if}
    </div>
  </CardContent>
</Card>
