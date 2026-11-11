<script lang="ts">
	import { onMount } from 'svelte';
	import { scraperStore } from '$lib/stores/scraperStore.svelte';
	import { Loader2, Square, Clock, Link, Activity, ChevronDown, ChevronUp } from '@lucide/svelte';

	let activeScrapers = $derived(scraperStore.activeScrapers);
	let progressHistory = $derived(scraperStore.progressHistory);

	// Loading state for initial fetch
	let loading = $state(true);

	// Expanded state for activity log
	let showActivityLog = $state(false);

	// Load active runs on mount to recover state after page refresh
	onMount(async () => {
		await scraperStore.loadActiveRuns();
		loading = false;
	});

	function formatElapsedTime(startTime: Date | string | undefined): string {
		if (!startTime) return '0s';
		const start = typeof startTime === 'string' ? new Date(startTime) : startTime;
		const now = new Date();
		const diffMs = now.getTime() - start.getTime();
		const diffSecs = Math.floor(diffMs / 1000);

		if (diffSecs < 60) return `${diffSecs}s`;
		const mins = Math.floor(diffSecs / 60);
		const secs = diffSecs % 60;
		if (mins < 60) return `${mins}m ${secs}s`;
		const hours = Math.floor(mins / 60);
		const remainMins = mins % 60;
		return `${hours}h ${remainMins}m`;
	}

	// Truncate URL for display
	function truncateUrl(url: string | undefined, maxLength = 45): string {
		if (!url) return 'Loading...';
		if (url.length <= maxLength) return url;
		return url.substring(0, maxLength - 3) + '...';
	}

	function getTimeAgo(timestamp: Date | string): string {
		const time = typeof timestamp === 'string' ? new Date(timestamp) : timestamp;
		const now = new Date();
		const diffSecs = Math.floor((now.getTime() - time.getTime()) / 1000);
		if (diffSecs < 60) return `${diffSecs}s ago`;
		const mins = Math.floor(diffSecs / 60);
		if (mins < 60) return `${mins}m ago`;
		return `${Math.floor(mins / 60)}h ago`;
	}

	// Track which scrapers are being stopped
	let stoppingScraper = $state<string | null>(null);

	async function handleStopScraper(scraperId: string) {
		if (stoppingScraper === scraperId) return; // Prevent double-clicks

		stoppingScraper = scraperId;
		try {
			const success = await scraperStore.stopScraper(parseInt(scraperId, 10));
			if (success) {
				// Clear the progress for this scraper from the active list
				scraperStore.clearScraperProgress(
					activeScrapers.find(s => s.scraperId === scraperId)?.runId || ''
				);
			}
		} finally {
			stoppingScraper = null;
		}
	}
</script>

