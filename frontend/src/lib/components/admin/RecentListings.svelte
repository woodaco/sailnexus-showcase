<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { formatDateTime } from '$lib/utils/dateUtils';
	import { formatCurrency } from '$lib/utils/boat';
	import { onMount } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import { onPoll } from '$lib/utils/pollingManager';
	import { Anchor, Activity, ExternalLink } from '@lucide/svelte';

	// API Response interfaces
	interface BoatListing {
		id: string;
		make?: string;
		model?: string;
		year?: number;
		price?: number;
		lengthOverall?: number;
		source?: string;
		lastUpdatedDate?: string;
		createdAt?: string;
		firstSeenDate?: string;
	}

	let recentListings = $state({
		listings: [] as BoatListing[],
		loading: true,
		error: null as string | null
	});

	let searchTerm = $state('');
	let filterSource = $state('all');
	let sortBy = $state('date');
	let showFilters = $state(false);

	// Filtered and sorted listings
	let filteredListings = $derived.by(() => {
		let filtered = recentListings.listings.filter(listing => {
			const matchesSearch = !searchTerm ||
				listing.make?.toLowerCase().includes(searchTerm.toLowerCase()) ||
				listing.model?.toLowerCase().includes(searchTerm.toLowerCase()) ||
				listing.year?.toString().includes(searchTerm);

			const matchesSource = filterSource === 'all' || listing.source?.toLowerCase() === filterSource.toLowerCase();

			return matchesSearch && matchesSource;
		});

		return filtered.sort((a, b) => {
			switch (sortBy) {
				case 'price-asc':
					return (a.price || 0) - (b.price || 0);
				case 'price-desc':
					return (b.price || 0) - (a.price || 0);
				case 'year-desc':
					return (b.year || 0) - (a.year || 0);
				case 'length-desc':
					return (b.lengthOverall || 0) - (a.lengthOverall || 0);
				default: // date
					return new Date(b.lastUpdatedDate || b.createdAt || 0).getTime() -
						   new Date(a.lastUpdatedDate || a.createdAt || 0).getTime();
			}
		});
	});

	let uniqueSources = $derived.by(() => {
		const sources = new Set(recentListings.listings.map(l => l.source).filter(Boolean));
		return Array.from(sources);
	});

	onMount(() => {
		loadRecentListings();
		const unsubscribe = onPoll('slow', loadRecentListings);
		return unsubscribe;
	});

	async function loadRecentListings() {
		try {
			recentListings.loading = true;
			recentListings.error = null;

			// Get recent boat listings (for sale), not boat models
			// Use /api/listings endpoint which returns actual listings
			const response = await apiService.get('/api/listings?PageSize=20&SortBy=lastUpdatedDate&SortDirection=desc');

			if (response?.success && response.data) {
				const data = response.data as { items?: BoatListing[] };
				recentListings.listings = Array.isArray(data.items) ? data.items : [];
			} else {
				recentListings.error = 'No recent listings found';
			}
		} catch (error) {
			logger.error('Error loading recent listings:', error);
			recentListings.error = 'Failed to load listings';
		} finally {
			recentListings.loading = false;
		}
	}

	const formatDate = (dateString: string) => formatDateTime(dateString);

	function getSourceBadgeColor(source: string): string {
		switch (source?.toLowerCase()) {
			case 'yachtworld': return 'bg-blue-500/20 text-blue-300 border-blue-400/30';
			case 'boattrader': return 'bg-green-500/20 text-green-300 border-green-400/30';
			case 'sailboatlistings': return 'bg-purple-500/20 text-purple-300 border-purple-400/30';
			case 'python scraper': return 'bg-cyan-500/20 text-cyan-300 border-cyan-400/30';
			default: return 'bg-gray-500/20 text-gray-300 border-gray-400/30';
		}
	}

	function formatTimeAgo(dateString: string): string {
		const now = new Date().getTime();
		const past = new Date(dateString).getTime();
		const diffInMinutes = Math.floor((now - past) / (1000 * 60));
		
		if (diffInMinutes < 1) return 'Just now';
		if (diffInMinutes < 60) return `${diffInMinutes}m ago`;
		if (diffInMinutes < 1440) return `${Math.floor(diffInMinutes / 60)}h ago`;
		return `${Math.floor(diffInMinutes / 1440)}d ago`;
	}
