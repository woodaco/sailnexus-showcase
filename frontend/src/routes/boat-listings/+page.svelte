<script lang="ts">
	import { logger } from '$lib/utils/logger';
	/**
	 * Public Boat Listings Page - Thin wrapper around shared components
	 *
	 * This page reuses the same components as /app/boat-listings but:
	 * - Shows signup prompts instead of performing auth-required actions
	 * - Redirects authenticated users to /app/boat-listings
	 * - Uses the same stores and API services
	 */
	import { onMount } from 'svelte';
	import { goto, replaceState } from '$app/navigation';
	import { page } from '$app/stores';
	import { browser } from '$app/environment';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import type { BoatListing } from '$lib/types/boat';
	import { filterStore } from '$lib/stores/filterStore.svelte';
	import SignupPrompt from '$lib/components/common/SignupPrompt.svelte';
	import { TrustIndicators } from '$lib/components/conversion';
	import SoftGateBanner from '$lib/components/conversion/SoftGateBanner.svelte';

	// Import the same components used by /app/boat-listings
	import BoatCard from '$lib/components/common/BoatCard.svelte';
	import FilterPanel from '$lib/components/common/FilterPanel.svelte';
	import { focusTrap } from '$lib/actions/focusTrap';
	import InteractiveMap from '$lib/components/map/InteractiveMap.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import Select from '$lib/components/ui/Select.svelte';
	import Badge from '$lib/components/ui/badge/badge.svelte';

	import { fade, fly, scale } from 'svelte/transition';
	import { cubicOut } from 'svelte/easing';
	import {
		Search, Grid3X3, List, SlidersHorizontal, Map, Ship, GitCompare,
		X, Anchor, RefreshCw, Compass, Heart, Star, UserPlus, Filter
	} from '@lucide/svelte';
	import { apiService } from '$lib/services/apiService';
	import type { LocationScoreDto } from '$lib/types/locationIntelligence';
	import { LocalStorageKeys } from '$lib/constants/localStorage';

	// State
	let searchQuery = $state('');
	let showFilters = $state(false);

	// Close mobile filter overlay on Escape
	$effect(() => {
		if (!showFilters) return;
		const handleKey = (e: KeyboardEvent) => {
			if (e.key === 'Escape') showFilters = false;
		};
		window.addEventListener('keydown', handleKey);
		return () => window.removeEventListener('keydown', handleKey);
	});

	let viewMode = $state<'grid' | 'list' | 'map'>('grid');
	let selectedBoat = $state<BoatListing | null>(null);
	let isSearching = $state(false);
	let userLocation = $state<{ lat: number; lon: number } | null>(null);

	// Hoisted location-score batch — one `getLocationScores` call per page of
	// results instead of one per row. Forwarded to each `BoatCard` so its
	// `MarketInsightsTooltip` skips its per-row fetch. Only fires when the
	// viewer is authenticated (the endpoint requires auth).
	let locationScoresByBoatId = $state<Record<number, LocationScoreDto>>({});
	let lastFetchedScoreKey = $state<string>('');

	$effect(() => {
		const ids = boatStore.boatListings
			.map((b) => b.id)
			.filter((id): id is number => typeof id === 'number');
		if (ids.length === 0) return;
		const key = ids.slice().sort((a, b) => a - b).join(',');
		if (key === lastFetchedScoreKey) return;
		const hasAuth = browser && !!localStorage.getItem(LocalStorageKeys.AuthToken);
		if (!hasAuth) return;
		lastFetchedScoreKey = key;
		void apiService.getLocationScores(ids).then((res) => {
			if (res.success && res.data) {
				locationScoresByBoatId = res.data;
			}
		});
	});

	// Signup prompt state
	let showSignupPrompt = $state(false);
	let signupPromptFeature = $state('favorites');

	// Engagement tracking - soft-gate after 5 views
	let viewedListingsCount = $state(0);
	let showSoftGateBanner = $state(false);
	let softGateDismissed = $state(false);
	const SOFT_GATE_THRESHOLD = 5;

	// Track viewed listings on mount
	$effect(() => {
		if (browser) {
			const viewed = JSON.parse(sessionStorage.getItem('viewed_listings') || '[]');
			viewedListingsCount = viewed.length;
			// Show soft-gate banner if threshold reached and not dismissed
			if (viewedListingsCount >= SOFT_GATE_THRESHOLD && !sessionStorage.getItem('soft_gate_dismissed')) {
				showSoftGateBanner = true;
			}
		}
	});

	function dismissSoftGate() {
		showSoftGateBanner = false;
		softGateDismissed = true;
		if (browser) {
			sessionStorage.setItem('soft_gate_dismissed', 'true');
		}
	}

	let filters = $state({
		minPrice: '',
		maxPrice: '',
		minLength: '',
		maxLength: '',
		minYear: '',
		maxYear: '',
		make: '',
		model: '',
		location: '',
		hullMaterial: '',
		rigType: '',
		condition: '',
		maxDistance: '',
		sortBy: 'updated',
		sortDirection: 'desc' as 'asc' | 'desc'
	});

	// Read URL params on mount and apply to filters
	let hasInitialized = false;
	let isUpdatingUrl = false;

	// Redirect authenticated users to app version
	$effect(() => {
		if (browser && authStore.isAuthenticated) {
			goto('/app/boat-listings');
		}
	});

	function readUrlParams() {
		const params = $page.url.searchParams;
		if (params.get('q')) searchQuery = params.get('q') || '';
		if (params.get('minPrice')) filters.minPrice = params.get('minPrice') || '';
		if (params.get('maxPrice')) filters.maxPrice = params.get('maxPrice') || '';
		if (params.get('minLength')) filters.minLength = params.get('minLength') || '';
		if (params.get('maxLength')) filters.maxLength = params.get('maxLength') || '';
		if (params.get('minYear')) filters.minYear = params.get('minYear') || '';
		if (params.get('maxYear')) filters.maxYear = params.get('maxYear') || '';
		if (params.get('make')) filters.make = params.get('make') || '';
		if (params.get('model')) filters.model = params.get('model') || '';
		if (params.get('location')) filters.location = params.get('location') || '';
		if (params.get('condition')) filters.condition = params.get('condition') || '';
		if (params.get('hullMaterial')) filters.hullMaterial = params.get('hullMaterial') || '';
		if (params.get('rigType')) filters.rigType = params.get('rigType') || '';
		if (params.get('sortBy')) filters.sortBy = params.get('sortBy') || 'updated';
		if (params.get('view')) viewMode = (params.get('view') as 'grid' | 'list' | 'map') || 'grid';
	}

	function updateUrlParams() {
		if (isUpdatingUrl) return;
		isUpdatingUrl = true;
		const params = new URLSearchParams();
		if (searchQuery) params.set('q', searchQuery);
		if (filters.minPrice) params.set('minPrice', filters.minPrice);
		if (filters.maxPrice) params.set('maxPrice', filters.maxPrice);
		if (filters.minLength) params.set('minLength', filters.minLength);
		if (filters.maxLength) params.set('maxLength', filters.maxLength);
		if (filters.minYear) params.set('minYear', filters.minYear);
		if (filters.maxYear) params.set('maxYear', filters.maxYear);
		if (filters.make) params.set('make', filters.make);
		if (filters.model) params.set('model', filters.model);
		if (filters.location) params.set('location', filters.location);
		if (filters.condition) params.set('condition', filters.condition);
		if (filters.hullMaterial) params.set('hullMaterial', filters.hullMaterial);
		if (filters.rigType) params.set('rigType', filters.rigType);
		if (filters.sortBy && filters.sortBy !== 'updated') params.set('sortBy', filters.sortBy);
		if (viewMode !== 'grid') params.set('view', viewMode);
		const newUrl = params.toString() ? `?${params.toString()}` : window.location.pathname;
		replaceState(newUrl, {});
		isUpdatingUrl = false;
	}

	// Load initial data and get user location
	$effect(() => {
		if (!hasInitialized && boatStore.boatListings.length === 0) {
			hasInitialized = true;
			readUrlParams();
			getUserLocation();
			performSearch();
		}
	});

	// Update URL when filters change (debounced)
	let urlUpdateTimeout: ReturnType<typeof setTimeout> | null = null;
	$effect(() => {
		const _ = [
			searchQuery, filters.minPrice, filters.maxPrice, filters.minLength, filters.maxLength,
			filters.minYear, filters.maxYear, filters.make, filters.model, filters.location,
			filters.condition, filters.hullMaterial, filters.rigType, filters.sortBy, viewMode
		];
		if (hasInitialized) {
			if (urlUpdateTimeout) clearTimeout(urlUpdateTimeout);
			urlUpdateTimeout = setTimeout(updateUrlParams, 300);
		}
	});

	async function getUserLocation() {
		if ('geolocation' in navigator) {
			try {
				const position = await new Promise<GeolocationPosition>((resolve, reject) => {
					navigator.geolocation.getCurrentPosition(resolve, reject, {
						enableHighAccuracy: true,
						timeout: 10000,
						maximumAge: 300000
					});
				});
				userLocation = { lat: position.coords.latitude, lon: position.coords.longitude };
			} catch (error) {
				logger.warn('Unable to get user location', { error: error instanceof Error ? error.message : String(error) });
			}
		}
	}

	let searchGeneration = 0;

	async function performSearch(page = 1) {
		const thisGeneration = ++searchGeneration;
		isSearching = true;
		try {
			const searchFilters = {
				query: searchQuery || undefined,
				minPrice: filters.minPrice ? parseInt(filters.minPrice) : undefined,
				maxPrice: filters.maxPrice ? parseInt(filters.maxPrice) : undefined,
				minLength: filters.minLength ? parseFloat(filters.minLength) : undefined,
				maxLength: filters.maxLength ? parseFloat(filters.maxLength) : undefined,
				minYear: filters.minYear ? parseInt(filters.minYear) : undefined,
				maxYear: filters.maxYear ? parseInt(filters.maxYear) : undefined,
				make: filters.make || undefined,
				model: filters.model || undefined,
				location: filters.location || undefined,
				hullMaterial: filters.hullMaterial || undefined,
				rigType: filters.rigType || undefined,
				condition: filters.condition || undefined,
				maxDistance: filters.maxDistance ? parseFloat(filters.maxDistance) : undefined,
				latitude: userLocation?.lat,
				longitude: userLocation?.lon,
				sortBy: filters.sortBy,
				sortDirection: filters.sortDirection,
				page,
				pageSize: 20
			};
			const cleanFilters = Object.fromEntries(
				Object.entries(searchFilters).filter(([_, value]) => value !== undefined)
			);
			// Discard stale results if a newer search was triggered
			if (thisGeneration !== searchGeneration) return;
			await boatStore.searchBoatListings(cleanFilters);
		} catch (error) {
			logger.error('Search failed:', error);
		} finally {
			if (thisGeneration === searchGeneration) {
				isSearching = false;
			}
		}
	}

	function clearFilters() {
		filters = {
			minPrice: '', maxPrice: '', minLength: '', maxLength: '',
			minYear: '', maxYear: '', make: '', model: '', location: '',
			hullMaterial: '', rigType: '', condition: '', maxDistance: '',
			sortBy: 'updated', sortDirection: 'desc'
		};
		searchQuery = '';
		performSearch();
	}

	function handleKeyPress(event: KeyboardEvent) {
		if (event.key === 'Enter') performSearch();
	}

	// Track listing view in sessionStorage for soft-gate
	function trackListingView(boatId: string | number) {
		if (!browser) return;
		try {
			const viewed: (string | number)[] = JSON.parse(sessionStorage.getItem('viewed_listings') || '[]');
			if (!viewed.includes(boatId)) {
				viewed.push(boatId);
				sessionStorage.setItem('viewed_listings', JSON.stringify(viewed));
				viewedListingsCount = viewed.length;
				if (viewedListingsCount >= SOFT_GATE_THRESHOLD && !sessionStorage.getItem('soft_gate_dismissed')) {
					showSoftGateBanner = true;
				}
			}
		} catch {
			// Ignore sessionStorage errors
		}
	}

	// Public mode action handlers - show signup instead of performing action
	function handleViewDetails(boat: BoatListing) {
		trackListingView(boat.id);
		goto(`/boat-listings/${boat.id}`);
	}

	function handleFavorite() {
		signupPromptFeature = 'favorites';
		showSignupPrompt = true;
	}

	function handleCompare() {
		signupPromptFeature = 'compare';
		showSignupPrompt = true;
	}

	function handleSaveSearch() {
		signupPromptFeature = 'save';
		showSignupPrompt = true;
	}

	function handleDiscover(boat: BoatListing) {
		goto(`/boats?make=${encodeURIComponent(boat.make || '')}&model=${encodeURIComponent(boat.model || '')}`);
	}

	function handleFilterChange() {
		const state = filterStore.state;
		if (state.search) searchQuery = state.search;
		if (state.priceRange) {
			filters.minPrice = state.priceRange[0] > 0 ? String(state.priceRange[0]) : '';
			filters.maxPrice = state.priceRange[1] < 5000000 ? String(state.priceRange[1]) : '';
		}
		if (state.yearRange) {
			filters.minYear = state.yearRange[0] > 1960 ? String(state.yearRange[0]) : '';
			filters.maxYear = state.yearRange[1] < new Date().getFullYear() ? String(state.yearRange[1]) : '';
		}
		if (state.lengthRange) {
			filters.minLength = state.lengthRange[0] > 20 ? String(state.lengthRange[0]) : '';
			filters.maxLength = state.lengthRange[1] < 80 ? String(state.lengthRange[1]) : '';
		}
		if (state.make && state.make.length > 0) filters.make = state.make[0];
		if (state.condition && state.condition.length > 0) filters.condition = state.condition[0];
		if (state.hullMaterial && state.hullMaterial.length > 0) filters.hullMaterial = state.hullMaterial[0];
		if (state.rigType && state.rigType.length > 0) filters.rigType = state.rigType[0];
		performSearch();
	}

	// Count active filters for badge display
	let activeFilterCount = $derived.by(() => {
		let count = 0;
		if (filters.minPrice || filters.maxPrice) count++;
		if (filters.minLength || filters.maxLength) count++;
		if (filters.minYear || filters.maxYear) count++;
		if (filters.make) count++;
		if (filters.location) count++;
		if (filters.hullMaterial) count++;
		if (filters.rigType) count++;
		if (filters.condition) count++;
		if (filters.maxDistance) count++;
		return count;
	});

	const sortOptions = [
		{ value: 'updated', label: 'Recently Updated' },
		{ value: 'newest', label: 'Newest Listed' },
		{ value: 'price', label: 'Price' },
		{ value: 'year', label: 'Year' },
		{ value: 'length', label: 'Length' },
		{ value: 'dealScore', label: 'Deal Score' }
	];
