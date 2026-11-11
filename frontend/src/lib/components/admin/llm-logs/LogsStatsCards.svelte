<script lang="ts">
	import { Card, CardContent } from '$lib/components/ui/card';
	import { BarChart3, CheckCircle, Hash, Timer, AlertTriangle } from '@lucide/svelte';
	import { formatNumber, formatPercentDirect, formatDuration } from './logFormatters';

	interface Props {
		totalRequests: number;
		successRate: number;
		totalTokens: number;
		avgDuration: number;
		errorCount: number;
		cyberTheme?: boolean;
	}

	let {
		totalRequests,
		successRate,
		totalTokens,
		avgDuration,
		errorCount,
		cyberTheme = false
	}: Props = $props();
</script>

{#if cyberTheme}
	<div class="grid grid-cols-1 md:grid-cols-5 gap-4">
		<div class="cyber-card p-6 data-stream relative group">
			<div class="absolute inset-0 bg-gradient-to-br from-cyan-500/8 to-blue-500/8 group-hover:from-cyan-500/15 group-hover:to-blue-500/15 transition-all duration-500 rounded-lg"></div>
			<div class="relative flex items-center">
				<div class="flex-shrink-0 mr-4">
					<div class="w-12 h-12 rounded-full border-2 border-cyan-400/30 flex items-center justify-center bg-cyan-500/10">
						<BarChart3 class="w-6 h-6 text-cyan-400" />
					</div>
				</div>
				<div class="flex-1">
					<p class="metric-display text-2xl font-bold text-cyan-300">{formatNumber(totalRequests)}</p>
					<p class="text-sm text-cyan-300/70">Total Requests</p>
					<div class="w-full bg-slate-700/50 rounded-full h-1 mt-2">
						<div class="h-full bg-gradient-to-r from-cyan-500 to-blue-500 rounded-full" style="width: 75%"></div>
					</div>
				</div>
			</div>
		</div>

		<div class="cyber-card p-6 data-stream relative group">
			<div class="absolute inset-0 bg-gradient-to-br from-emerald-500/8 to-green-500/8 group-hover:from-emerald-500/15 group-hover:to-green-500/15 transition-all duration-500 rounded-lg"></div>
			<div class="relative flex items-center">
				<div class="flex-shrink-0 mr-4">
					<div class="w-12 h-12 rounded-full border-2 border-emerald-400/30 flex items-center justify-center bg-emerald-500/10">
						<CheckCircle class="w-6 h-6 text-emerald-400" />
					</div>
				</div>
				<div class="flex-1">
					<p class="metric-display text-2xl font-bold {successRate >= 95 ? 'text-emerald-300' : successRate >= 80 ? 'text-yellow-300' : 'text-red-300'}">{formatPercentDirect(successRate)}</p>
					<p class="text-sm text-emerald-300/70">Success Rate</p>
					<div class="w-full bg-slate-700/50 rounded-full h-1 mt-2">
						<div class="h-full bg-gradient-to-r from-emerald-500 to-green-500 rounded-full" style="width: {successRate}%"></div>
					</div>
				</div>
			</div>
		</div>

		<div class="cyber-card p-6 data-stream relative group">
			<div class="absolute inset-0 bg-gradient-to-br from-purple-500/8 to-indigo-500/8 group-hover:from-purple-500/15 group-hover:to-indigo-500/15 transition-all duration-500 rounded-lg"></div>
			<div class="relative flex items-center">
				<div class="flex-shrink-0 mr-4">
					<div class="w-12 h-12 rounded-full border-2 border-purple-400/30 flex items-center justify-center bg-purple-500/10">
						<Hash class="w-6 h-6 text-purple-400" />
					</div>
				</div>
				<div class="flex-1">
					<p class="metric-display text-2xl font-bold text-purple-300">{formatNumber(totalTokens)}</p>
					<p class="text-sm text-purple-300/70">Total Tokens</p>
					<div class="w-full bg-slate-700/50 rounded-full h-1 mt-2">
						<div class="h-full bg-gradient-to-r from-purple-500 to-indigo-500 rounded-full" style="width: 60%"></div>
					</div>
				</div>
			</div>
		</div>

		<div class="cyber-card p-6 data-stream relative group">
			<div class="absolute inset-0 bg-gradient-to-br from-amber-500/8 to-orange-500/8 group-hover:from-amber-500/15 group-hover:to-orange-500/15 transition-all duration-500 rounded-lg"></div>
			<div class="relative flex items-center">
				<div class="flex-shrink-0 mr-4">
					<div class="w-12 h-12 rounded-full border-2 border-amber-400/30 flex items-center justify-center bg-amber-500/10">
						<Timer class="w-6 h-6 text-amber-400" />
					</div>
				</div>
				<div class="flex-1">
					<p class="metric-display text-2xl font-bold text-amber-300">{formatDuration(avgDuration)}</p>
					<p class="text-sm text-amber-300/70">Avg Duration</p>
					<div class="w-full bg-slate-700/50 rounded-full h-1 mt-2">
						<div class="h-full bg-gradient-to-r from-amber-500 to-orange-500 rounded-full" style="width: 50%"></div>
					</div>
				</div>
			</div>
		</div>

		<div class="cyber-card p-6 data-stream relative group">
			<div class="absolute inset-0 bg-gradient-to-br from-red-500/8 to-rose-500/8 group-hover:from-red-500/15 group-hover:to-rose-500/15 transition-all duration-500 rounded-lg"></div>
			<div class="relative flex items-center">
				<div class="flex-shrink-0 mr-4">
					<div class="w-12 h-12 rounded-full border-2 border-red-400/30 flex items-center justify-center bg-red-500/10">
						<AlertTriangle class="w-6 h-6 text-red-400" />
					</div>
				</div>
				<div class="flex-1">
					<p class="metric-display text-2xl font-bold text-red-300">{formatNumber(errorCount)}</p>
					<p class="text-sm text-red-300/70">Errors</p>
					<div class="w-full bg-slate-700/50 rounded-full h-1 mt-2">
						<div class="h-full bg-gradient-to-r from-red-500 to-rose-500 rounded-full" style="width: {totalRequests > 0 ? (errorCount / totalRequests) * 100 : 0}%"></div>
					</div>
				</div>
			</div>
		</div>
	</div>
{:else}
	<div class="grid grid-cols-5 gap-4">
		<Card>
			<CardContent class="pt-6">
				<div class="flex items-center gap-3">
					<div class="p-2 bg-blue-100 dark:bg-blue-900/30 rounded-lg">
						<BarChart3 class="h-5 w-5 text-blue-600 dark:text-blue-400" />
					</div>
					<div>
						<p class="text-sm text-muted-foreground">Total Requests</p>
						<p class="text-2xl font-bold">{formatNumber(totalRequests)}</p>
					</div>
				</div>
			</CardContent>
		</Card>
		<Card>
			<CardContent class="pt-6">
				<div class="flex items-center gap-3">
					<div class="p-2 bg-green-100 dark:bg-green-900/30 rounded-lg">
						<CheckCircle class="h-5 w-5 text-green-600 dark:text-green-400" />
					</div>
					<div>
						<p class="text-sm text-muted-foreground">Success Rate</p>
						<p class="text-2xl font-bold {successRate >= 95 ? 'text-green-600 dark:text-green-400' : successRate >= 80 ? 'text-yellow-600 dark:text-yellow-400' : 'text-red-600 dark:text-red-400'}">
							{formatPercentDirect(successRate)}
						</p>
					</div>
				</div>
			</CardContent>
		</Card>
		<Card>
			<CardContent class="pt-6">
				<div class="flex items-center gap-3">
					<div class="p-2 bg-purple-100 dark:bg-purple-900/30 rounded-lg">
						<Hash class="h-5 w-5 text-purple-600 dark:text-purple-400" />
					</div>
					<div>
						<p class="text-sm text-muted-foreground">Total Tokens</p>
						<p class="text-2xl font-bold">{formatNumber(totalTokens)}</p>
					</div>
				</div>
			</CardContent>
		</Card>
		<Card>
			<CardContent class="pt-6">
				<div class="flex items-center gap-3">
					<div class="p-2 bg-orange-100 dark:bg-orange-900/30 rounded-lg">
						<Timer class="h-5 w-5 text-orange-600 dark:text-orange-400" />
					</div>
					<div>
						<p class="text-sm text-muted-foreground">Avg Duration</p>
						<p class="text-2xl font-bold">{formatDuration(avgDuration)}</p>
					</div>
				</div>
			</CardContent>
		</Card>
		<Card>
			<CardContent class="pt-6">
				<div class="flex items-center gap-3">
					<div class="p-2 bg-red-100 dark:bg-red-900/30 rounded-lg">
						<AlertTriangle class="h-5 w-5 text-red-600 dark:text-red-400" />
					</div>
					<div>
						<p class="text-sm text-muted-foreground">Errors</p>
						<p class="text-2xl font-bold text-red-600 dark:text-red-400">{formatNumber(errorCount)}</p>
					</div>
				</div>
			</CardContent>
		</Card>
	</div>
{/if}
