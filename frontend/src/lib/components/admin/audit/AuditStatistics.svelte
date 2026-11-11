<script lang="ts">
	interface AuditStatistics {
		totalActions: number;
		uniqueUsers: number;
		topActions: { action: string; count: number }[];
		dailyActivity: { date: string; count: number }[];
	}

	interface Props {
		statistics: AuditStatistics | null;
	}

	let { statistics }: Props = $props();
</script>

{#if statistics}
	<div class="grid grid-cols-1 md:grid-cols-4 gap-4">
		<!-- Total Actions -->
		<div class="cyber-card p-6 data-stream relative group">
			<div class="absolute inset-0 bg-gradient-to-br from-cyan-500/8 to-blue-500/8 group-hover:from-cyan-500/15 group-hover:to-blue-500/15 transition-all duration-500"></div>
			<div class="relative flex items-center">
				<div class="flex-shrink-0 mr-4">
					<div class="w-12 h-12 rounded-full border-2 border-cyan-400/30 flex items-center justify-center bg-cyan-500/10">
						<svg class="w-6 h-6 text-cyan-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
							<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M13 16h-1v-4h-1m1-4h.01M21 12a9 9 0 11-18 0 9 9 0 0118 0z" />
						</svg>
					</div>
				</div>
				<div class="flex-1">
					<p class="metric-display text-2xl font-bold text-cyan-300">{statistics?.totalActions || 0}</p>
					<p class="text-sm text-cyan-300/70">Total System Actions</p>
					<div class="w-full bg-gray-200 dark:bg-slate-700/50 rounded-full h-1 mt-2">
						<div class="h-full bg-gradient-to-r from-cyan-500 to-blue-500 rounded-full" style="width: 75%"></div>
					</div>
				</div>
			</div>
		</div>

		<!-- Active Users -->
		<div class="maritime-card p-6 data-stream relative group">
			<div class="absolute inset-0 bg-gradient-to-br from-emerald-500/8 to-green-500/8 group-hover:from-emerald-500/15 group-hover:to-green-500/15 transition-all duration-500"></div>
			<div class="relative flex items-center">
				<div class="flex-shrink-0 mr-4">
					<div class="w-12 h-12 rounded-full border-2 border-emerald-400/30 flex items-center justify-center bg-emerald-500/10">
						<svg class="w-6 h-6 text-emerald-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
							<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M17.982 18.725A7.488 7.488 0 0012 15.75a7.488 7.488 0 00-5.982 2.975m11.963 0A8.966 8.966 0 0112 21a8.966 8.966 0 01-5.982-2.275M15 9.75a3 3 0 11-6 0 3 3 0 016 0z" />
						</svg>
					</div>
				</div>
				<div class="flex-1">
					<p class="metric-display text-2xl font-bold text-emerald-300">{statistics?.uniqueUsers || 0}</p>
					<p class="text-sm text-emerald-300/70">Active Users</p>
					<div class="w-full bg-gray-200 dark:bg-slate-700/50 rounded-full h-1 mt-2">
						<div class="h-full bg-gradient-to-r from-emerald-500 to-green-500 rounded-full" style="width: 60%"></div>
					</div>
				</div>
			</div>
		</div>

		<!-- Most Common Action -->
		<div class="gaming-card p-6 data-stream relative group">
			<div class="absolute inset-0 bg-gradient-to-br from-purple-500/8 to-indigo-500/8 group-hover:from-purple-500/15 group-hover:to-indigo-500/15 transition-all duration-500"></div>
			<div class="relative flex items-center">
				<div class="flex-shrink-0 mr-4">
					<div class="w-12 h-12 rounded-full border-2 border-purple-400/30 flex items-center justify-center bg-purple-500/10">
						<svg class="w-6 h-6 text-purple-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
							<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12l2 2 4-4m6 2a9 9 0 11-18 0 9 9 0 0118 0z" />
						</svg>
					</div>
				</div>
				<div class="flex-1">
					<p class="metric-display text-2xl font-bold text-purple-300">{statistics?.topActions?.[0]?.count || 0}</p>
					<p class="text-sm text-purple-300/70">Most Common Action</p>
					<div class="w-full bg-gray-200 dark:bg-slate-700/50 rounded-full h-1 mt-2">
						<div class="h-full bg-gradient-to-r from-purple-500 to-indigo-500 rounded-full" style="width: 85%"></div>
					</div>
				</div>
			</div>
		</div>

		<!-- Monthly Activity -->
		<div class="warning-card p-6 data-stream relative group">
			<div class="absolute inset-0 bg-gradient-to-br from-amber-500/8 to-orange-500/8 group-hover:from-amber-500/15 group-hover:to-orange-500/15 transition-all duration-500"></div>
			<div class="relative flex items-center">
				<div class="flex-shrink-0 mr-4">
					<div class="w-12 h-12 rounded-full border-2 border-amber-400/30 flex items-center justify-center bg-amber-500/10">
						<svg class="w-6 h-6 text-amber-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
							<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M8 7V3a4 4 0 118 0v4m-4 6v2m-6 4h12a2 2 0 002-2v-6a2 2 0 00-2-2H6a2 2 0 00-2 2v6a2 2 0 002 2z" />
						</svg>
					</div>
				</div>
				<div class="flex-1">
					<p class="metric-display text-2xl font-bold text-amber-300">
						{(statistics?.dailyActivity && Array.isArray(statistics.dailyActivity))
							? statistics.dailyActivity.reduce((sum: number, day: { count: number }) => sum + day.count, 0)
							: 0}
					</p>
					<p class="text-sm text-amber-300/70">Monthly Activity</p>
					<div class="w-full bg-gray-200 dark:bg-slate-700/50 rounded-full h-1 mt-2">
						<div class="h-full bg-gradient-to-r from-amber-500 to-orange-500 rounded-full" style="width: 90%"></div>
					</div>
				</div>
			</div>
		</div>
	</div>
{/if}

<style>
	.metric-display {
		text-shadow: 0 0 15px currentColor;
	}
</style>
