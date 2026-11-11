<script lang="ts">
	/**
	 * Public Boats Page - Thin wrapper around shared components
	 *
	 * This page reuses the same components as /app/boats but:
	 * - Shows signup prompts instead of performing auth-required actions
	 * - Redirects authenticated users to /app/boats
	 * - Uses the same stores and API services
	 */
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { browser } from '$app/environment';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { filterStore } from '$lib/stores/filterStore.svelte';
	import SignupPrompt from '$lib/components/common/SignupPrompt.svelte';

	// Import the same components used by /app/boats
	import BoatModelCard from '$lib/components/boats/BoatModelCard.svelte';
	import FilterPanel from '$lib/components/common/FilterPanel.svelte';
	import { focusTrap } from '$lib/actions/focusTrap';
	import type { Boat, BoatSearchRequest } from '$lib/types/boat';

	// Svelte 5 UI components
	import { fade, fly, scale } from 'svelte/transition';
	import { cubicOut } from 'svelte/easing';
	import * as Card from '$lib/components/ui/card';
	import * as Select from '$lib/components/ui/select';
	import * as Button from '$lib/components/ui/button';
	import * as Input from '$lib/components/ui/input';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import {
		Search, Grid3X3, List, SlidersHorizontal, Heart, GitCompare,
		Anchor, RefreshCw, X, Sailboat, UserPlus, Star, Filter, Compass
	} from '@lucide/svelte';

	// State — `boats` holds the current server page, already filtered, sorted
	// and paginated by the backend. The UI renders it directly.
	let boats = $state<Boat[]>([]);
	let loading = $state(true);
	let error = $state<string | null>(null);
	let searchQuery = $state('');
	let currentPage = $state(1);
	let pageSize = $state(24);
	let totalBoats = $state(0);
	let totalPages = $state(0);
	let viewMode = $state<'grid' | 'list'>('grid');
	let showFilters = $state(false);
	let sortBy = $state('name');

	// Signup prompt state
	let showSignupPrompt = $state(false);
	let signupPromptFeature = $state('favorites');

	// Redirect authenticated users to app version
	$effect(() => {
		if (browser && authStore.isAuthenticated) {
			goto('/app/boats');
		}
	});

	// Load boats on mount (reuses same store/API as app version)
	onMount(async () => {
		await loadBoats();
	});

	// Close mobile filter overlay on Escape
	$effect(() => {
		if (!showFilters) return;
		const handleKey = (e: KeyboardEvent) => {
			if (e.key === 'Escape') showFilters = false;
		};
		window.addEventListener('keydown', handleKey);
		return () => window.removeEventListener('keydown', handleKey);
	});

	async function loadBoats() {
		loading = true;
		error = null;
		try {
			// Build a real BoatSearchRequest from the canonical filter state so the
			// SERVER filters/sorts/paginates. toSpecsSearchRequest maps make->makes,
			// lengthRange->minLength/maxLength, yearRange->minYear/maxYear,
			// category->categories, hullType->hullTypes, rigType->rigTypes,
			// designer->designers, builder->builders. Page/sort + the text search
			// box override come from this page's own controls.
			const request: BoatSearchRequest = {
				...filterStore.toSpecsSearchRequest,
				page: currentPage,
				pageSize,
				sortBy
			};
			if (searchQuery.trim()) {
				request.query = searchQuery.trim();
			} else {
				delete request.query;
			}

			const result = await boatStore.searchBoatModels(request);
			if (result?.boats) {
				boats = result.boats;
				totalBoats = result.totalCount || 0;
				totalPages = result.totalPages || Math.ceil(totalBoats / pageSize);
			}
		} catch (err: unknown) {
			error = err instanceof Error ? err.message : 'Failed to load boats';
		} finally {
			loading = false;
		}
	}

	// Search with debouncing — a query change is a new server search from page 1.
	let searchTimeout: ReturnType<typeof setTimeout>;
	let lastSearchQuery = '';
	$effect(() => {
		if (searchQuery === lastSearchQuery) return;
		lastSearchQuery = searchQuery;
		clearTimeout(searchTimeout);
		searchTimeout = setTimeout(() => {
			currentPage = 1;
			loadBoats();
		}, 300);
	});

	// Sort changes re-query from page 1 so the ordering spans the whole result
	// set, not just the current page.
	$effect(() => {
		// Track sortBy; reload when it changes after the initial mount.
		void sortBy;
		if (!sortInitialized) {
			sortInitialized = true;
			return;
		}
		currentPage = 1;
		loadBoats();
	});
	let sortInitialized = false;

	// Filter changes (FilterPanel onFilterChange) re-query the server from
	// page 1. No client-side row filtering — loadBoats reads filterStore.
	function applyFilters() {
		currentPage = 1;
		loadBoats();
	}

	function clearFilters() {
		filterStore.resetFilters();
		searchQuery = '';
		currentPage = 1;
		loadBoats();
	}

	// Public mode action handlers - show signup instead of performing action
	function handleFavorite() {
		signupPromptFeature = 'favorites';
		showSignupPrompt = true;
	}

	function handleCompare() {
		signupPromptFeature = 'compare';
		showSignupPrompt = true;
	}

	function handleViewDetails(boat: Boat) {
		goto(`/boats/${boat.id}`);
	}

	function handleViewListings(boat: Boat) {
		goto(`/boat-listings?make=${encodeURIComponent(boat.make)}&model=${encodeURIComponent(boat.model)}`);
	}

	let hasActiveFilters = $derived(filterStore.state.make?.length > 0 || !!filterStore.state.model || !!searchQuery);
	// The server returns the current page already filtered + sorted; render it.
	let displayBoats = $derived(boats);
	let showingCount = $derived(Math.min(currentPage * pageSize, totalBoats));
