<script lang="ts">
  import { Target } from '@lucide/svelte';
  import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
  import { Progress } from '$lib/components/ui/progress';
  import type { ScheduleAnalytics } from '$lib/types/scheduling';

  interface Props {
    analytics: ScheduleAnalytics | null | undefined;
  }

  let { analytics }: Props = $props();
</script>

<Card class="bg-gradient-to-br from-slate-800/90 to-slate-700/90 border-2 border-green-500/30">
  <CardHeader>
    <div class="flex items-center space-x-3">
      <div class="p-2 bg-gradient-to-br from-green-600 to-emerald-600 rounded-lg">
        <Target class="w-5 h-5 text-white" />
      </div>
      <CardTitle class="text-lg font-bold text-transparent bg-gradient-to-r from-green-300 to-emerald-300 bg-clip-text">
        System Efficiency Metrics
      </CardTitle>
    </div>
  </CardHeader>
  <CardContent>
    {#if analytics}
      <div class="grid grid-cols-1 md:grid-cols-3 gap-6">
        <div class="text-center p-6 bg-gray-100 dark:bg-slate-700/50 rounded-lg">
          <div class="text-3xl font-bold text-green-400 mb-2">
            {analytics.efficiencyScore.toFixed(1)}%
          </div>
          <div class="text-sm text-slate-300">Overall Efficiency</div>
          <Progress value={analytics.efficiencyScore * 100} class="mt-2 h-2" />
        </div>

        <div class="text-center p-6 bg-gray-100 dark:bg-slate-700/50 rounded-lg">
          <div class="text-3xl font-bold text-blue-400 mb-2">
            {analytics.loadBalancingScore.toFixed(1)}%
          </div>
          <div class="text-sm text-slate-300">Load Balancing</div>
          <Progress value={analytics.loadBalancingScore * 100} class="mt-2 h-2" />
        </div>

        <div class="text-center p-6 bg-gray-100 dark:bg-slate-700/50 rounded-lg">
          <div class="text-3xl font-bold text-purple-400 mb-2">
            {analytics.reliabilityScore.toFixed(1)}%
          </div>
          <div class="text-sm text-slate-300">Reliability</div>
          <Progress value={analytics.reliabilityScore * 100} class="mt-2 h-2" />
        </div>
      </div>

      <div class="mt-6 pt-6 border-t border-slate-600">
        <h4 class="text-lg font-bold text-cyan-300 mb-4">Cost Analysis</h4>
        <div class="grid grid-cols-2 gap-4">
          <div class="flex justify-between">
            <span class="text-slate-300">Resource Cost:</span>
            <span class="font-mono text-green-400">
              ${analytics.estimatedResourceCostUSD.toFixed(2)}
            </span>
          </div>
          <div class="flex justify-between">
            <span class="text-slate-300">Cost Per Job:</span>
            <span class="font-mono text-green-400">
              ${analytics.costPerCompletedJob.toFixed(2)}
            </span>
          </div>
        </div>
      </div>
    {:else}
      <div class="text-center py-12 text-slate-400">
        <Target class="w-12 h-12 mx-auto mb-4 opacity-50" />
        <p class="text-lg font-mono">No efficiency data available</p>
      </div>
    {/if}
  </CardContent>
</Card>
