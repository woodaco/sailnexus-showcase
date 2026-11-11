<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount, onDestroy } from 'svelte';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	// GlobeExplorer pulls in Leaflet + markercluster + GSAP — lazy-load it
	// so the route shell + loading state paint without blocking on ~200KB
	// of map vendor code.
	const GlobeExplorerLazy = import('$lib/components/GlobeExplorer.svelte').then((m) => m.default);
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import ErrorBoundary from '$lib/components/common/ErrorBoundary.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import { Globe, RefreshCw, AlertCircle, Monitor } from '@lucide/svelte';

	let pageError = $state<string | null>(null);
	let isLoading = $state(true);
	let retryCount = $state(0);
	const MAX_RETRIES = 3;

	// W13-4: globe + Leaflet marker clusters need ≥768px viewport width to
	// be usable — at 375px the legend, marker tooltips, and zoom controls
	// crowd the boats off-screen. Rather than ship a half-broken globe on
	// phones we surface a clear "use a larger screen" gate. md: breakpoint
	// matches the Tailwind config.
	const MIN_GLOBE_WIDTH = 768;
	let viewportWidth = $state<number>(
		typeof window === 'undefined' ? MIN_GLOBE_WIDTH : window.innerWidth,
	);
	let isMobile = $derived(viewportWidth > 0 && viewportWidth < MIN_GLOBE_WIDTH);

	function onResize() {
		viewportWidth = window.innerWidth;
	}

	// Initialize page
	onMount(async () => {
		window.addEventListener('resize', onResize);
		try {
			// Load ALL listings for the globe (not just the default page of 20)
			await boatStore.searchBoatListings({ pageSize: 500 });

			isLoading = false;
		} catch (error) {
			// Aborted on nav-away (see onDestroy) — expected, not a failure.
			if (error instanceof DOMException && error.name === 'AbortError') return;
			logger.error('Error initializing globe page:', error);
			pageError = error instanceof Error ? error.message : 'Failed to load globe page';
			isLoading = false;
		}
	});

	onDestroy(() => {
		// Cancel the in-flight 500-boat load if the user navigates away mid-fetch.
		boatStore.abortBoatListingsSearch();
		if (typeof window !== 'undefined') {
			window.removeEventListener('resize', onResize);
		}
	});

	async function handleRetry() {
		if (retryCount >= MAX_RETRIES) {
			pageError = 'Maximum retry attempts reached. Please refresh the page.';
			return;
		}
		
		retryCount++;
		pageError = null;
		isLoading = true;
		
		try {
			// Globe needs the full listings set, not the default page size —
			// `loadInitialData()` no longer fetches listings (T-0446), so the
			// retry path mirrors the initial-mount fetch explicitly.
			await Promise.all([
				boatStore.searchBoatListings({ pageSize: 500 }),
				boatStore.loadFavorites(),
			]);
			isLoading = false;
		} catch (error) {
			logger.error('Retry failed:', error);
			pageError = error instanceof Error ? error.message : 'Failed to load data';
			isLoading = false;
		}
	}

	// Page meta
	$effect(() => {
		document.title = 'Globe Explorer — SailNexus';
	});
</script>

<svelte:head>
	<title>Globe Explorer — SailNexus</title>
	<meta name="description" content="Explore sailboats around the world with our interactive 3D globe visualization" />
</svelte:head>

