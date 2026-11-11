<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { formatPriceCompact } from '$lib/utils/boat';
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import type { BoatListing, DealAnalysisResult, DealAnalysisBatchItem } from '$lib/types/boat';
	import { Compass, Star, Award, TrendingDown as PriceDown, AlertCircle, Filter as FilterIcon, RefreshCw, Trophy } from '@lucide/svelte';
	import DealCard from './_components/DealCard.svelte';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import DealExplanationPanel from '$lib/components/deals/DealExplanationPanel.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import Card from '$lib/components/ui/Card.svelte';
	import Select from '$lib/components/ui/Select.svelte';
	import Input from '$lib/components/ui/Input.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { apiService } from '$lib/services/apiService';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { recordListPath } from '$lib/utils/lastListPath';

	// State management
	let loading = $state(false);
	let error = $state<string | null>(null);
	let showFilters = $state(false);
	let selectedDeal = $state<DealListing | null>(null);
	// True when the entire deal-analysis feature is gated by the user's
	// subscription tier (every listing in the batch came back DeniedTier).
	// Drives the full-page upsell empty state.
	let dealAnalysisGated = $state(false);
	// Count of listings in the current page that were DeniedTier even
	// though some others were Allowed. Drives the "Upgrade to see more"
	// footer card rendered below the deal grid in mixed-tier scenarios.
	let mixedDeniedCount = $state(0);

	// Default to the canonical AnyDealMin (50) so the Deal Finder shows
	// genuine deals, not "every listing in the catalog". The dropdown still
	// lets the user drop to 0 ("Any score") if they want to browse
	// everything — but the default landing experience is "deals". Mirrors
	// Constants/DealScoreThresholds.cs::AnyDealMin so the SPA stays in
	// lockstep with the backend bucket definitions.
	const DEFAULT_MIN_DEAL_SCORE = 50;

	const DEFAULT_FILTERS = {
		minDealScore: DEFAULT_MIN_DEAL_SCORE,
		maxPrice: '',
		make: '',
		minLength: '',
		maxLength: '',
		location: '',
		sortBy: 'dealScore'
	};

	let filters = $state({ ...DEFAULT_FILTERS });

	// Data
	interface DealListing extends BoatListing {
		location?: string;
	}
	let deals = $state<DealListing[]>([]);
	let dealAnalyses = $state<Map<number, DealAnalysisResult>>(new Map());
	let totalDeals = $state(0);
	// Count of analysed listings the server returned for the current
	// server-side filter set, before the client-side score floor is applied.
	let preScoreFilterCount = $state(0);
	// True count with NO filters at all — fetched lazily when we need to
	// surface "N deals hidden by filters" with an honest number.
	let trueUnfilteredCount = $state<number | null>(null);
	let loadingUnfilteredCount = $state(false);

	// Deal-score buckets are sourced from the backend
	// (Constants/DealScoreThresholds.cs via GET /api/deal-score-thresholds)
	// so the dropdown stays in lockstep with the deal-analysis engine and
	// search filters. We seed with a single placeholder so the Select is
	// never empty while the fetch is in flight.
	let dealScoreLevels = $state<{ value: number; label: string }[]>([
		{ value: 0, label: 'Any score' }
	]);

	const hasActiveFilters = $derived(
		filters.minDealScore !== DEFAULT_MIN_DEAL_SCORE ||
			filters.maxPrice !== '' ||
			filters.make !== '' ||
			filters.minLength !== '' ||
			filters.maxLength !== '' ||
			filters.location !== ''
	);

	// How many deals exist after server-side filters but were excluded by the
	// client-side score floor. Always accurate from the current page load.
	const hiddenByScoreCount = $derived(Math.max(0, preScoreFilterCount - deals.length));

	function clearFilters() {
		filters = { ...DEFAULT_FILTERS };
		trueUnfilteredCount = null;
		loadDeals();
	}

	async function fetchTrueUnfilteredCount(): Promise<void> {
		if (trueUnfilteredCount !== null || loadingUnfilteredCount) return;
		loadingUnfilteredCount = true;
		try {
			const result = await apiService.searchBoatListings({
				sortBy: 'dealScore',
				sortDirection: 'desc' as const,
				pageSize: 1,
			});
			trueUnfilteredCount = result.data?.totalCount ?? null;
		} catch (err) {
			logger.error('Failed to fetch unfiltered deal count:', err);
			trueUnfilteredCount = null;
		} finally {
			loadingUnfilteredCount = false;
		}
	}

	$effect(() => {
		// Only fetch the unfiltered total when filters are active AND
		// the current page is empty — i.e. when we need it for the callout.
		if (hasActiveFilters && deals.length === 0 && !loading && !error) {
			void fetchTrueUnfilteredCount();
		}
	});

	const sortOptions = [
		{ value: 'dealScore', label: 'Best Deals First' },
		{ value: 'price', label: 'Price: Low to High' },
		{ value: 'year', label: 'Newest First' },
		{ value: 'recentPriceReduction', label: 'Recent Price Drops' }
	];

	onMount(() => {
		recordListPath(window.location.pathname + window.location.search);
		void loadDealScoreLevels();
		loadDeals();
	});

	async function loadDealScoreLevels(): Promise<void> {
		try {
			const result = await apiService.getDealScoreThresholds();
			if (result.data && result.data.length > 0) {
				dealScoreLevels = result.data.map((b) => ({ value: b.value, label: b.label }));
			}
		} catch (err) {
			logger.error('Failed to load deal-score thresholds:', err);
		}
	}

	async function loadDeals() {
		loading = true;
		error = null;
		dealAnalysisGated = false;
		mixedDeniedCount = 0;

		try {
			// Push the deal-score floor to the API so the DB only returns
			// rows with `DealScore >= floor` and we don't fan out batch
			// analyses for listings that will be filtered out client-side
			// anyway. The client-side filter below is still applied as a
			// belt-and-braces guard for listings whose persisted DealScore
			// has drifted from what the engine computes today.
			const searchRequest = {
				sortBy: filters.sortBy,
				// "Price: Low to High" is the only ascending sort; every other
				// option (Best Deals, Newest, Recent Price Drops) sorts desc.
				sortDirection: filters.sortBy === 'price' ? ('asc' as const) : ('desc' as const),
				pageSize: 50,
				...(filters.minDealScore > 0 && { minDealScore: filters.minDealScore }),
				...(filters.maxPrice && { maxPrice: parseFloat(filters.maxPrice) }),
				...(filters.make && { make: filters.make }),
				...(filters.minLength && { minLength: parseFloat(filters.minLength) }),
				...(filters.maxLength && { maxLength: parseFloat(filters.maxLength) }),
				...(filters.location && { location: filters.location })
			};

			const result = await apiService.searchBoatListings(searchRequest);
			// result.data is a PagedResult; unwrap to the items array.
			const listings: DealListing[] = (result.data?.items ?? []) as DealListing[];

			// Single batch round-trip replaces the per-listing N+1 fan-out
			// (`9× GET /api/listings/{id}/deal-analysis` with 9× 403 for
			// Free users). Backend performs one auth check + one DB hit.
			const ids = listings.map((b) => b.id);
			let batchItems: DealAnalysisBatchItem[] = [];
			let tierAllowed = true;
			if (ids.length > 0) {
				const batchResult = await apiService.getDealAnalysesBatch(ids);
				if (!batchResult.data) {
					throw new Error(batchResult.error || 'Failed to load deal analyses');
				}
				batchItems = batchResult.data.items ?? [];
				tierAllowed = batchResult.data.tierAllowed;
			}

			const byId = new Map<number, DealAnalysisBatchItem>();
			for (const item of batchItems) {
				byId.set(item.listingId, item);
			}

			// Full-page tier gate: server tells us deal analysis is a
			// Pro-only feature and we're Free → render the upsell, NOT
			// "no deals found".
			if (!tierAllowed && ids.length > 0) {
				dealAnalysisGated = true;
				deals = [];
				totalDeals = 0;
				preScoreFilterCount = 0;
				mixedDeniedCount = 0;
				return;
			}

			// Hydrate listings with their analyses; cache allowed entries
			// so DealExplanationPanel can re-render without another fetch.
			let deniedInPage = 0;
			const analysedListings = listings
				.map((boat) => {
					const item = byId.get(boat.id);
					if (!item || item.status === 'NotFound') return null;
					if (item.status === 'DeniedTier') {
						deniedInPage++;
						return null;
					}
					const analysis = item.analysis ?? null;
					if (analysis) {
						dealAnalyses.set(boat.id, analysis);
					}
					return analysis ? { ...boat, dealAnalysis: analysis } : null;
				})
				.filter(
					(boat): boat is DealListing & { dealAnalysis: DealAnalysisResult } =>
						boat !== null
				);

			// Mixed-tier surface: we have some allowed deals but not all of
			// them. Drives the "Upgrade to see N more" footer card.
			mixedDeniedCount = analysedListings.length > 0 ? deniedInPage : 0;

			// Server-side filters (price/make/length/location) have already been
			// applied by the API. preScoreFilterCount reflects the listings the
			// API returned with valid analyses — i.e. what the user would see if
			// the client-side score floor were dropped to 0.
			preScoreFilterCount = analysedListings.length;

			const dealsWithScores = analysedListings.filter(
				(boat) => boat.dealAnalysis.dealScore >= filters.minDealScore
			);

			// Keep the server's ordering — the user picked a sort and the
			// API applied it. Re-sorting by dealScore here overwrote every
			// option with the same "Best Deals" order (FIND-006).

			deals = dealsWithScores;
			totalDeals = dealsWithScores.length;

		} catch (err: unknown) {
			logger.error('Error loading deals:', err);
			error = err instanceof Error ? err.message : 'Failed to load deals';
		} finally {
			loading = false;
		}
	}

	function viewBoatDetails(boatId: number) {
		goto(`/app/boat-listings/${boatId}`);
	}

	async function addToFavorites(boatId: number) {
		// boatStore.toggleFavorite handles API call, state update, and notifications
		await boatStore.toggleFavorite(boatId);
	}

	function openDealExplanation(deal: DealListing) {
		selectedDeal = deal;
	}

	function closeDealExplanation() {
		selectedDeal = null;
	}

	const popularMakes = [
		{ value: '', label: 'All Makes' },
		{ value: 'Beneteau', label: 'Beneteau' },
		{ value: 'Catalina', label: 'Catalina' },
		{ value: 'Jeanneau', label: 'Jeanneau' },
		{ value: 'Hunter', label: 'Hunter' },
		{ value: 'Bavaria', label: 'Bavaria' }
	];
