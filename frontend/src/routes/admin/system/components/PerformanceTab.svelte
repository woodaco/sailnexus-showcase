<script lang="ts">
	import { TrendingUp } from '@lucide/svelte';
	import type { SystemMetrics } from './types';

	interface Props {
		systemMetrics: SystemMetrics | null;
	}

	let { systemMetrics }: Props = $props();
</script>

<div class="bg-white dark:bg-slate-800/50 rounded-xl border border-gray-200 dark:border-slate-700/50 p-6" data-testid="metrics">
	<h2 class="text-lg font-semibold text-gray-900 dark:text-white mb-6 flex items-center gap-2">
		<TrendingUp class="w-5 h-5 text-blue-400" />
		Performance Metrics
	</h2>
	{#if systemMetrics?.performanceStats}
		{@const successRate = systemMetrics.performanceStats.totalRequests > 0
			? ((systemMetrics.performanceStats.successfulRequests / systemMetrics.performanceStats.totalRequests) * 100)
			: 100}
		<div class="grid grid-cols-2 md:grid-cols-5 gap-4">
			<div class="bg-gray-50 dark:bg-slate-700/30 rounded-xl p-5 text-center">
				<p class="text-3xl font-bold text-gray-900 dark:text-white">{systemMetrics.performanceStats.totalRequests || 0}</p>
				<p class="text-sm text-gray-500 dark:text-gray-400 mt-2">Total Requests</p>
			</div>
			<div class="bg-gray-50 dark:bg-slate-700/30 rounded-xl p-5 text-center">
				<p class="text-3xl font-bold text-green-400">{systemMetrics.performanceStats.successfulRequests || 0}</p>
				<p class="text-sm text-gray-500 dark:text-gray-400 mt-2">Successful</p>
			</div>
			<div class="bg-gray-50 dark:bg-slate-700/30 rounded-xl p-5 text-center">
				<p class="text-3xl font-bold text-red-400">{systemMetrics.performanceStats.failedRequests || 0}</p>
				<p class="text-sm text-gray-500 dark:text-gray-400 mt-2">Failed</p>
			</div>
			<div class="bg-gray-50 dark:bg-slate-700/30 rounded-xl p-5 text-center">
				<p class="text-3xl font-bold text-blue-400">{systemMetrics.performanceStats.averageResponseTime?.toFixed(0) || 0}<span class="text-lg">ms</span></p>
				<p class="text-sm text-gray-500 dark:text-gray-400 mt-2">Avg Response</p>
			</div>
			<div class="bg-gray-50 dark:bg-slate-700/30 rounded-xl p-5 text-center">
				<p class="text-3xl font-bold text-yellow-400">{systemMetrics.performanceStats.errorRate?.toFixed(1) || 0}<span class="text-lg">%</span></p>
				<p class="text-sm text-gray-500 dark:text-gray-400 mt-2">Error Rate</p>
			</div>
		</div>

		<!-- Success Rate Visual -->
		<div class="mt-6 p-4 bg-gray-50 dark:bg-slate-700/30 rounded-xl">
			<div class="flex justify-between items-center mb-2">
				<span class="text-gray-600 dark:text-gray-300">Success Rate</span>
				<span class={`font-bold ${successRate >= 95 ? 'text-green-400' : successRate >= 80 ? 'text-yellow-400' : 'text-red-400'}`}>
					{successRate.toFixed(1)}%
				</span>
			</div>
			<div class="h-3 bg-gray-200 dark:bg-slate-600 rounded-full overflow-hidden">
				<div
					class={`h-full transition-all ${successRate >= 95 ? 'bg-green-500' : successRate >= 80 ? 'bg-yellow-500' : 'bg-red-500'}`}
					style="width: {successRate}%"
				></div>
			</div>
		</div>
	{:else}
		<div class="text-center py-12 text-gray-500">
			<TrendingUp class="w-12 h-12 mx-auto mb-3 text-gray-600" />
			<p>No performance data available</p>
		</div>
	{/if}
</div>