<div class="h-full bg-gradient-to-b from-navy-950 via-ocean-900 to-ocean-950">
	{#if isMobile}
		<!-- W13-4: small-viewport gate — the globe is unusable below 768px. -->
		<div class="flex items-center justify-center h-full p-6">
			<div class="text-center max-w-sm mx-auto bg-white/10 backdrop-blur-lg rounded-xl p-6 border border-white/20">
				<div class="w-14 h-14 bg-ocean-500/30 rounded-full flex items-center justify-center mx-auto mb-4">
					<Monitor class="w-7 h-7 text-ocean-200" />
				</div>
				<h2 class="text-xl font-bold text-white mb-2 maritime-font">Globe needs a larger screen</h2>
				<p class="text-ocean-200 text-sm">
					The Globe Explorer uses interactive marker clusters and a world map that need
					at least a tablet-sized viewport (768px) to be usable. Please rotate to landscape
					or open SailNexus on a tablet or desktop.
				</p>
				<p class="text-ocean-300/80 text-xs mt-4">
					In the meantime, the dashboard and boat search both work great on phones.
				</p>
			</div>
		</div>
	{:else if isLoading}
		<!-- Loading State -->
		<div class="flex items-center justify-center h-full">
			<div class="text-center">
				<div class="relative mb-8">
					<div class="w-24 h-24 bg-gradient-to-br from-ocean-400 to-aqua-500 rounded-full flex items-center justify-center mx-auto animate-pulse">
						<Globe class="w-12 h-12 text-white animate-spin" />
					</div>
					<div class="absolute inset-0 bg-ocean-400 rounded-full blur-xl opacity-30 animate-pulse"></div>
				</div>
				<h2 class="text-2xl font-bold text-white mb-2 maritime-font">Preparing Your Globe</h2>
				<p class="text-ocean-300 mb-4">Loading world map and sailboat locations...</p>
				<div class="flex items-center justify-center space-x-2">
					<LoadingSpinner size="sm" />
					<span class="text-sm text-ocean-400">This may take a moment</span>
				</div>
			</div>
		</div>
	{:else if pageError}
		<!-- Error State -->
		<div class="flex items-center justify-center h-full">
			<div class="text-center max-w-md mx-auto p-8 bg-white bg-opacity-10 backdrop-blur-lg rounded-xl shadow-lg border border-white border-opacity-20">
				<div class="w-16 h-16 bg-red-500/20 rounded-full flex items-center justify-center mx-auto mb-4">
					<AlertCircle class="w-8 h-8 text-red-400" />
				</div>
				<h2 class="text-2xl font-bold text-white mb-2">Unable to Load Globe</h2>
				<p class="text-neutral-300 mb-6">{pageError}</p>
				<div class="flex flex-col sm:flex-row gap-3 justify-center">
					<Button 
						onclick={handleRetry}
						variant="primary"
						class="flex-1"
						disabled={retryCount >= MAX_RETRIES}
					>
						<RefreshCw class="w-4 h-4 mr-2" />
						<span>Retry ({retryCount}/{MAX_RETRIES})</span>
					</Button>
					<Button 
						onclick={() => window.location.reload()}
						variant="outline"
						class="flex-1"
					>
						<RefreshCw class="w-4 h-4 mr-2" />
						<span>Refresh Page</span>
					</Button>
				</div>
			</div>
		</div>
	{:else}
		<!-- Main Globe Content - Full viewport, no scrolling -->
		<div class="relative w-full h-full">
			<!-- Globe Component (has its own header and legend) -->
			<ErrorBoundary>
				{#await GlobeExplorerLazy}
					<div class="flex items-center justify-center h-full">
						<LoadingSpinner size="md" />
					</div>
				{:then GlobeExplorer}
					<GlobeExplorer />
				{:catch err}
					<div class="text-red-400 p-8">Failed to load globe: {err?.message ?? 'unknown error'}</div>
				{/await}
			</ErrorBoundary>
		</div>
	{/if}
</div>

<style>
	/* Custom scrollbar for any overflow inside globe container */
	:global(.globe-container::-webkit-scrollbar) {
		width: 8px;
	}

	:global(.globe-container::-webkit-scrollbar-track) {
		background: rgba(0, 0, 0, 0.1);
		border-radius: 4px;
	}

	:global(.globe-container::-webkit-scrollbar-thumb) {
		background: rgba(255, 255, 255, 0.3);
		border-radius: 4px;
	}

	:global(.globe-container::-webkit-scrollbar-thumb:hover) {
		background: rgba(255, 255, 255, 0.5);
	}
</style>