<div class="bg-gradient-to-br from-gray-100/90 to-white/90 dark:from-slate-800/90 dark:to-slate-900/90 backdrop-blur-sm rounded-xl border border-gray-200/50 dark:border-slate-700/50 shadow-xl overflow-hidden">
	<!-- Header -->
	<div class="px-4 py-3 border-b border-gray-200/50 dark:border-slate-700/50 flex items-center justify-between">
		<div class="flex items-center gap-2">
			{#if activeScrapers.length > 0}
				<Loader2 class="w-5 h-5 text-emerald-400 animate-spin" />
			{:else}
				<Activity class="w-5 h-5 text-gray-400 dark:text-slate-400" />
			{/if}
			<h3 class="text-lg font-semibold text-gray-900 dark:text-white">
				Active Scrapers
				{#if activeScrapers.length > 0}
					<span class="ml-2 px-2 py-0.5 text-xs font-bold bg-emerald-600/80 text-emerald-100 rounded-full">
						{activeScrapers.length}
					</span>
				{/if}
			</h3>
		</div>
		{#if progressHistory.length > 0}
			<button type="button"
				onclick={() => showActivityLog = !showActivityLog}
				class="flex items-center gap-1 text-xs text-gray-500 dark:text-slate-400 hover:text-gray-700 dark:hover:text-slate-200 transition-all duration-200 active:scale-[0.97]"
				aria-expanded={showActivityLog}
				aria-label={showActivityLog ? 'Hide activity log' : 'Show activity log'}
			>
				{showActivityLog ? 'Hide' : 'Show'} Activity
				{#if showActivityLog}
					<ChevronUp class="w-4 h-4" />
				{:else}
					<ChevronDown class="w-4 h-4" />
				{/if}
			</button>
		{/if}
	</div>

	<!-- Content -->
	<div class="p-4" aria-live="polite">
		{#if loading}
			<div class="text-center py-6" aria-busy="true">
				<Loader2 class="w-8 h-8 text-gray-400 dark:text-slate-400 mx-auto mb-3 animate-spin" />
				<p class="text-gray-500 dark:text-slate-400 text-sm">Loading active scrapers...</p>
			</div>
		{:else if activeScrapers.length === 0}
			<div class="text-center py-6">
				<Activity class="w-10 h-10 text-gray-400 dark:text-slate-500 mx-auto mb-3" />
				<p class="text-gray-500 dark:text-slate-400 text-sm">No scrapers currently running</p>
				<p class="text-gray-400 dark:text-slate-500 text-xs mt-1">Start a scraper to see real-time progress here</p>
			</div>
		{:else}
			<div class="space-y-4">
				{#each activeScrapers as scraper (scraper.runId)}
					<div class="bg-gray-50/50 dark:bg-slate-800/50 rounded-lg p-4 border border-gray-200/30 dark:border-slate-600/30 space-y-3
							hover:bg-neutral-50 dark:hover:bg-neutral-800/50 transition-colors duration-200">
						<!-- Scraper Header -->
						<div class="flex items-center justify-between">
							<div class="flex items-center gap-2">
								<div class="w-2 h-2 bg-emerald-400 rounded-full animate-pulse"></div>
								<span class="font-semibold text-gray-900 dark:text-white">{scraper.scraperName}</span>
							</div>
							<span class="px-2 py-1 text-xs font-medium bg-emerald-100 dark:bg-emerald-600/30 text-emerald-700 dark:text-emerald-200 rounded-full border border-emerald-300/30 dark:border-emerald-400/30">
								{scraper.stage || 'Processing'}
							</span>
						</div>

						<!-- Progress Bar -->
						<div class="relative w-full h-2.5 bg-gray-200/50 dark:bg-slate-700/50 rounded-full overflow-hidden" role="progressbar" aria-valuemin={0} aria-valuemax={100} aria-valuenow={scraper.progress || 0} aria-label="Scraper progress for {scraper.scraperName}">
							<div
								class="absolute inset-y-0 left-0 bg-gradient-to-r from-emerald-500 to-green-400 rounded-full transition-all duration-500 ease-out"
								style="width: {scraper.progress || 0}%"
							></div>
							<div class="absolute inset-0 bg-gradient-to-r from-transparent via-white/10 to-transparent animate-shimmer"></div>
						</div>

						<!-- Stats Row -->
						<div class="grid grid-cols-3 gap-2 text-center">
							<div class="bg-gray-100/30 dark:bg-slate-700/30 rounded-lg p-2">
								<div class="text-lg font-bold text-emerald-600 dark:text-emerald-300">{scraper.itemsScraped || 0}</div>
								<div class="text-[10px] text-gray-500 dark:text-slate-400 uppercase tracking-wide">Items</div>
							</div>
							<div class="bg-gray-100/30 dark:bg-slate-700/30 rounded-lg p-2">
								<div class="text-lg font-bold text-blue-600 dark:text-blue-300">{scraper.progress?.toFixed(0) || 0}%</div>
								<div class="text-[10px] text-gray-500 dark:text-slate-400 uppercase tracking-wide">Progress</div>
							</div>
							<div class="bg-gray-100/30 dark:bg-slate-700/30 rounded-lg p-2">
								<div class="text-lg font-bold text-amber-600 dark:text-amber-300">{formatElapsedTime(scraper.startTime)}</div>
								<div class="text-[10px] text-gray-500 dark:text-slate-400 uppercase tracking-wide">Elapsed</div>
							</div>
						</div>

						<!-- Current URL -->
						<div class="flex items-center gap-2 text-xs bg-gray-100/50 dark:bg-slate-900/50 rounded-lg p-2 border border-gray-200/30 dark:border-slate-600/30">
							<Link class="w-3 h-3 text-emerald-500 dark:text-emerald-400 flex-shrink-0" />
							<span class="text-gray-600 dark:text-slate-300 truncate font-mono text-[10px]" title={scraper.currentUrl}>
								{truncateUrl(scraper.currentUrl)}
							</span>
						</div>

						<!-- Actions -->
						<div class="flex justify-between items-center pt-1">
							<span class="text-[10px] text-gray-400 dark:text-slate-500">
								Updated {new Date(scraper.lastUpdate).toLocaleTimeString()}
							</span>
							<button type="button"
								onclick={() => handleStopScraper(scraper.scraperId)}
								disabled={stoppingScraper === scraper.scraperId}
								class="flex items-center gap-1 px-3 py-1.5 text-xs font-medium text-red-600 dark:text-red-300 bg-red-100/30 dark:bg-red-900/30 hover:bg-red-200/40 dark:hover:bg-red-800/40 rounded-lg border border-red-300/30 dark:border-red-600/30 transition-all duration-200 active:scale-[0.97] disabled:opacity-50 disabled:cursor-not-allowed"
								aria-label="Stop scraper {scraper.scraperName}"
							>
								{#if stoppingScraper === scraper.scraperId}
									<Loader2 class="w-3 h-3 animate-spin" />
									Stopping...
								{:else}
									<Square class="w-3 h-3" />
									Stop
								{/if}
							</button>
						</div>
					</div>
				{/each}
			</div>
		{/if}

		<!-- Activity Log (Expandable) -->
		{#if showActivityLog && progressHistory.length > 0}
			<div class="mt-4 pt-4 border-t border-gray-200/50 dark:border-slate-700/50">
				<h4 class="text-sm font-medium text-gray-600 dark:text-slate-300 mb-3 flex items-center gap-2">
					<Clock class="w-4 h-4" />
					Recent Activity
				</h4>
				<div class="max-h-40 overflow-y-auto space-y-1.5 pr-2 scrollbar-thin scrollbar-thumb-slate-600 scrollbar-track-slate-800">
					{#each progressHistory.slice(0, 15) as item}
						<div class="flex items-center justify-between text-xs bg-gray-50/30 dark:bg-slate-800/30 rounded-lg px-3 py-2
							hover:bg-neutral-50 dark:hover:bg-neutral-800/50 transition-colors duration-200">
							<div class="flex items-center gap-2">
								<span class="text-emerald-600 dark:text-emerald-400 font-medium">{item.item}</span>
								<span class="text-gray-400 dark:text-slate-500">-</span>
								<span class="text-gray-500 dark:text-slate-400 truncate max-w-[200px] font-mono text-[10px]" title={item.url}>
									{truncateUrl(item.url, 35)}
								</span>
							</div>
							<span class="text-gray-400 dark:text-slate-500 text-[10px] flex-shrink-0 ml-2">
								{getTimeAgo(item.timestamp)}
							</span>
						</div>
					{/each}
				</div>
			</div>
		{/if}
	</div>
</div>

<style>
	@keyframes shimmer {
		0% {
			transform: translateX(-100%);
		}
		100% {
			transform: translateX(100%);
		}
	}

	.animate-shimmer {
		animation: shimmer 2s infinite;
	}

	/* Custom scrollbar styles */
	.scrollbar-thin {
		scrollbar-width: thin;
	}

	.scrollbar-thin::-webkit-scrollbar {
		width: 6px;
	}

	.scrollbar-thumb-slate-600::-webkit-scrollbar-thumb {
		background-color: rgb(71 85 105);
		border-radius: 3px;
	}

	.scrollbar-track-slate-800::-webkit-scrollbar-track {
		background-color: rgb(30 41 59);
		border-radius: 3px;
	}
</style>