</script>

<div class="cyber-card p-6 data-stream">
	<div class="flex items-center justify-between mb-6">
		<div class="flex items-center space-x-3">
			<div class="w-10 h-10 bg-gradient-to-br from-cyan-500/20 to-blue-600/20 rounded-lg flex items-center justify-center border border-cyan-400/30">
				<Anchor class="w-5 h-5 text-cyan-300" />
			</div>
			<div>
				<h3 class="holographic-text text-lg font-semibold">Recent Cargo</h3>
				<p class="text-sm text-cyan-300/70">Latest acquisitions</p>
			</div>
		</div>
		<div class="flex items-center space-x-2">
			{#if recentListings.loading}
				<div class="w-2 h-2 bg-yellow-400 rounded-full animate-pulse"></div>
				<span class="text-xs text-yellow-300">Scanning...</span>
			{:else if recentListings.error}
				<div class="w-2 h-2 bg-red-400 rounded-full animate-pulse"></div>
				<span class="text-xs text-red-300">Error</span>
			{:else}
				<div class="w-2 h-2 bg-emerald-400 rounded-full animate-pulse"></div>
				<span class="text-xs text-emerald-300">Live</span>
			{/if}
		</div>
	</div>

	{#if recentListings.loading}
		<div class="flex items-center justify-center h-32">
			<div class="animate-spin rounded-full h-8 w-8 border-b-2 border-cyan-400"></div>
		</div>
	{:else if recentListings.error}
		<div class="text-center py-8">
			<div class="text-red-400 mb-2">⚠️</div>
			<p class="text-red-300 text-sm">{recentListings.error}</p>
			<button type="button" onclick={loadRecentListings} class="cyber-button text-xs mt-3">Retry</button>
		</div>
	{:else if recentListings.listings.length === 0}
		<div class="text-center py-8">
			<div class="text-neutral-400 mb-2">📭</div>
			<p class="text-neutral-300 text-sm">No recent cargo</p>
		</div>
	{:else}
		<!-- Scrollable container with max height -->
		<div class="max-h-80 overflow-y-auto scrollbar-thin scrollbar-thumb-cyan-600 scrollbar-track-slate-800 pr-1">
			<div class="space-y-3">
				{#each recentListings.listings as listing}
					<div class="bg-cyan-900/20 rounded-lg p-3 border border-cyan-400/20 hover:bg-cyan-900/30 transition-colors">
						<div class="flex items-center justify-between mb-2">
							<div class="text-sm font-medium text-cyan-100 line-clamp-1">
								{listing.year} {listing.make} {listing.model}
							</div>
							<a href="/app/boat-listings/{listing.id}"
								class="text-cyan-400 hover:text-cyan-300 transition-colors"
								title="View Details">
								<ExternalLink class="w-3 h-3" />
							</a>
						</div>

						<div class="flex items-center justify-between text-xs text-cyan-300/70">
							<div class="flex items-center space-x-2">
								<Activity class="w-3 h-3" />
								<span>{formatDate(listing.lastUpdatedDate || listing.firstSeenDate || '')}</span>
							</div>
							<div class="metric-display text-sm font-bold text-emerald-300">
								{formatCurrency(listing.price || 0)}
							</div>
						</div>
					</div>
				{/each}
			</div>
		</div>

		<div class="border-t border-cyan-400/20 pt-4 mt-4">
			<button type="button" onclick={loadRecentListings} class="cyber-button w-full text-sm">
				Refresh Cargo Status
			</button>
		</div>
	{/if}
</div>