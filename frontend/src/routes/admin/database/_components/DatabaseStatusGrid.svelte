<script lang="ts">
	/**
	 * Read-only grid: data-store connection cards (Python/Redis/Qdrant) +
	 * main/identity DB cards + 4-card additional status row.
	 */
	import {
		Server,
		CheckCircle,
		XCircle,
		HardDrive,
		Cpu,
		Activity,
		BarChart3,
		FileSearch,
		Brain
	} from '@lucide/svelte';
	import type { DatabaseStatus, EnvironmentInfo } from './types';

	interface Props {
		status: DatabaseStatus | null;
		envInfo: EnvironmentInfo | null;
		loading: boolean;
	}

	let { status, envInfo, loading }: Props = $props();
</script>

<!-- Data Stores Status (Python / Redis / Qdrant) -->
{#if envInfo?.dataStores}
	<div class="grid grid-cols-1 md:grid-cols-3 gap-4">
		<div class="cyber-card border border-cyan-400/20 rounded-xl p-4">
			<div class="flex items-center justify-between mb-3">
				<div class="flex items-center space-x-2">
					<Cpu class="w-5 h-5 text-cyan-400" />
					<span class="text-cyan-100 font-medium">Python Service</span>
				</div>
				{#if envInfo.dataStores.pythonServiceConnected}
					<span class="flex items-center space-x-1 text-green-400 text-xs">
						<CheckCircle class="w-3 h-3" />
						<span>Connected</span>
					</span>
				{:else}
					<span class="flex items-center space-x-1 text-red-400 text-xs">
						<XCircle class="w-3 h-3" />
						<span>Offline</span>
					</span>
				{/if}
			</div>
		</div>

		<div class="cyber-card border border-cyan-400/20 rounded-xl p-4">
			<div class="flex items-center justify-between mb-3">
				<div class="flex items-center space-x-2">
					<HardDrive class="w-5 h-5 text-red-400" />
					<span class="text-cyan-100 font-medium">Redis Cache</span>
				</div>
				{#if envInfo.dataStores.redis?.connected}
					<span class="flex items-center space-x-1 text-green-400 text-xs">
						<CheckCircle class="w-3 h-3" />
						<span>Connected</span>
					</span>
				{:else}
					<span class="flex items-center space-x-1 text-red-400 text-xs">
						<XCircle class="w-3 h-3" />
						<span>Offline</span>
					</span>
				{/if}
			</div>
			{#if envInfo.dataStores.redis?.connected}
				<div class="text-xs text-cyan-300/60 space-y-1">
					<p>Keys: <span class="text-cyan-100 font-mono">{envInfo.dataStores.redis.keysCount?.toLocaleString() ?? 'N/A'}</span></p>
					<p>Memory: <span class="text-cyan-100 font-mono">{envInfo.dataStores.redis.usedMemory ?? 'N/A'}</span></p>
				</div>
			{/if}
		</div>

		<div class="cyber-card border border-cyan-400/20 rounded-xl p-4">
			<div class="flex items-center justify-between mb-3">
				<div class="flex items-center space-x-2">
					<Server class="w-5 h-5 text-purple-400" />
					<span class="text-cyan-100 font-medium">Qdrant Vector DB</span>
				</div>
				{#if envInfo.dataStores.qdrant?.connected}
					<span class="flex items-center space-x-1 text-green-400 text-xs">
						<CheckCircle class="w-3 h-3" />
						<span>Connected</span>
					</span>
				{:else}
					<span class="flex items-center space-x-1 text-red-400 text-xs">
						<XCircle class="w-3 h-3" />
						<span>Offline</span>
					</span>
				{/if}
			</div>
			{#if envInfo.dataStores.qdrant?.connected}
				<div class="text-xs text-cyan-300/60 space-y-1">
					<p>Collections: <span class="text-cyan-100 font-mono">{Object.keys(envInfo.dataStores.qdrant.collections ?? {}).length}</span></p>
					<p>Total Points: <span class="text-cyan-100 font-mono">{envInfo.dataStores.qdrant.totalPoints?.toLocaleString() ?? 'N/A'}</span></p>
				</div>
			{/if}
		</div>
	</div>
{/if}

<!-- Main + Identity database cards -->
<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
	<div class="cyber-card border border-cyan-400/20 rounded-xl p-6">
		<div class="flex items-center justify-between mb-4">
			<h3 class="text-lg font-semibold text-cyan-100 flex items-center space-x-2">
				<Server class="w-5 h-5 text-cyan-400" />
				<span>Main Database</span>
			</h3>
			{#if status?.mainDatabase?.exists}
				<span class="flex items-center space-x-1 text-green-400 text-sm">
					<CheckCircle class="w-4 h-4" />
					<span>Connected</span>
				</span>
			{:else}
				<span class="flex items-center space-x-1 text-red-400 text-sm">
					<XCircle class="w-4 h-4" />
					<span>Disconnected</span>
				</span>
			{/if}
		</div>

		{#if loading && !status}
			<div class="flex items-center justify-center py-8">
				<div class="animate-spin rounded-full h-8 w-8 border-2 border-cyan-400 border-t-transparent"></div>
			</div>
		{:else if status}
			<div class="space-y-3">
				<div class="flex justify-between items-center py-2 border-b border-cyan-400/10">
					<span class="text-cyan-300/70">Boat Listings</span>
					<span class="text-cyan-100 font-mono">{(status.mainDatabase?.boats || 0).toLocaleString()}</span>
				</div>
				<div class="flex justify-between items-center py-2 border-b border-cyan-400/10">
					<span class="text-cyan-300/70">User Favorites</span>
					<span class="text-cyan-100 font-mono">{(status.mainDatabase?.favorites || 0).toLocaleString()}</span>
				</div>
				<div class="flex justify-between items-center py-2 border-b border-cyan-400/10">
					<span class="text-cyan-300/70">Scraper Configs</span>
					<span class="text-cyan-100 font-mono">{(status.mainDatabase?.scrapers || 0).toLocaleString()}</span>
				</div>
				<div class="flex justify-between items-center py-2 border-b border-cyan-400/10">
					<span class="text-cyan-300/70">Listing Images</span>
					<span class="text-cyan-100 font-mono">{(status.mainDatabase?.images || 0).toLocaleString()}</span>
				</div>
				<div class="flex justify-between items-center py-2">
					<span class="text-cyan-300/70">Price History</span>
					<span class="text-cyan-100 font-mono">{(status.mainDatabase?.priceHistory || 0).toLocaleString()}</span>
				</div>
			</div>
		{/if}
	</div>

	<div class="cyber-card border border-cyan-400/20 rounded-xl p-6">
		<div class="flex items-center justify-between mb-4">
			<h3 class="text-lg font-semibold text-cyan-100 flex items-center space-x-2">
				<Server class="w-5 h-5 text-purple-400" />
				<span>Identity Database</span>
			</h3>
			{#if status?.identityDatabase?.exists}
				<span class="flex items-center space-x-1 text-green-400 text-sm">
					<CheckCircle class="w-4 h-4" />
					<span>Connected</span>
				</span>
			{:else}
				<span class="flex items-center space-x-1 text-red-400 text-sm">
					<XCircle class="w-4 h-4" />
					<span>Disconnected</span>
				</span>
			{/if}
		</div>

		{#if loading && !status}
			<div class="flex items-center justify-center py-8">
				<div class="animate-spin rounded-full h-8 w-8 border-2 border-purple-400 border-t-transparent"></div>
			</div>
		{:else if status}
			<div class="space-y-3">
				<div class="flex justify-between items-center py-2">
					<span class="text-cyan-300/70">Registered Users</span>
					<span class="text-cyan-100 font-mono">{(status.identityDatabase?.users || 0).toLocaleString()}</span>
				</div>
			</div>
			<div class="mt-4 pt-4 border-t border-cyan-400/10">
				<p class="text-xs text-cyan-300/50">
					Last updated: {status.timestamp ? new Date(status.timestamp).toLocaleString() : 'Unknown'}
				</p>
			</div>
		{/if}
	</div>
</div>

<!-- Additional Status Cards -->
{#if status}
	<div class="grid grid-cols-1 md:grid-cols-4 gap-4">
		<div class="cyber-card border border-purple-400/20 rounded-xl p-4">
			<div class="flex items-center space-x-2 mb-3">
				<Brain class="w-5 h-5 text-purple-400" />
				<span class="text-cyan-100 font-medium">Semantic Intelligence</span>
			</div>
			<div class="space-y-2 text-sm">
				<div class="flex justify-between">
					<span class="text-cyan-300/60">Analysis Results</span>
					<span class="text-cyan-100 font-mono">{(status.semanticIntelligence?.analysisResults || 0).toLocaleString()}</span>
				</div>
				<div class="flex justify-between">
					<span class="text-cyan-300/60">Clusters</span>
					<span class="text-cyan-100 font-mono">{(status.semanticIntelligence?.clusters || 0).toLocaleString()}</span>
				</div>
			</div>
		</div>

		<div class="cyber-card border border-cyan-400/20 rounded-xl p-4">
			<div class="flex items-center space-x-2 mb-3">
				<Activity class="w-5 h-5 text-cyan-400" />
				<span class="text-cyan-100 font-medium">Scraper Activity</span>
			</div>
			<div class="space-y-2 text-sm">
				<div class="flex justify-between">
					<span class="text-cyan-300/60">Runs (24h)</span>
					<span class="text-cyan-100 font-mono">{(status.scraperActivity?.runsLast24h || 0).toLocaleString()}</span>
				</div>
				<div class="flex justify-between">
					<span class="text-cyan-300/60">Activity Logs</span>
					<span class="text-cyan-100 font-mono">{(status.scraperActivity?.activityLogs || 0).toLocaleString()}</span>
				</div>
			</div>
		</div>

		<div class="cyber-card border border-green-400/20 rounded-xl p-4">
			<div class="flex items-center space-x-2 mb-3">
				<FileSearch class="w-5 h-5 text-green-400" />
				<span class="text-cyan-100 font-medium">Enrichment</span>
			</div>
			<div class="space-y-2 text-sm">
				<div class="flex justify-between">
					<span class="text-cyan-300/60">Pending</span>
					<span class="text-yellow-400 font-mono">{(status.enrichment?.pending || 0).toLocaleString()}</span>
				</div>
				<div class="flex justify-between">
					<span class="text-cyan-300/60">Completed</span>
					<span class="text-green-400 font-mono">{(status.enrichment?.completed || 0).toLocaleString()}</span>
				</div>
			</div>
		</div>

		<div class="cyber-card border border-orange-400/20 rounded-xl p-4">
			<div class="flex items-center space-x-2 mb-3">
				<BarChart3 class="w-5 h-5 text-orange-400" />
				<span class="text-cyan-100 font-medium">Analytics</span>
			</div>
			<div class="space-y-2 text-sm">
				<div class="flex justify-between">
					<span class="text-cyan-300/60">API Logs</span>
					<span class="text-cyan-100 font-mono">{(status.analytics?.apiUsageLogs || 0).toLocaleString()}</span>
				</div>
				<div class="flex justify-between">
					<span class="text-cyan-300/60">Search Activities</span>
					<span class="text-cyan-100 font-mono">{(status.analytics?.searchActivities || 0).toLocaleString()}</span>
				</div>
				<div class="flex justify-between">
					<span class="text-cyan-300/60">Data Quality Issues</span>
					<span class="{(status.dataQuality?.issues || 0) > 0 ? 'text-yellow-400' : 'text-cyan-100'} font-mono">{(status.dataQuality?.issues || 0).toLocaleString()}</span>
				</div>
			</div>
		</div>
	</div>
{/if}
