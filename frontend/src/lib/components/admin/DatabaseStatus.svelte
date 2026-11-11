<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { formatDateTime } from '$lib/utils/dateUtils';
	import { formatCurrency } from '$lib/utils/boat';
	import { onMount } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import { onPoll } from '$lib/utils/pollingManager';
	import { Database, TrendingUp, Activity } from '@lucide/svelte';

	interface NewestListing {
		title: string;
		price: number;
		createdAt: string;
		[key: string]: unknown;
	}

	let databaseStats = $state({
		totalListings: 0,
		listingsToday: 0,
		activeListings: 0,
		avgPrice: 0,
		newestListing: null as NewestListing | null,
		loading: true,
		error: null as string | null
	});

	onMount(() => {
		loadDatabaseStats();
		const unsubscribe = onPoll('glacial', loadDatabaseStats);
		return unsubscribe;
	});

	async function loadDatabaseStats() {
		try {
			databaseStats.loading = true;
			databaseStats.error = null;

			// Call backend API to get database statistics
			const response = await apiService.get('/api/admin/database/status');

			if (response.success && response.data) {
				const data = response.data as Record<string, unknown>;

				// Extract stats - handle both direct fields and nested structure
				const stats = {
					totalListings: (data.totalListings as number) ?? 0,
					listingsToday: (data.listingsToday as number) ?? 0,
					activeListings: (data.activeListings as number) ?? 0,
					avgPrice: (data.avgPrice as number) ?? 0,
					newestListing: (data.newestListing as NewestListing | null) ?? null
				};

				databaseStats = {
					...stats,
					loading: false,
					error: null
				};
			} else {
				// Show error with more detail
				databaseStats = {
					totalListings: 0,
					listingsToday: 0,
					activeListings: 0,
					avgPrice: 0,
					newestListing: null,
					loading: false,
					error: response.error || 'Failed to load database stats'
				};
			}
		} catch (error) {
			logger.error('Error loading database stats:', error);
			databaseStats.error = error instanceof Error ? error.message : 'Failed to load database statistics';
			databaseStats.loading = false;
		}
	}

	const formatDate = (dateString: string) => formatDateTime(dateString);
</script>

<div class="cyber-card p-6 data-stream">
	<div class="flex items-center justify-between mb-6">
		<div class="flex items-center space-x-3">
			<div class="w-10 h-10 bg-gradient-to-br from-cyan-500/20 to-blue-600/20 rounded-lg flex items-center justify-center border border-cyan-400/30">
				<Database class="w-5 h-5 text-cyan-300" />
			</div>
			<div>
				<h3 class="holographic-text text-lg font-semibold">Database Status</h3>
				<p class="text-sm text-cyan-300/70">Live listing inventory</p>
			</div>
		</div>
		<div class="flex items-center space-x-2">
			{#if databaseStats.loading}
				<div class="w-2 h-2 bg-yellow-400 rounded-full animate-pulse"></div>
				<span class="text-xs text-yellow-300">Scanning...</span>
			{:else if databaseStats.error}
				<div class="w-2 h-2 bg-red-400 rounded-full animate-pulse"></div>
				<span class="text-xs text-red-300">Error</span>
			{:else}
				<div class="w-2 h-2 bg-emerald-400 rounded-full animate-pulse"></div>
				<span class="text-xs text-emerald-300">Live</span>
			{/if}
		</div>
	</div>

	{#if databaseStats.loading}
		<div class="flex items-center justify-center h-32">
			<div class="animate-spin rounded-full h-8 w-8 border-b-2 border-cyan-400"></div>
		</div>
	{:else if databaseStats.error}
		<div class="text-center py-8">
			<div class="text-red-400 mb-2">⚠️</div>
			<p class="text-red-300 text-sm">{databaseStats.error}</p>
			<button type="button" onclick={loadDatabaseStats} class="cyber-button text-xs mt-3">Retry</button>
		</div>
	{:else}
		<div class="grid grid-cols-2 gap-4 mb-6">
			<!-- Total Listings -->
			<div class="text-center">
				<div class="metric-display text-2xl font-bold text-cyan-100">
					{databaseStats.totalListings.toLocaleString()}
				</div>
				<div class="text-xs text-cyan-300/70">Total Listings</div>
			</div>

			<!-- Active Listings -->
			<div class="text-center">
				<div class="metric-display text-2xl font-bold text-emerald-300">
					{databaseStats.activeListings.toLocaleString()}
				</div>
				<div class="text-xs text-emerald-300/70">Active</div>
			</div>

			<!-- Today's Additions -->
			<div class="text-center">
				<div class="flex items-center justify-center space-x-1">
					<TrendingUp class="w-4 h-4 text-blue-400" />
					<div class="metric-display text-xl font-bold text-blue-300">
						{databaseStats.listingsToday}
					</div>
				</div>
				<div class="text-xs text-blue-300/70">Added Today</div>
			</div>

			<!-- Average Price -->
			<div class="text-center">
				<div class="metric-display text-xl font-bold text-purple-300">
					{formatCurrency(databaseStats.avgPrice)}
				</div>
				<div class="text-xs text-purple-300/70">Avg Price</div>
			</div>
		</div>

		{#if databaseStats.newestListing}
			<div class="border-t border-cyan-400/20 pt-4">
				<div class="flex items-center space-x-2 mb-2">
					<Activity class="w-4 h-4 text-cyan-400" />
					<span class="text-sm font-medium text-cyan-300">Latest Addition</span>
				</div>
				<div class="bg-cyan-900/20 rounded-lg p-3 border border-cyan-400/20">
					<div class="flex items-center justify-between">
						<div>
							<div class="font-medium text-cyan-100 text-sm">
								{databaseStats.newestListing?.title || 'No recent listings'}
							</div>
							<div class="text-xs text-cyan-300/70">
								{databaseStats.newestListing?.price ? formatCurrency(databaseStats.newestListing.price) : 'N/A'}
							</div>
						</div>
						<div class="text-right">
							<div class="text-xs text-cyan-300/70">
								{databaseStats.newestListing?.createdAt ? formatDate(databaseStats.newestListing.createdAt) : 'N/A'}
							</div>
						</div>
					</div>
				</div>
			</div>
		{/if}

		<div class="border-t border-cyan-400/20 pt-4 mt-4">
			<button type="button" onclick={loadDatabaseStats} class="cyber-button w-full text-sm">
				Refresh Database Status
			</button>
		</div>
	{/if}
</div>