<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Activity, AlertTriangle } from '@lucide/svelte';
	import type { LlmOverallStatsDto } from '$lib/types/llmRequestLog';
	import { formatNumber, formatPercentDirect, formatDuration } from './logFormatters';

	interface Props {
		stats: LlmOverallStatsDto | null;
		showModelStats?: boolean;
		showErrorDistribution?: boolean;
	}

	let { stats, showModelStats = true, showErrorDistribution = true }: Props = $props();
</script>

{#if showModelStats && stats && stats.modelStats && Object.keys(stats.modelStats).length > 0}
	<Card>
		<CardHeader class="pb-4">
			<CardTitle class="text-lg flex items-center gap-2">
				<Activity class="h-5 w-5" />
				Model Usage Statistics
			</CardTitle>
		</CardHeader>
		<CardContent>
			<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
				{#each Object.entries(stats.modelStats) as [modelName, modelStats]}
					<div class="p-4 border rounded-lg">
						<div class="flex items-center justify-between mb-2">
							<Badge variant="outline" class="font-mono">{modelName}</Badge>
							<span class="text-sm text-muted-foreground">{formatNumber(modelStats.requestCount)} requests</span>
						</div>
						<div class="grid grid-cols-2 gap-2 text-sm">
							<div>
								<span class="text-muted-foreground">Success Rate:</span>
								<span class="ml-1 font-medium {modelStats.successRate >= 95 ? 'text-green-600 dark:text-green-400' : modelStats.successRate >= 80 ? 'text-yellow-600 dark:text-yellow-400' : 'text-red-600 dark:text-red-400'}">
									{formatPercentDirect(modelStats.successRate)}
								</span>
							</div>
							<div>
								<span class="text-muted-foreground">Avg Duration:</span>
								<span class="ml-1 font-medium">{formatDuration(modelStats.avgDurationMs)}</span>
							</div>
						</div>
					</div>
				{/each}
			</div>
		</CardContent>
	</Card>
{/if}

{#if showErrorDistribution && stats && stats.errorsByCode && Object.keys(stats.errorsByCode).length > 0}
	<Card>
		<CardHeader class="pb-4">
			<CardTitle class="text-lg flex items-center gap-2">
				<AlertTriangle class="h-5 w-5 text-red-500" />
				Error Distribution
			</CardTitle>
		</CardHeader>
		<CardContent>
			<div class="flex flex-wrap gap-3">
				{#each Object.entries(stats.errorsByCode) as [errorCode, count]}
					<div class="flex items-center gap-2 px-3 py-2 bg-red-50 dark:bg-red-900/20 border border-red-200 dark:border-red-800 rounded-lg">
						<Badge class="bg-red-100 dark:bg-red-900/50 text-red-800 dark:text-red-200">{errorCode}</Badge>
						<span class="text-sm font-medium text-red-700 dark:text-red-300">{formatNumber(count)} occurrences</span>
					</div>
				{/each}
			</div>
		</CardContent>
	</Card>
{/if}
