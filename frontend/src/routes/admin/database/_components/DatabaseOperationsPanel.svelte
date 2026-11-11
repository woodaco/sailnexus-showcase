<script lang="ts">
	/**
	 * Destructive ops panel: clear individual data stores (Redis/Qdrant/
	 * patterns/visited-urls/analytics/scraper-data) and reset DB (boats/main/
	 * everything). All buttons go through callback props; the coordinator
	 * decides whether to confirm + execute.
	 */
	import {
		AlertTriangle,
		HardDrive,
		Server,
		Cpu,
		RefreshCw,
		BarChart3,
		Activity,
		RotateCcw,
		Trash2,
		ShieldOff
	} from '@lucide/svelte';
	import type { EnvironmentInfo } from './types';

	type ClearKind =
		| 'redis'
		| 'qdrant'
		| 'patterns'
		| 'visited-urls'
		| 'analytics'
		| 'scraper-data';
	type ResetKind = 'all' | 'main' | 'boats';

	interface Props {
		envInfo: EnvironmentInfo | null;
		envLoaded: boolean;
		destructiveDisabled: boolean;
		destructiveDisabledReason: string;
		operationInProgress: string | null;
		onClear: (kind: ClearKind) => void;
		onReset: (kind: ResetKind) => void;
	}

	let {
		envInfo,
		envLoaded,
		destructiveDisabled,
		destructiveDisabledReason,
		operationInProgress,
		onClear,
		onReset
	}: Props = $props();
</script>