</script>

<svelte:head>
	<title>Boats For Sale — SailNexus</title>
	<meta name="description" content="Browse thousands of sailboats for sale. Search by make, model, year, price and more." />
</svelte:head>

<div class="min-h-screen bg-gradient-to-br from-slate-50 via-blue-50 to-cyan-50 dark:from-slate-900 dark:via-slate-800 dark:to-ocean-900">
	<!-- Hero Header Section -->
	<div class="bg-gradient-to-r from-ocean-50 via-aqua-50/50 to-ocean-50 dark:from-ocean-800 dark:via-aqua-800 dark:to-coral-800 border-b border-ocean-100 dark:border-transparent relative overflow-hidden">
		<div class="absolute inset-0 bg-wave-pattern opacity-20 hidden dark:block"></div>
		<div class="container-wide py-12 lg:py-16 relative z-10">
			<div class="text-center mb-8">
				<div class="inline-flex items-center gap-3 mb-6">
					<div class="w-16 h-16 bg-ocean-100 dark:bg-white/20 rounded-2xl flex items-center justify-center backdrop-blur-sm border border-ocean-200 dark:border-white/30">
						<Ship class="w-8 h-8 text-ocean-600 dark:text-white" />
					</div>
					<div class="text-left">
						<h1 class="text-4xl md:text-5xl font-bold text-neutral-900 dark:text-white dark:drop-shadow-lg">Boats For Sale</h1>
						<p class="text-lg text-neutral-600 dark:text-white/90">Browse <span class="font-bold text-neutral-900 dark:text-white">{boatStore.searchResult?.totalCount?.toLocaleString() || 0}</span> listings</p>
					</div>
				</div>
			</div>
			<div class="flex flex-wrap justify-center gap-4 mt-8">
				<Button
					onclick={() => goto('/boats')}
					class="bg-white border border-neutral-200 text-neutral-700 hover:bg-neutral-50 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 px-8 py-4 text-lg font-semibold shadow-sm dark:shadow-xl"
				>
					<Compass class="w-5 h-5 mr-3" />Browse Models
				</Button>
				<Button
					onclick={() => showFilters = !showFilters}
					class="bg-white border border-neutral-200 text-neutral-700 hover:bg-neutral-50 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 px-8 py-4 text-lg font-semibold shadow-sm dark:shadow-xl"
				>
					<SlidersHorizontal class="w-5 h-5 mr-3" />Smart Filters
					{#if activeFilterCount > 0}<Badge class="ml-3 bg-coral-500 text-white border-0">{activeFilterCount}</Badge>{/if}
				</Button>
				<Button href="/register" class="bg-ocean-600 text-white hover:bg-ocean-700 px-8 py-4 text-lg font-semibold shadow-lg">
					<UserPlus class="w-5 h-5 mr-3" />Create Free Account
				</Button>
			</div>
		</div>
	</div>

	<!-- Main Content Area -->
	<div class="container-wide py-8 lg:py-12 -mt-8 relative z-10">
		<!-- Search & Controls Card -->
		<div class="bg-white/90 dark:bg-slate-800/90 backdrop-blur-md rounded-2xl border border-ocean-200/50 dark:border-ocean-700/50 p-6 mb-6 shadow-xl">
			<div class="flex flex-col xl:flex-row gap-4 items-stretch">
				<div class="flex-1 flex items-center gap-3">
					<div class="flex-1 relative">
						<Search class="w-5 h-5 absolute left-4 top-1/2 -translate-y-1/2 text-muted-foreground pointer-events-none" />
						<input
							bind:value={searchQuery}
							onkeypress={handleKeyPress}
							placeholder="Search by make, model, location, or features..."
							class="w-full pl-12 pr-4 py-3.5 text-base border-2 border-ocean-200 dark:border-ocean-700 hover:border-ocean-400 focus:border-ocean-500 focus:ring-2 focus:ring-ocean-500/20 transition-all duration-200 rounded-xl bg-white dark:bg-slate-800"
						/>
					</div>
					{#if searchQuery}
						<button type="button"
							onclick={() => { searchQuery = ''; performSearch(); }}
							class="p-2.5 text-muted-foreground hover:text-foreground rounded-lg hover:bg-muted"
						>
							<X class="w-5 h-5" />
						</button>
					{/if}
					<button type="button" onclick={() => performSearch()} disabled={isSearching} class="btn btn-primary px-6 py-3 rounded-xl bg-ocean-600 hover:bg-ocean-700 text-white font-semibold shadow-md">
						{#if isSearching}<RefreshCw class="w-5 h-5 animate-spin" />{:else}Search{/if}
					</button>
				</div>
				<div class="flex items-center gap-1 bg-slate-100 dark:bg-slate-700 p-1 rounded-xl border border-slate-200 dark:border-slate-600">
					<button type="button" onclick={() => viewMode = 'grid'} aria-label="Grid view" aria-pressed={viewMode === 'grid'} class="p-2.5 rounded-lg {viewMode === 'grid' ? 'bg-white dark:bg-slate-600 text-ocean-600 dark:text-ocean-400 shadow-sm' : 'text-muted-foreground hover:bg-white/50 dark:hover:bg-slate-600/50'}"><Grid3X3 class="w-5 h-5" /></button>
					<button type="button" onclick={() => viewMode = 'list'} aria-label="List view" aria-pressed={viewMode === 'list'} class="p-2.5 rounded-lg {viewMode === 'list' ? 'bg-white dark:bg-slate-600 text-ocean-600 dark:text-ocean-400 shadow-sm' : 'text-muted-foreground hover:bg-white/50 dark:hover:bg-slate-600/50'}"><List class="w-5 h-5" /></button>
					<button type="button" onclick={() => viewMode = 'map'} aria-label="Map view" aria-pressed={viewMode === 'map'} class="p-2.5 rounded-lg {viewMode === 'map' ? 'bg-white dark:bg-slate-600 text-ocean-600 dark:text-ocean-400 shadow-sm' : 'text-muted-foreground hover:bg-white/50 dark:hover:bg-slate-600/50'}"><Map class="w-5 h-5" /></button>
				</div>
			</div>
		</div>

		<!-- Filter Sidebar + Results -->
		<div class="flex gap-6">
			<!-- Left Sidebar -->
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
					<Button href="/register" class="w-full bg-white text-ocean-700 hover:bg-ocean-50 font-semibold">Sign Up Free</Button>
				</div>
				<div class="sticky top-24 max-h-[calc(100vh-120px)] overflow-y-auto">
					<FilterPanel mode="listings" open={true} onFilterChange={handleFilterChange} />
				</div>
			</div>

			<!-- Mobile Filters Sidebar -->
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
						<div class="p-4 space-y-4">
							<div class="flex items-center justify-between">
								<h3 class="font-semibold">Filters</h3>
								<button type="button" onclick={() => showFilters = false} aria-label="Close filters" class="p-2 hover:bg-accent rounded-lg"><X class="w-5 h-5" /></button>
							</div>
							<FilterPanel mode="listings" open={showFilters} onFilterChange={handleFilterChange} onclose={() => showFilters = false} />
						</div>
					</div>
				</div>
			{/if}

			<!-- Results Section -->
			<div class="flex-1 min-w-0">
				<!-- Results Header Card -->
				<div class="bg-white/80 dark:bg-slate-800/80 backdrop-blur-md rounded-2xl border border-ocean-200/50 dark:border-ocean-700/50 p-6 mb-6 shadow-lg">
					<div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
						<div>
							<h2 class="text-2xl font-bold bg-gradient-to-r from-ocean-600 to-aqua-600 bg-clip-text text-transparent">
								{#if boatStore.searchResult}{boatStore.searchResult.totalCount.toLocaleString()} Listings Found{:else}Search Results{/if}
							</h2>
							{#if boatStore.searchResult}<p class="text-muted-foreground mt-1">Showing page {boatStore.searchResult.currentPage} of {boatStore.searchResult.totalPages}</p>{/if}
						</div>
						<div class="flex items-center gap-3">
							<span class="text-sm text-muted-foreground whitespace-nowrap">Sort by:</span>
							<Select bind:value={filters.sortBy} onchange={(value) => { filters.sortBy = String(value || ''); performSearch(); }} options={sortOptions} size="sm" />
							<Button onclick={() => { filters.sortDirection = filters.sortDirection === 'asc' ? 'desc' : 'asc'; performSearch(); }} variant="outline" size="icon" class="rounded-xl">
								{filters.sortDirection === 'asc' ? '↑' : '↓'}
							</Button>
						</div>
					</div>
				</div>

				<!-- Loading State -->
				{#if boatStore.loading}
					<div class="grid grid-cols-1 sm:grid-cols-[repeat(auto-fill,minmax(340px,1fr))] gap-6 lg:gap-8">
						{#each Array(12) as _, i}
							<div class="bg-white dark:bg-slate-800 rounded-2xl overflow-hidden border border-ocean-200/30 shadow-lg animate-pulse" style="animation-delay: {i * 50}ms;">
								<div class="aspect-boat bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-900 dark:to-aqua-900"></div>
								<div class="p-5 space-y-4">
									<div class="h-6 bg-ocean-100 dark:bg-ocean-800 rounded-lg w-3/4"></div>
									<div class="h-4 bg-ocean-100/50 dark:bg-ocean-800/50 rounded-lg w-1/2"></div>
									<div class="grid grid-cols-3 gap-2">
										<div class="h-8 bg-ocean-100/30 dark:bg-ocean-800/30 rounded-lg"></div>
										<div class="h-8 bg-ocean-100/30 dark:bg-ocean-800/30 rounded-lg"></div>
										<div class="h-8 bg-ocean-100/30 dark:bg-ocean-800/30 rounded-lg"></div>
									</div>
								</div>
							</div>
						{/each}
					</div>

				<!-- Results Grid/List/Map -->
				{:else if boatStore.boatListings.length > 0}
					{#if viewMode === 'map'}
						<div class="rounded-2xl overflow-hidden border border-ocean-200/50 dark:border-ocean-700/50 shadow-xl">
							<InteractiveMap
								boats={boatStore.boatListings}
								{selectedBoat}
								onBoatSelect={(boat) => selectedBoat = boat}
								onBoatHover={(boat) => selectedBoat = boat}
								height="600px"
								showControls={true}
								clustered={true}
							/>
						</div>
					{:else}
						<div class="{viewMode === 'grid' ? 'grid grid-cols-1 sm:grid-cols-[repeat(auto-fill,minmax(340px,1fr))] gap-6 lg:gap-8' : 'space-y-4'}">
							{#each boatStore.boatListings as boat, index (boat.id ?? `boat-${index}`)}
								<div in:scale={{ duration: 300, delay: index * 50, easing: cubicOut }}>
									<BoatCard
										{boat}
										{viewMode}
										animationDelay={index}
										detailHref={`/boat-listings/${boat.id}`}
										onDetail={() => handleViewDetails(boat)}
										onFavorite={handleFavorite}
										onCompare={handleCompare}
										onDiscover={() => handleDiscover(boat)}
										isFavorite={false}
										isSelected={false}
										showLocationIntelligence={true}
										userLatitude={userLocation?.lat}
										userLongitude={userLocation?.lon}
										locationScore={locationScoresByBoatId[boat.id]}
									/>
								</div>
							{/each}
						</div>
					{/if}

					<!-- Pagination -->
					{#if boatStore.searchResult && boatStore.searchResult.totalPages > 1}
						{@const currentPage = boatStore.searchResult.currentPage}
						{@const totalPages = boatStore.searchResult.totalPages}
						{@const startPage = Math.max(1, Math.min(totalPages - 6, currentPage - 3))}
						<div class="mt-10 flex flex-col items-center gap-4">
							<nav class="flex items-center gap-2 bg-white/80 dark:bg-slate-800/80 backdrop-blur-md px-4 py-3 rounded-2xl border border-ocean-200/50 dark:border-ocean-700/50 shadow-lg">
								<Button onclick={() => { boatStore.updateFilters({ page: currentPage - 1 }); performSearch(currentPage - 1); }} disabled={currentPage <= 1} variant="outline" class="rounded-xl">Previous</Button>
								{#each Array(Math.min(7, totalPages)) as _, i}
									{@const pageNum = startPage + i}
									{#if pageNum <= totalPages}
										<Button onclick={() => { boatStore.updateFilters({ page: pageNum }); performSearch(pageNum); }} variant={currentPage === pageNum ? 'primary' : 'outline'} class="w-10 h-10 rounded-xl">{pageNum}</Button>
									{/if}
								{/each}
								<Button onclick={() => { boatStore.updateFilters({ page: currentPage + 1 }); performSearch(currentPage + 1); }} disabled={currentPage >= totalPages} variant="outline" class="rounded-xl">Next</Button>
							</nav>
							<p class="text-sm text-muted-foreground">Showing {((currentPage - 1) * (boatStore.searchResult?.pageSize ?? 20)) + 1} to {Math.min(currentPage * (boatStore.searchResult?.pageSize ?? 20), boatStore.searchResult.totalCount)} of {boatStore.searchResult.totalCount.toLocaleString()} listings</p>
						</div>
					{/if}

				<!-- Empty State -->
				{:else}
					<div class="relative py-16 px-8">
						<div class="absolute inset-0 bg-gradient-to-br from-ocean-50 via-aqua-50 to-coral-50 dark:from-ocean-950 dark:via-aqua-950 dark:to-coral-950 rounded-3xl overflow-hidden">
							<div class="absolute inset-0 bg-wave-pattern opacity-30"></div>
							<div class="absolute inset-0 bg-gradient-to-t from-white/80 dark:from-slate-900/80 to-transparent"></div>
						</div>
						<div class="relative text-center">
							<div class="mx-auto w-24 h-24 bg-gradient-to-br from-ocean-400 to-aqua-500 rounded-3xl flex items-center justify-center mb-8 shadow-ocean-lg">
								<Anchor class="w-12 h-12 text-white" />
							</div>
							<h3 class="text-3xl font-bold bg-gradient-to-r from-ocean-600 to-aqua-600 bg-clip-text text-transparent mb-4">No Boats Found</h3>
							<p class="text-lg text-muted-foreground mb-8 max-w-md mx-auto">We couldn't find any listings matching your criteria. Try adjusting your filters.</p>
							<div class="flex flex-wrap justify-center gap-4">
								<Button onclick={clearFilters} variant="outline" class="px-8 py-3 rounded-xl border-2"><RefreshCw class="w-5 h-5 mr-2" />Clear All Filters</Button>
								<Button onclick={() => goto('/boats')} class="px-8 py-3 rounded-xl bg-gradient-to-r from-ocean-600 to-aqua-600 text-white"><Compass class="w-5 h-5 mr-2" />Browse Boat Models</Button>
							</div>
						</div>
					</div>
				{/if}
			</div>
		</div>
	</div>

	<!-- Trust Indicators -->
	<TrustIndicators variant="footer" totalListings={boatStore.searchResult?.totalCount} />

	<!-- Bottom CTA -->
	<div class="bg-gradient-to-r from-ocean-50 via-aqua-50 to-ocean-50 dark:from-ocean-800 dark:via-aqua-800 dark:to-coral-800 border-t border-ocean-100 dark:border-transparent py-12">
		<div class="max-w-4xl mx-auto text-center px-4">
			<h2 class="text-3xl font-bold mb-4 text-neutral-900 dark:text-white">Ready to Find Your Dream Boat?</h2>
			<p class="text-lg text-neutral-600 dark:text-white/80 mb-6">Create a free account to save favorites, compare boats, and get price alerts.</p>
			<div class="flex justify-center gap-4">
				<Button href="/register" class="bg-ocean-600 text-white hover:bg-ocean-700 px-8 py-3 shadow-lg">Create Free Account</Button>
				<Button href="/login" variant="outline" class="border-neutral-300 text-neutral-700 hover:bg-neutral-50 dark:border-white dark:text-white dark:hover:bg-white/10 px-8 py-3">Sign In</Button>
			</div>
		</div>
	</div>
</div>

<!-- Soft-gate banner after viewing threshold -->
{#if showSoftGateBanner && !softGateDismissed}
	<SoftGateBanner {viewedListingsCount} onDismiss={dismissSoftGate} />
{/if}

<SignupPrompt feature={signupPromptFeature} variant="modal" tier="free" isOpen={showSignupPrompt} onClose={() => showSignupPrompt = false} />