</script>

<svelte:head>
	<title>Browse Sailboats — SailNexus</title>
	<meta name="description" content="Browse and compare sailboat specifications with advanced filtering and detailed specs." />
</svelte:head>

<div class="w-full min-h-screen bg-gradient-to-br from-slate-50 via-blue-50 to-cyan-50 dark:from-slate-900 dark:via-slate-800 dark:to-ocean-900">
	<!-- Hero Header -->
	<div class="bg-gradient-to-r from-ocean-50 via-aqua-50/50 to-ocean-50 dark:from-ocean-800 dark:via-aqua-800 dark:to-coral-800 border-b border-ocean-100 dark:border-transparent relative overflow-hidden">
		<div class="absolute inset-0 bg-wave-pattern opacity-20 hidden dark:block"></div>
		<div class="container-wide py-12 lg:py-16 relative z-10">
			<div class="text-center mb-8">
				<div class="inline-flex items-center gap-3 mb-6">
					<div class="w-16 h-16 bg-ocean-100 dark:bg-white/20 rounded-2xl flex items-center justify-center backdrop-blur-sm border border-ocean-200 dark:border-white/30">
						<Sailboat class="w-8 h-8 text-ocean-600 dark:text-white" />
					</div>
					<div class="text-left">
						<h1 class="text-4xl md:text-5xl font-bold text-neutral-900 dark:text-white dark:drop-shadow-lg">Browse Boats</h1>
						<p class="text-lg text-neutral-600 dark:text-white/90">Explore <span class="font-bold text-neutral-900 dark:text-white">{totalBoats.toLocaleString()}</span> boat models</p>
					</div>
				</div>
			</div>
			<div class="flex flex-wrap justify-center gap-4 mt-8">
				<Button.Root href="/boat-listings" variant="secondary" size="lg" class="bg-white border border-neutral-200 text-neutral-700 hover:bg-neutral-50 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 shadow-sm dark:shadow-xl">
					<Compass class="w-5 h-5 mr-3" />View Listings For Sale
				</Button.Root>
				<Button.Root onclick={() => showFilters = !showFilters} variant="secondary" size="lg" class="bg-white border border-neutral-200 text-neutral-700 hover:bg-neutral-50 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 shadow-sm dark:shadow-xl">
					<SlidersHorizontal class="w-5 h-5 mr-3" />Smart Filters
					{#if hasActiveFilters}<Badge class="ml-3 bg-yellow-500 text-white border-0">Active</Badge>{/if}
				</Button.Root>
				<Button.Root href="/register" size="lg" class="bg-ocean-600 text-white hover:bg-ocean-700 shadow-lg">
					<UserPlus class="w-5 h-5 mr-3" />Create Free Account
				</Button.Root>
			</div>
		</div>
	</div>

	<!-- Main Content -->
	<div class="container-wide py-8 -mt-8 relative z-10">
		<div class="flex gap-6 lg:gap-8">
			<!-- Sidebar -->
			<div class="hidden lg:block w-[340px] flex-shrink-0 space-y-4">
				<!-- Sign Up CTA -->
				<div class="bg-gradient-to-br from-ocean-500 to-aqua-600 rounded-2xl p-6 text-white shadow-xl">
					<div class="flex items-center gap-3 mb-4">
						<div class="w-12 h-12 bg-white/20 rounded-xl flex items-center justify-center"><UserPlus class="w-6 h-6" /></div>
						<div><h3 class="font-bold text-lg">Join SailNexus</h3><p class="text-white/80 text-sm">Unlock all features</p></div>
					</div>
					<ul class="space-y-2 mb-4 text-sm">
						<li class="flex items-center gap-2"><Heart class="w-4 h-4 text-coral-300" />Save your favorite boats</li>
						<li class="flex items-center gap-2"><GitCompare class="w-4 h-4 text-aqua-300" />Compare boats side-by-side</li>
						<li class="flex items-center gap-2"><Star class="w-4 h-4 text-yellow-300" />Set price alerts</li>
					</ul>
					<Button.Root href="/register" class="w-full bg-white text-ocean-700 hover:bg-ocean-50 font-semibold">Sign Up Free</Button.Root>
				</div>
				<div class="sticky top-24"><FilterPanel mode="specifications" open={true} onFilterChange={applyFilters} /></div>
			</div>

			<!-- Mobile Filters -->
			{#if showFilters}
				<div class="lg:hidden fixed inset-0 z-50" transition:fade={{ duration: 200 }}>
					<div
						class="absolute inset-0 bg-black/50"
						role="button"
						tabindex="-1"
						aria-label="Close filters"
						onclick={() => showFilters = false}
						onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') showFilters = false; }}
					></div>
					<div class="absolute left-0 top-0 h-full w-[340px] bg-background shadow-xl overflow-y-auto" role="dialog" aria-modal="true" aria-label="Filters" transition:fly={{ x: -300, duration: 300, easing: cubicOut }} use:focusTrap={showFilters}>
						<div class="p-4"><div class="flex justify-between mb-4"><h3 class="font-semibold">Filters</h3><button type="button" onclick={() => showFilters = false} class="p-2 hover:bg-accent rounded-lg"><X class="w-5 h-5" /></button></div>
							<FilterPanel mode="specifications" open={showFilters} onFilterChange={applyFilters} onclose={() => showFilters = false} />
						</div>
					</div>
				</div>
			{/if}

			<!-- Main Content -->
			<div class="flex-1 min-w-0">
				<!-- Search -->
				<Card.Root class="mb-6"><Card.Header class="pb-4">
					<div class="flex flex-col xl:flex-row gap-6">
						<div class="flex-1 relative group">
							<Search class="w-6 h-6 absolute left-4 top-1/2 -translate-y-1/2 text-muted-foreground" />
							<Input.Root bind:value={searchQuery} placeholder="Search by make, model, designer..." class="pl-12 pr-12 py-4 text-lg rounded-2xl" />
							{#if searchQuery}<button type="button" onclick={() => searchQuery = ''} class="absolute right-4 top-1/2 -translate-y-1/2 text-muted-foreground hover:text-red-500"><X class="w-5 h-5" /></button>{/if}
						</div>
						<div class="flex items-center gap-2 bg-slate-100 dark:bg-slate-700 p-2 rounded-2xl">
							<Button.Root variant={viewMode === 'grid' ? undefined : 'ghost'} size="sm" onclick={() => viewMode = 'grid'}><Grid3X3 class="w-4 h-4" /></Button.Root>
							<Button.Root variant={viewMode === 'list' ? undefined : 'ghost'} size="sm" onclick={() => viewMode = 'list'}><List class="w-4 h-4" /></Button.Root>
						</div>
					</div>
				</Card.Header></Card.Root>

				<!-- Results Header -->
				<div class="flex justify-between items-center mb-6">
					<div class="flex items-center gap-3">
						{#if loading}<RefreshCw class="w-5 h-5 animate-spin" /><span>Loading...</span>
						{:else}<h2 class="text-xl font-bold"><span class="text-ocean-600 dark:text-ocean-400">{displayBoats.length.toLocaleString()}</span> boat models</h2>
							{#if hasActiveFilters}<Badge variant="secondary"><Filter class="w-3 h-3 mr-1" />Filtered</Badge><Button.Root variant="ghost" size="sm" onclick={clearFilters}><X class="w-3 h-3 mr-1" />Clear</Button.Root>{/if}
						{/if}
					</div>
					<Select.Root type="single" value={sortBy} onValueChange={(v) => sortBy = v}>
						<Select.Trigger class="w-48"><Select.Value placeholder="Sort by..." /></Select.Trigger>
						<Select.Content><Select.Item value="newest">Newest</Select.Item><Select.Item value="length">Length</Select.Item><Select.Item value="year">Year</Select.Item><Select.Item value="comfort">Comfort</Select.Item></Select.Content>
					</Select.Root>
				</div>

				<!-- Results -->
				{#if loading}
					<div class="grid grid-cols-1 sm:grid-cols-[repeat(auto-fill,minmax(340px,1fr))] gap-6">{#each Array(12) as _, i}<div class="animate-pulse bg-card rounded-xl overflow-hidden border"><div class="aspect-boat bg-muted"></div><div class="p-4 space-y-3"><div class="h-5 bg-muted rounded w-3/4"></div><div class="h-4 bg-muted rounded w-1/2"></div></div></div>{/each}</div>
				{:else if error}
					<Card.Root class="p-8 text-center"><div class="text-destructive mb-4">Error</div><p class="mb-4">{error}</p><Button.Root onclick={loadBoats}>Try Again</Button.Root></Card.Root>
				{:else if displayBoats.length === 0}
					<Card.Root class="p-16 text-center"><Anchor class="w-16 h-16 mx-auto mb-4 text-ocean-500" /><h3 class="text-2xl font-bold mb-4">No boats found</h3><p class="mb-6">Try adjusting your filters</p>{#if hasActiveFilters}<Button.Root onclick={clearFilters}><RefreshCw class="w-4 h-4 mr-2" />Clear filters</Button.Root>{/if}</Card.Root>
				{:else}
					<div class="{viewMode === 'grid' ? 'grid grid-cols-1 sm:grid-cols-[repeat(auto-fill,minmax(340px,1fr))] gap-6' : 'space-y-4'}">
						{#each displayBoats as boat, index}
							<div in:scale={{ duration: 300, delay: index * 30, easing: cubicOut }}>
								<BoatModelCard
									{boat}
									isSelected={false}
									isFavorite={false}
									onView={() => handleViewDetails(boat)}
									onCompare={handleCompare}
									onFindListings={() => handleViewListings(boat)}
									onFavorite={handleFavorite}
									viewMode={viewMode}
									animationDelay={index}
									interactive={true}
									showMarketAnalysis={true}
									showComfortRating={true}
								/>
							</div>
						{/each}
					</div>

					<!-- Pagination -->
					{#if totalPages > 1}
						<div class="mt-8 flex justify-center gap-2">
							<Button.Root variant="outline" onclick={() => { currentPage--; loadBoats(); }} disabled={currentPage <= 1}>Previous</Button.Root>
							{#each Array(Math.min(5, totalPages)) as _, i}{@const p = Math.max(1, currentPage - 2) + i}{#if p <= totalPages}<Button.Root variant={currentPage === p ? undefined : 'outline'} onclick={() => { currentPage = p; loadBoats(); }} class="w-10">{p}</Button.Root>{/if}{/each}
							<Button.Root variant="outline" onclick={() => { currentPage++; loadBoats(); }} disabled={currentPage >= totalPages}>Next</Button.Root>
						</div>
					{/if}
				{/if}
			</div>
		</div>
	</div>

	<!-- Bottom CTA -->
	<div class="bg-gradient-to-r from-ocean-50 via-aqua-50 to-ocean-50 dark:from-ocean-800 dark:via-aqua-800 dark:to-coral-800 border-t border-ocean-100 dark:border-transparent py-12">
		<div class="max-w-4xl mx-auto text-center px-4">
			<h2 class="text-3xl font-bold mb-4 text-neutral-900 dark:text-white">Ready to Find Your Dream Boat?</h2>
			<p class="text-lg text-neutral-600 dark:text-white/80 mb-6">Create a free account to save favorites, compare boats, and get price alerts.</p>
			<div class="flex justify-center gap-4">
				<Button.Root href="/register" class="bg-ocean-600 text-white hover:bg-ocean-700 px-8 py-3 shadow-lg">Create Free Account</Button.Root>
				<Button.Root href="/login" variant="outline" class="border-neutral-300 text-neutral-700 hover:bg-neutral-50 dark:border-white dark:text-white dark:hover:bg-white/10 px-8 py-3">Sign In</Button.Root>
			</div>
		</div>
	</div>
</div>

<SignupPrompt feature={signupPromptFeature} variant="modal" tier="free" isOpen={showSignupPrompt} onClose={() => showSignupPrompt = false} />