<!-- Data Store Operations -->
<div class="cyber-card border border-cyan-400/20 rounded-xl overflow-hidden">
	<div class="px-6 py-4 border-b border-cyan-400/20 bg-gradient-to-r from-blue-500/10 to-purple-500/10">
		<div class="flex items-center space-x-2">
			<HardDrive class="w-5 h-5 text-blue-400" />
			<h2 class="text-lg font-semibold text-cyan-100">Data Store Operations</h2>
		</div>
		<p class="text-sm text-cyan-300/70 mt-1">
			Clear individual data stores without affecting the SQL database
		</p>
	</div>

	<div class="p-6">
		<div class="grid grid-cols-1 md:grid-cols-3 gap-4 mb-4">
			<div class="border border-red-500/20 rounded-lg p-4 bg-red-500/5">
				<div class="flex items-center space-x-2 mb-2">
					<HardDrive class="w-5 h-5 text-red-400" />
					<h3 class="font-medium text-red-300">Clear Redis</h3>
				</div>
				<p class="text-xs text-cyan-300/60 mb-3">
					Clear all Redis cache data from both ASP.NET and Python services.
				</p>
				<button
					type="button"
					onclick={() => onClear('redis')}
					disabled={destructiveDisabled || !!operationInProgress}
					title={destructiveDisabledReason}
					class="w-full bg-red-500/20 border border-red-500/30 text-red-300 px-3 py-1.5 rounded-lg text-sm hover:bg-red-500/30 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
				>
					{operationInProgress === 'clear-redis' ? 'Clearing...' : 'Clear Redis'}
				</button>
			</div>

			<div class="border border-purple-500/20 rounded-lg p-4 bg-purple-500/5">
				<div class="flex items-center space-x-2 mb-2">
					<Server class="w-5 h-5 text-purple-400" />
					<h3 class="font-medium text-purple-300">Clear Qdrant</h3>
				</div>
				<p class="text-xs text-cyan-300/60 mb-3">
					Clear all vector collections, patterns, and visited URLs.
				</p>
				<button
					type="button"
					onclick={() => onClear('qdrant')}
					disabled={destructiveDisabled || !!operationInProgress}
					title={destructiveDisabledReason}
					class="w-full bg-purple-500/20 border border-purple-500/30 text-purple-300 px-3 py-1.5 rounded-lg text-sm hover:bg-purple-500/30 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
				>
					{operationInProgress === 'clear-qdrant' ? 'Clearing...' : 'Clear Qdrant'}
				</button>
			</div>

			<div class="border border-cyan-500/20 rounded-lg p-4 bg-cyan-500/5">
				<div class="flex items-center space-x-2 mb-2">
					<Cpu class="w-5 h-5 text-cyan-400" />
					<h3 class="font-medium text-cyan-300">Clear Patterns</h3>
				</div>
				<p class="text-xs text-cyan-300/60 mb-3">Clear learned extraction patterns. Keeps visited URLs.</p>
				<button
					type="button"
					onclick={() => onClear('patterns')}
					disabled={destructiveDisabled || !!operationInProgress}
					title={destructiveDisabledReason}
					class="w-full bg-cyan-500/20 border border-cyan-500/30 text-cyan-300 px-3 py-1.5 rounded-lg text-sm hover:bg-cyan-500/30 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
				>
					{operationInProgress === 'clear-patterns' ? 'Clearing...' : 'Clear Patterns'}
				</button>
			</div>
		</div>

		<div class="grid grid-cols-1 md:grid-cols-3 gap-4">
			<div class="border border-green-500/20 rounded-lg p-4 bg-green-500/5">
				<div class="flex items-center space-x-2 mb-2">
					<RefreshCw class="w-5 h-5 text-green-400" />
					<h3 class="font-medium text-green-300">Clear Visited URLs</h3>
				</div>
				<p class="text-xs text-cyan-300/60 mb-3">
					Allow scrapers to re-visit all previously scraped pages.
				</p>
				<button
					type="button"
					onclick={() => onClear('visited-urls')}
					disabled={destructiveDisabled || !!operationInProgress}
					title={destructiveDisabledReason}
					class="w-full bg-green-500/20 border border-green-500/30 text-green-300 px-3 py-1.5 rounded-lg text-sm hover:bg-green-500/30 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
				>
					{operationInProgress === 'clear-visited-urls' ? 'Clearing...' : 'Clear Visited'}
				</button>
			</div>

			<div class="border border-orange-500/20 rounded-lg p-4 bg-orange-500/5">
				<div class="flex items-center space-x-2 mb-2">
					<BarChart3 class="w-5 h-5 text-orange-400" />
					<h3 class="font-medium text-orange-300">Clear Analytics</h3>
				</div>
				<p class="text-xs text-cyan-300/60 mb-3">
					Clear search logs, API usage, data quality metrics, and sessions.
				</p>
				<button
					type="button"
					onclick={() => onClear('analytics')}
					disabled={destructiveDisabled || !!operationInProgress}
					title={destructiveDisabledReason}
					class="w-full bg-orange-500/20 border border-orange-500/30 text-orange-300 px-3 py-1.5 rounded-lg text-sm hover:bg-orange-500/30 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
				>
					{operationInProgress === 'clear-analytics' ? 'Clearing...' : 'Clear Analytics'}
				</button>
			</div>

			<div class="border border-blue-500/20 rounded-lg p-4 bg-blue-500/5">
				<div class="flex items-center space-x-2 mb-2">
					<Activity class="w-5 h-5 text-blue-400" />
					<h3 class="font-medium text-blue-300">Clear Scraper Data</h3>
				</div>
				<p class="text-xs text-cyan-300/60 mb-3">
					Clear scraper runs, activity logs, statistics, and LLM templates.
				</p>
				<button
					type="button"
					onclick={() => onClear('scraper-data')}
					disabled={destructiveDisabled || !!operationInProgress}
					title={destructiveDisabledReason}
					class="w-full bg-blue-500/20 border border-blue-500/30 text-blue-300 px-3 py-1.5 rounded-lg text-sm hover:bg-blue-500/30 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
				>
					{operationInProgress === 'clear-scraper-data' ? 'Clearing...' : 'Clear Scraper Data'}
				</button>
			</div>
		</div>
	</div>
</div>