</script>

<svelte:head>
	<title>Find Deals — SailNexus</title>
</svelte:head>

<div class="min-h-screen bg-neutral-50 dark:bg-neutral-900" data-testid="deals-page">
	<!-- Header -->
	<div class="bg-card dark:bg-neutral-900 border-b border-border dark:border-neutral-800 shadow-sm">
		<div class="container-wide py-6">
			<div class="flex flex-col sm:flex-row sm:items-center justify-between mb-6">
				<div>
					<div class="flex items-center space-x-3 mb-2">
						<Compass class="w-8 h-8 text-ocean-600 dark:text-ocean-400" />
						<h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font">
							Deal Finder
						</h1>
					</div>
					<p class="text-neutral-600 dark:text-neutral-300">
						Discover the best sailboat deals on the market with AI-powered analysis
					</p>
				</div>

				<div class="flex items-center space-x-3 mt-4 sm:mt-0">
					<Button onclick={() => showFilters = !showFilters} variant={showFilters ? 'primary' : 'outline'} size="sm" class="hover:scale-[1.02] active:scale-[0.98] transition-all duration-200" data-testid="deals-filters-toggle">
						<FilterIcon class="w-4 h-4 mr-2" />
						Filters
					</Button>
					<Button onclick={() => loadDeals()} variant="outline" size="sm" disabled={loading} class="active:scale-[0.97] transition-transform duration-150" data-testid="deals-refresh">
						<RefreshCw class="w-4 h-4 mr-2 {loading ? 'animate-spin' : ''}" />
						Refresh
					</Button>
				</div>
			</div>

			<!-- Stats Bar -->
			{#if !loading && deals.length > 0}
				<div class="grid grid-cols-2 md:grid-cols-4 gap-4">
					<div class="bg-gradient-to-br from-green-50 to-green-100 dark:from-green-900/20 dark:to-green-800/20 rounded-lg p-4 hover:-translate-y-0.5 hover:shadow-md transition-all duration-200" data-testid="deals-stat-total">
						<div class="flex items-center justify-between">
							<div>
								<p class="text-xs font-medium text-green-800 dark:text-green-300 uppercase">Total Deals</p>
								<p class="text-2xl font-bold text-green-900 dark:text-green-100">{totalDeals}</p>
							</div>
							<Trophy class="w-8 h-8 text-green-600" />
						</div>
					</div>

					<div class="bg-gradient-to-br from-blue-50 to-blue-100 dark:from-blue-900/20 dark:to-blue-800/20 rounded-lg p-4 hover:-translate-y-0.5 hover:shadow-md transition-all duration-200" data-testid="deals-stat-amazing">
						<div class="flex items-center justify-between">
							<div>
								<p class="text-xs font-medium text-blue-800 dark:text-blue-300 uppercase">Amazing Deals</p>
								<p class="text-2xl font-bold text-blue-900 dark:text-blue-100">
									{deals.filter(d => (d.dealAnalysis?.dealScore ?? 0) >= 90).length}
								</p>
							</div>
							<Award class="w-8 h-8 text-blue-600" />
						</div>
					</div>

					<div class="bg-gradient-to-br from-purple-50 to-purple-100 dark:from-purple-900/20 dark:to-purple-800/20 rounded-lg p-4 hover:-translate-y-0.5 hover:shadow-md transition-all duration-200" data-testid="deals-stat-drops">
						<div class="flex items-center justify-between">
							<div>
								<p class="text-xs font-medium text-purple-800 dark:text-purple-300 uppercase">Price Drops</p>
								<p class="text-2xl font-bold text-purple-900 dark:text-purple-100">
									{deals.filter(d => d.dealAnalysis?.hasRecentPriceReduction).length}
								</p>
							</div>
							<PriceDown class="w-8 h-8 text-purple-600" />
						</div>
					</div>

					<div class="bg-gradient-to-br from-yellow-50 to-yellow-100 dark:from-yellow-900/20 dark:to-yellow-800/20 rounded-lg p-4 hover:-translate-y-0.5 hover:shadow-md transition-all duration-200" data-testid="deals-stat-avg-score">
						<div class="flex items-center justify-between">
							<div>
								<p class="text-xs font-medium text-yellow-800 dark:text-yellow-300 uppercase">Avg Score</p>
								<p class="text-2xl font-bold text-yellow-900 dark:text-yellow-100">
									{deals.length > 0 ? (deals.reduce((sum, d) => sum + (d.dealAnalysis?.dealScore || 0), 0) / deals.length).toFixed(0) : '0'}
								</p>
							</div>
							<Star class="w-8 h-8 text-yellow-600" />
						</div>
					</div>
				</div>
			{/if}
		</div>
	</div>

	<div class="container-wide py-6">
		<div class="flex flex-col lg:flex-row gap-6">
			<!-- Filters Sidebar -->
			{#if showFilters}
				<div class="lg:w-80 bg-card dark:bg-neutral-900 rounded-lg border border-border dark:border-neutral-800 p-6 h-fit shadow-md" data-testid="deals-filters-panel">
					<h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-6">Deal Filters</h3>

					<div class="space-y-6">
						<!-- Minimum Deal Score -->
						<Select
							label="Minimum Deal Score"
							bind:value={filters.minDealScore}
							onchange={() => loadDeals()}
							options={dealScoreLevels}
							fullWidth
						/>

						<!-- Max Price -->
						<Input
							label="Max Price"
							type="number"
							placeholder="e.g., 250000"
							bind:value={filters.maxPrice}
							fullWidth
						/>

						<!-- Make -->
						<Select
							label="Make"
							bind:value={filters.make}
							options={popularMakes}
							fullWidth
						/>

						<!-- Length Range -->
						<fieldset>
							<legend class="block text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-2">Length (ft)</legend>
							<div class="grid grid-cols-2 gap-2">
								<Input type="number" placeholder="Min" bind:value={filters.minLength} />
								<Input type="number" placeholder="Max" bind:value={filters.maxLength} />
							</div>
						</fieldset>

						<!-- Location -->
						<Input
							label="Location"
							type="text"
							placeholder="City, State"
							bind:value={filters.location}
							fullWidth
						/>

						<!-- Sort By -->
						<Select
							label="Sort By"
							bind:value={filters.sortBy}
							options={sortOptions}
							fullWidth
						/>

						<Button onclick={() => loadDeals()} variant="primary" fullWidth class="active:scale-[0.97] transition-transform duration-150" data-testid="deals-apply-filters">
							Apply Filters
						</Button>
					</div>
				</div>
			{/if}

			<!-- Deals Grid -->
			<div class="flex-1" data-testid="deals-grid">
				{#if loading}
					<div class="flex justify-center py-12">
						<LoadingSpinner size="lg" message="Finding the best deals..." />
					</div>
				{:else if error}
					<div class="empty-state py-12">
						<AlertCircle class="empty-state-icon text-red-500" />
						<h3 class="empty-state-title text-neutral-700 dark:text-neutral-300">Unable to Load Deals</h3>
						<p class="empty-state-description text-neutral-500">{error}</p>
						<Button onclick={() => loadDeals()} variant="primary" class="mt-4">
							Try Again
						</Button>
					</div>
				{:else if dealAnalysisGated}
					<div class="empty-state py-12" data-testid="deals-upsell-gate">
						<Award class="empty-state-icon text-ocean-500" />
						<h3 class="empty-state-title text-neutral-700 dark:text-neutral-300">
							Deal Analysis is a Pro feature
						</h3>
						<p class="empty-state-description text-neutral-500">
							Upgrade to see scored deals with AI-powered market analysis, price-vs-market
							comparisons, and recent price-drop alerts.
						</p>
						<Button
							onclick={() => goto('/pricing')}
							variant="primary"
							class="mt-4"
							data-testid="deals-upgrade-cta"
						>
							Upgrade for Deal Analysis
						</Button>
					</div>
				{:else if deals.length === 0 && (hasActiveFilters || hiddenByScoreCount > 0)}
					{@const hiddenCount = hiddenByScoreCount > 0
						? hiddenByScoreCount
						: (trueUnfilteredCount ?? 0)}
					{@const tooltipCount = trueUnfilteredCount ?? preScoreFilterCount}
					<div class="empty-state py-12" data-testid="deals-hidden-by-filters">
						<FilterIcon class="empty-state-icon text-ocean-500" />
						<h3 class="empty-state-title text-neutral-700 dark:text-neutral-300">
							{#if hiddenCount > 0}
								{hiddenCount} {hiddenCount === 1 ? 'deal is' : 'deals are'} hidden by your filters
							{:else if loadingUnfilteredCount}
								Checking for hidden deals…
							{:else}
								No deals match your filters
							{/if}
						</h3>
						<p class="empty-state-description text-neutral-500">
							Clear your filters to see {hiddenCount > 0 ? 'them' : 'all available deals'}.
						</p>
						<Button
							onclick={clearFilters}
							class="mt-4"
							data-testid="deals-clear-filters"
							title={tooltipCount > 0
								? `${tooltipCount} ${tooltipCount === 1 ? 'deal' : 'deals'} available with no filters`
								: 'Reset all filters'}
						>
							Clear filters
						</Button>
					</div>
				{:else if deals.length === 0}
					<div class="empty-state py-12" data-testid="deals-empty-state">
						<Compass class="empty-state-icon text-neutral-400" />
						<h3 class="empty-state-title text-neutral-700 dark:text-neutral-300">No Deals Found</h3>
						<p class="empty-state-description text-neutral-500">
							There are no deals available right now. Check back soon as new listings are added.
						</p>
						<Button onclick={() => loadDeals()} variant="outline" class="mt-4">
							<RefreshCw class="w-4 h-4 mr-2" />
							Refresh
						</Button>
					</div>
				{:else}
					<div class="space-y-4">
						{#each deals as deal (deal.id)}
							<DealCard
								{deal}
								onView={viewBoatDetails}
								onFavorite={addToFavorites}
								onExplain={openDealExplanation}
							/>
						{/each}

						{#if mixedDeniedCount > 0}
							<!-- Mixed-tier footer: some deals on this page were
							     denied by the user's plan. Surface an upgrade
							     affordance without poisoning the main empty
							     state. -->
							<div
								class="rounded-lg border border-ocean-200 dark:border-ocean-800 bg-ocean-50 dark:bg-ocean-900/20 p-5 flex items-center justify-between"
								data-testid="deals-mixed-upsell-footer"
							>
								<div class="flex items-center space-x-3">
									<Award class="w-8 h-8 text-ocean-600 dark:text-ocean-400" />
									<div>
										<p class="font-semibold text-neutral-900 dark:text-white">
											{mixedDeniedCount}
											{mixedDeniedCount === 1 ? 'more deal is' : 'more deals are'}
											available with Pro
										</p>
										<p class="text-sm text-neutral-600 dark:text-neutral-300">
											Upgrade to see full AI-powered analysis on every listing.
										</p>
									</div>
								</div>
								<Button
									onclick={() => goto('/pricing')}
									variant="primary"
									data-testid="deals-mixed-upgrade-cta"
								>
									Upgrade to see more
								</Button>
							</div>
						{/if}
					</div>
					{/if}

			</div>
		</div>
	</div>
</div>

<!-- Deal Explanation Panel -->
{#if selectedDeal && selectedDeal.dealAnalysis}
	<DealExplanationPanel
		analysis={selectedDeal.dealAnalysis}
		boatTitle="{selectedDeal.year} {selectedDeal.make} {selectedDeal.model}"
		boatPrice={selectedDeal.price}
		onClose={closeDealExplanation}
	/>
{/if}

<style>
	.maritime-font {
		font-family: 'Inter', -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
	}

	.empty-state {
		display: flex;
		flex-direction: column;
		align-items: center;
		justify-content: center;
		text-align: center;
	}

	:global(.empty-state-icon) {
		width: 4rem;
		height: 4rem;
		margin-bottom: 1rem;
	}

	.empty-state-title {
		font-size: 1.5rem;
		font-weight: 600;
		margin-bottom: 0.5rem;
	}

	.empty-state-description {
		font-size: 1rem;
		max-width: 32rem;
	}
</style>
