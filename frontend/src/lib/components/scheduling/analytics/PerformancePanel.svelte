<script lang="ts">
  import { BarChart3, Cpu } from '@lucide/svelte';
  import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
  import { Progress } from '$lib/components/ui/progress';
  import type { ScheduleAnalytics } from '$lib/types/scheduling';
  import { safeNumber, safePercent } from './analyticsHelpers';

  interface Props {
    analytics: ScheduleAnalytics | null | undefined;
  }

  let { analytics }: Props = $props();
</script>

<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
  <Card class="bg-gradient-to-br from-slate-800/90 to-slate-700/90 border-2 border-purple-500/30">
    <CardHeader>
      <div class="flex items-center space-x-3">
        <div class="p-2 bg-gradient-to-br from-purple-600 to-cyan-600 rounded-lg">
          <BarChart3 class="w-5 h-5 text-white" />
        </div>
        <CardTitle class="text-lg font-bold text-transparent bg-gradient-to-r from-purple-300 to-cyan-300 bg-clip-text">
          Execution Statistics
        </CardTitle>
      </div>
    </CardHeader>
    <CardContent class="space-y-4">
      {#if analytics}
        <div class="grid grid-cols-2 gap-4">
          <div class="text-center p-4 bg-gray-100 dark:bg-slate-700/50 rounded-lg">
            <p class="text-2xl font-bold text-green-400">{analytics.completedJobs}</p>
            <p class="text-sm text-slate-300">Completed</p>
          </div>
          <div class="text-center p-4 bg-gray-100 dark:bg-slate-700/50 rounded-lg">
            <p class="text-2xl font-bold text-red-400">{analytics.failedJobs}</p>
            <p class="text-sm text-slate-300">Failed</p>
          </div>
          <div class="text-center p-4 bg-gray-100 dark:bg-slate-700/50 rounded-lg">
            <p class="text-2xl font-bold text-blue-400">{analytics.runningJobs}</p>
            <p class="text-sm text-slate-300">Running</p>
          </div>
          <div class="text-center p-4 bg-gray-100 dark:bg-slate-700/50 rounded-lg">
            <p class="text-2xl font-bold text-yellow-400">{analytics.pendingJobs}</p>
            <p class="text-sm text-slate-300">Pending</p>
          </div>
        </div>

        <div class="space-y-3">
          <div class="flex justify-between items-center">
            <span class="text-sm text-slate-300">Success Rate</span>
            <span class="text-sm font-mono text-green-400">
              {safePercent(analytics.successRate)}
            </span>
          </div>
          <Progress value={safeNumber(analytics.successRate, 0) * 100} class="h-2" />

          <div class="flex justify-between items-center">
            <span class="text-sm text-slate-300">Conflict Resolution</span>
            <span class="text-sm font-mono text-cyan-400">
              {safePercent(analytics.conflictResolutionRate)}
            </span>
          </div>
          <Progress value={safeNumber(analytics.conflictResolutionRate, 0) * 100} class="h-2" />
        </div>
      {:else}
        <div class="text-center py-8 text-slate-400">
          <BarChart3 class="w-8 h-8 mx-auto mb-2 opacity-50" />
          <p class="text-sm font-mono">No performance data available</p>
        </div>
      {/if}
    </CardContent>
  </Card>

  <Card class="bg-gradient-to-br from-slate-800/90 to-slate-700/90 border-2 border-cyan-500/30">
    <CardHeader>
      <div class="flex items-center space-x-3">
        <div class="p-2 bg-gradient-to-br from-cyan-600 to-purple-600 rounded-lg">
          <Cpu class="w-5 h-5 text-white" />
        </div>
        <CardTitle class="text-lg font-bold text-transparent bg-gradient-to-r from-cyan-300 to-purple-300 bg-clip-text">
          Resource Utilization
        </CardTitle>
      </div>
    </CardHeader>
    <CardContent class="space-y-4">
      {#if analytics && analytics.averageCpuUtilization !== undefined}
        <div class="space-y-4">
          <div>
            <div class="flex justify-between items-center mb-2">
              <span class="text-sm text-slate-300">CPU Usage</span>
              <span class="text-sm font-mono text-blue-400">
                {(analytics.averageCpuUtilization ?? 0).toFixed(1)}%
              </span>
            </div>
            <Progress value={analytics.averageCpuUtilization ?? 0} class="h-2" />
          </div>

          <div>
            <div class="flex justify-between items-center mb-2">
              <span class="text-sm text-slate-300">Memory Usage</span>
              <span class="text-sm font-mono text-purple-400">
                {((analytics.averageMemoryUtilizationMB ?? 0) / 1024).toFixed(1)} GB
              </span>
            </div>
            <Progress value={Math.min(100, ((analytics.averageMemoryUtilizationMB ?? 0) / 1024 / 8) * 100)} class="h-2" />
          </div>

          <div>
            <div class="flex justify-between items-center mb-2">
              <span class="text-sm text-slate-300">Network Usage</span>
              <span class="text-sm font-mono text-cyan-400">
                {((analytics.averageNetworkUtilizationKB ?? 0) / 1024).toFixed(1)} MB
              </span>
            </div>
            <Progress value={Math.min(100, ((analytics.averageNetworkUtilizationKB ?? 0) / 1024 / 100) * 100)} class="h-2" />
          </div>

          <div class="pt-4 border-t border-slate-600">
            <div class="grid grid-cols-2 gap-4 text-center">
              <div>
                <p class="text-lg font-bold text-orange-400">
                  {(analytics.peakCpuUtilization ?? 0).toFixed(1)}%
                </p>
                <p class="text-xs text-slate-400">Peak CPU</p>
              </div>
              <div>
                <p class="text-lg font-bold text-purple-400">
                  {((analytics.peakMemoryUtilizationMB ?? 0) / 1024).toFixed(1)}GB
                </p>
                <p class="text-xs text-slate-400">Peak Memory</p>
              </div>
            </div>
          </div>
        </div>
      {:else}
        <div class="text-center py-8 text-slate-400">
          <Cpu class="w-8 h-8 mx-auto mb-2 opacity-50" />
          <p class="text-sm font-mono">No resource data available</p>
        </div>
      {/if}
    </CardContent>
  </Card>
</div>