<!-- Reset / Reseed -->
<div class="cyber-card border border-cyan-400/20 rounded-xl overflow-hidden">
	<div class="px-6 py-4 border-b border-cyan-400/20 bg-gradient-to-r from-orange-500/10 to-red-500/10">
		<div class="flex items-center space-x-2">
			<AlertTriangle class="w-5 h-5 text-orange-400" />
			<h2 class="text-lg font-semibold text-cyan-100">Database Operations</h2>
		</div>
		<p class="text-sm text-orange-300/70 mt-1">
			{#if !envLoaded}
				Loading environment configuration...
			{:else if envInfo?.destructiveOperationsAllowed}
				Warning: These operations are destructive and cannot be undone!
			{:else}
				These operations are disabled in production environments.
			{/if}
		</p>
	</div>

	<div class="p-6">
		{#if envLoaded && !envInfo?.destructiveOperationsAllowed}
			<div class="text-center py-8 mb-4">
				<ShieldOff class="w-12 h-12 text-red-400/50 mx-auto mb-4" />
				<h3 class="text-lg font-medium text-red-300">Operations Disabled</h3>
				<p class="text-sm text-cyan-300/60 mt-2 max-w-md mx-auto">
					Destructive database operations are disabled in the
					<span class="font-mono text-red-400">{envInfo?.environment}</span>
					environment to protect your data. To enable these operations, set
					<code class="text-xs bg-gray-100 dark:bg-slate-800 px-1 py-0.5 rounded">DatabaseAdmin:AllowDestructiveOperations</code>
					to <code class="text-xs bg-gray-100 dark:bg-slate-800 px-1 py-0.5 rounded">true</code> in your configuration.
				</p>
			</div>
		{/if}
		<div class="grid grid-cols-1 md:grid-cols-3 gap-4">
			<div class="border border-yellow-500/30 rounded-lg p-4 bg-yellow-500/5">
				<div class="flex items-center space-x-2 mb-2">
					<RotateCcw class="w-5 h-5 text-yellow-400" />
					<h3 class="font-medium text-yellow-300">Reseed Boats</h3>
				</div>
				<p class="text-sm text-cyan-300/60 mb-4">
					Clear and reseed boat data with fresh listings. Preserves users and settings.
				</p>
				<button
					type="button"
					onclick={() => onReset('boats')}
					disabled={destructiveDisabled || !!operationInProgress}
					title={destructiveDisabledReason}
					class="w-full bg-yellow-500/20 border border-yellow-500/30 text-yellow-300 px-4 py-2 rounded-lg hover:bg-yellow-500/30 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
				>
					{operationInProgress === 'reset-boats' ? 'Processing...' : 'Reseed Boats'}
				</button>
			</div>

			<div class="border border-orange-500/30 rounded-lg p-4 bg-orange-500/5">
				<div class="flex items-center space-x-2 mb-2">
					<RotateCcw class="w-5 h-5 text-orange-400" />
					<h3 class="font-medium text-orange-300">Reset Main DB</h3>
				</div>
				<p class="text-sm text-cyan-300/60 mb-4">
					Reset all application data, Redis & Qdrant. Preserves user accounts.
				</p>
				<button
					type="button"
					onclick={() => onReset('main')}
					disabled={destructiveDisabled || !!operationInProgress}
					title={destructiveDisabledReason}
					class="w-full bg-orange-500/20 border border-orange-500/30 text-orange-300 px-4 py-2 rounded-lg hover:bg-orange-500/30 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
				>
					{operationInProgress === 'reset-main' ? 'Processing...' : 'Reset Main DB'}
				</button>
			</div>

			<div class="border border-red-500/30 rounded-lg p-4 bg-red-500/5">
				<div class="flex items-center space-x-2 mb-2">
					<Trash2 class="w-5 h-5 text-red-400" />
					<h3 class="font-medium text-red-300">Reset Everything</h3>
				</div>
				<p class="text-sm text-cyan-300/60 mb-4">
					DANGER: Completely wipe databases, Redis, and Qdrant including all users!
				</p>
				<button
					type="button"
					onclick={() => onReset('all')}
					disabled={destructiveDisabled || !!operationInProgress}
					title={destructiveDisabledReason}
					class="w-full bg-red-500/20 border border-red-500/30 text-red-300 px-4 py-2 rounded-lg hover:bg-red-500/30 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
				>
					{operationInProgress === 'reset-all' ? 'Processing...' : 'RESET ALL'}
				</button>
			</div>
		</div>
	</div>
</div>
