<script lang="ts">
	import { pageEntrance } from '$lib/actions/pageEntrance';
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { apiService, type BoatSearchRequest, type PagedResult } from '$lib/services/apiService';
	import type { Boat } from '$lib/types/boat';
	import { formatPriceCompact } from '$lib/utils/boat';
	import { authStore } from '$lib/stores/authStore.svelte';
	import {
		Search,
		ChevronUp,
		ChevronDown,
		RefreshCw,
		Sailboat,
		ArrowUpDown,
		Filter,
		X,
		ChevronLeft,
		ChevronRight
	} from '@lucide/svelte';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import Select from '$lib/components/ui/Select.svelte';
	import BoatDetailModal from './sections/BoatDetailModal.svelte';

	// Data state
	let boats = $state<Boat[]>([]);
	let loading = $state(true);
	let error = $state<string | null>(null);
	let totalCount = $state(0);
	let currentPage = $state(1);
	let totalPages = $state(1);
	const pageSize = 25;

	let searchQuery = $state('');
	let selectedMake = $state('');
	let selectedHullType = $state('');
	let selectedRigType = $state('');
	let showFilters = $state(false);
	let minLength = $state('');
	let maxLength = $state('');
	let minYear = $state('');
	let maxYear = $state('');

	let sortBy = $state('make');
	let sortDirection = $state<'asc' | 'desc'>('asc');

	// Derived data
	let makes = $state<string[]>([]);
	let hullTypes = $state<string[]>([]);
	let rigTypes = $state<string[]>([]);

	// Selected boat for detail view
	let selectedBoat = $state<Boat | null>(null);

	onMount(async () => {
		let attempts = 0;
		while (!authStore.isReady && attempts < 50) {
			await new Promise(resolve => setTimeout(resolve, 100));
			attempts++;
		}
		if (!authStore.isAuthenticated) return;

		await loadSpecifications();
		await loadFilterOptions();
	});

	async function loadSpecifications() {
		loading = true;
		error = null;

		try {
			const request: BoatSearchRequest = {
				page: currentPage,
				pageSize,
				sortBy,
				sortDirection,
			};

			if (searchQuery.trim()) {
				request.query = searchQuery.trim();
			}
			if (selectedMake) {
				request.makes = [selectedMake];
			}
			if (selectedHullType) {
				request.hullTypes = [selectedHullType];
			}
			if (selectedRigType) {
				request.rigTypes = [selectedRigType];
			}
			if (minLength) {
				request.minLength = parseFloat(minLength);
			}
			if (maxLength) {
				request.maxLength = parseFloat(maxLength);
			}
			if (minYear) {
				request.minYear = parseInt(minYear);
			}
			if (maxYear) {
				request.maxYear = parseInt(maxYear);
			}

			const response = await apiService.searchBoats(request);

			if (response.success && response.data) {
				const pagedData = response.data as PagedResult<Boat>;
				boats = pagedData.items || [];
				totalCount = pagedData.totalCount || 0;
				const ps = pagedData.pageSize || pageSize;
				totalPages = Math.max(1, Math.ceil(totalCount / ps));
			} else {
				boats = [];
				totalCount = 0;
				totalPages = 1;
			}
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to load specifications';
			boats = [];
		} finally {
			loading = false;
		}
	}

	async function loadFilterOptions() {
		try {
			// Load all boats with a large page to extract unique makes/hull types/rig types
			const response = await apiService.searchBoats({ pageSize: 500, sortBy: 'make', sortDirection: 'asc' });
			if (response.success && response.data) {
				const allBoats = (response.data as PagedResult<Boat>).items || [];
				makes = [...new Set(allBoats.map(b => b.make).filter(Boolean))].sort();
				hullTypes = [...new Set(allBoats.map(b => b.hullType).filter((v): v is string => !!v))].sort();
				rigTypes = [...new Set(allBoats.map(b => b.rigType).filter((v): v is string => !!v))].sort();
			}
		} catch {
			// Filter options are non-critical, silently ignore
		}
	}

	function handleSort(column: string) {
		if (sortBy === column) {
			sortDirection = sortDirection === 'asc' ? 'desc' : 'asc';
		} else {
			sortBy = column;
			sortDirection = 'asc';
		}
		currentPage = 1;
		loadSpecifications();
	}

	function handleSearch() {
		currentPage = 1;
		loadSpecifications();
	}

	function handleFilterChange() {
		currentPage = 1;
		loadSpecifications();
	}

	function clearFilters() {
		searchQuery = '';
		selectedMake = '';
		selectedHullType = '';
		selectedRigType = '';
		minLength = '';
		maxLength = '';
		minYear = '';
		maxYear = '';
		currentPage = 1;
		loadSpecifications();
	}

	function goToPage(page: number) {
		if (page < 1 || page > totalPages) return;
		currentPage = page;
		loadSpecifications();
	}

	function viewBoatDetail(boat: Boat) {
		selectedBoat = boat;
	}

	function closeDetail() {
		selectedBoat = null;
	}

	function navigateToBoat(boatId: number) {
		goto(`/app/boats/${boatId}`);
	}

	let hasActiveFilters = $derived(
		!!selectedMake || !!selectedHullType || !!selectedRigType ||
		!!minLength || !!maxLength || !!minYear || !!maxYear
	);

	function formatLength(length: number | undefined | null): string {
		if (length == null) return '--';
		return `${length.toFixed(1)}'`;
	}

	function formatYearRange(introduced: number | undefined | null, discontinued: number | undefined | null): string {
		if (!introduced && !discontinued) return '--';
		if (introduced && discontinued) return `${introduced}-${discontinued}`;
		if (introduced) return `${introduced}-present`;
		return `?-${discontinued}`;
	}
</script>

<svelte:head>
	<title>Specifications Browser — SailNexus</title>
</svelte:head>

<div data-testid="specifications-page" class="container-wide py-8 flex-1" use:pageEntrance>
	<!-- Page Header -->
	<div class="mb-8">
		<div class="flex flex-col sm:flex-row sm:items-center justify-between">
			<div>
				<h1 class="text-3xl font-bold text-neutral-900 dark:text-white mb-2">
					Specifications Browser
				</h1>
				<p class="text-neutral-600 dark:text-neutral-300">
					Browse and compare detailed sailboat specifications across {totalCount.toLocaleString()} models
				</p>
			</div>
			<div class="mt-4 sm:mt-0 flex items-center space-x-2">
				<Button
					onclick={() => showFilters = !showFilters}
					variant="outline"
					size="sm"
				>
					<Filter class="w-4 h-4 mr-2" />
					Filters
					{#if hasActiveFilters}
						<span class="ml-1.5 inline-flex items-center justify-center w-5 h-5 text-xs bg-ocean-600 text-white rounded-full">!</span>
					{/if}
				</Button>
				<Button
					onclick={() => loadSpecifications()}
					variant="outline"
					size="sm"
					disabled={loading}
				>
					<RefreshCw class="w-4 h-4 {loading ? 'animate-spin' : ''}" />
				</Button>
			</div>
		</div>
	</div>

	<!-- Search Bar -->
	<div class="mb-6">
		<div class="relative">
			<Search class="absolute left-3 top-1/2 -translate-y-1/2 w-5 h-5 text-neutral-400" />
			<input
				type="text"
				bind:value={searchQuery}
				onkeydown={(e) => { if (e.key === 'Enter') handleSearch(); }}
				placeholder="Search by make, model, or designer..."
				class="w-full pl-10 pr-20 py-3 bg-white dark:bg-neutral-800 border border-neutral-300 dark:border-neutral-600 rounded-lg text-neutral-900 dark:text-white placeholder-neutral-400 focus:ring-2 focus:ring-ocean-500 focus:border-ocean-500 transition-colors"
			/>
			<button type="button"
				onclick={handleSearch}
				class="absolute right-2 top-1/2 -translate-y-1/2 px-4 py-1.5 bg-ocean-600 hover:bg-ocean-700 text-white text-sm font-medium rounded-md transition-colors"
			>
				Search
			</button>
		</div>
	</div>

	<!-- Filters Panel -->
	{#if showFilters}
		<div class="mb-6 bg-neutral-50 dark:bg-neutral-900 rounded-lg p-6 border border-neutral-200 dark:border-neutral-700">
			<div class="flex items-center justify-between mb-4">
				<h3 class="text-sm font-semibold text-neutral-900 dark:text-white">Filters</h3>
				{#if hasActiveFilters}
					<button type="button" onclick={clearFilters} class="text-xs text-ocean-600 hover:text-ocean-700 dark:text-ocean-400 flex items-center">
						<X class="w-3 h-3 mr-1" />
						Clear All
					</button>
				{/if}
			</div>
			<div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
				<Select
					bind:value={selectedMake}
					onchange={() => handleFilterChange()}
					options={[{ value: '', label: 'All Makes' }, ...makes.map(m => ({ value: m, label: m }))]}
					placeholder="All Makes"
					label="Make"
					size="sm"
					clearable
				/>
				<Select
					bind:value={selectedHullType}
					onchange={() => handleFilterChange()}
					options={[{ value: '', label: 'All Hull Types' }, ...hullTypes.map(h => ({ value: h, label: h }))]}
					placeholder="All Hull Types"
					label="Hull Type"
					size="sm"
					clearable
				/>
				<Select
					bind:value={selectedRigType}
					onchange={() => handleFilterChange()}
					options={[{ value: '', label: 'All Rig Types' }, ...rigTypes.map(r => ({ value: r, label: r }))]}
					placeholder="All Rig Types"
					label="Rig Type"
					size="sm"
					clearable
				/>
				<div>
					<!-- svelte-ignore a11y_label_has_associated_control -->
					<label class="block text-xs font-medium text-neutral-700 dark:text-neutral-300 mb-1">Length Range (ft)</label>
					<div class="flex items-center space-x-2">
						<input
							type="number"
							bind:value={minLength}
							onchange={() => handleFilterChange()}
							placeholder="Min"
							class="w-full px-2 py-1.5 text-sm border border-neutral-300 dark:border-neutral-600 rounded bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white"
						/>
						<span class="text-neutral-400">-</span>
						<input
							type="number"
							bind:value={maxLength}
							onchange={() => handleFilterChange()}
							placeholder="Max"
							class="w-full px-2 py-1.5 text-sm border border-neutral-300 dark:border-neutral-600 rounded bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white"
						/>
					</div>
				</div>
				<div>
					<!-- svelte-ignore a11y_label_has_associated_control -->
					<label class="block text-xs font-medium text-neutral-700 dark:text-neutral-300 mb-1">Year Range</label>
					<div class="flex items-center space-x-2">
						<input
							type="number"
							bind:value={minYear}
							onchange={() => handleFilterChange()}
							placeholder="From"
							class="w-full px-2 py-1.5 text-sm border border-neutral-300 dark:border-neutral-600 rounded bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white"
						/>
						<span class="text-neutral-400">-</span>
						<input
							type="number"
							bind:value={maxYear}
							onchange={() => handleFilterChange()}
							placeholder="To"
							class="w-full px-2 py-1.5 text-sm border border-neutral-300 dark:border-neutral-600 rounded bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white"
						/>
					</div>
				</div>
			</div>
		</div>
	{/if}

	<!-- Results Summary -->
	<div class="flex items-center justify-between mb-4">
		<p class="text-sm text-neutral-600 dark:text-neutral-400">
			{#if loading}
				Loading...
			{:else}
				Showing {boats.length} of {totalCount.toLocaleString()} models
				{#if hasActiveFilters || searchQuery}
					<span class="text-ocean-600 dark:text-ocean-400">(filtered)</span>
				{/if}
			{/if}
		</p>
		<div class="text-sm text-neutral-500 dark:text-neutral-400">
			Page {currentPage} of {totalPages}
		</div>
	</div>

	<!-- Loading State -->
	{#if loading && boats.length === 0}
		<div class="flex justify-center py-16">
			<LoadingSpinner size="lg" />
		</div>

	<!-- Error State -->
	{:else if error}
		<div class="bg-red-50 dark:bg-red-900/20 rounded-lg p-8 text-center border border-red-200 dark:border-red-800/30">
			<p class="text-red-800 dark:text-red-200 font-medium mb-4">{error}</p>
			<Button onclick={() => loadSpecifications()} variant="outline">
				<RefreshCw class="w-4 h-4 mr-2" />
				Retry
			</Button>
		</div>

	<!-- Empty State -->
	{:else if boats.length === 0}
		<div class="text-center py-16">
			<Sailboat class="w-16 h-16 text-neutral-400 mx-auto mb-4" />
			<h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-2">No Models Found</h3>
			<p class="text-neutral-600 dark:text-neutral-400 max-w-md mx-auto mb-6">
				{#if hasActiveFilters || searchQuery}
					No models match your current filters. Try adjusting your search criteria.
				{:else}
					No boat models are available yet. Models are created when scraped listings are processed.
				{/if}
			</p>
			{#if hasActiveFilters || searchQuery}
				<Button onclick={clearFilters} variant="outline">
					<X class="w-4 h-4 mr-2" />
					Clear Filters
				</Button>
			{/if}
		</div>

	<!-- Data Table -->
	{:else}
		<div class="bg-white dark:bg-neutral-800 rounded-lg border border-neutral-200 dark:border-neutral-700 overflow-hidden shadow-sm">
			<div class="overflow-x-auto">
				<table class="w-full">
					<thead>
						<tr class="bg-neutral-50 dark:bg-neutral-900 border-b border-neutral-200 dark:border-neutral-700">
							<th class="text-left">
								<button type="button" onclick={() => handleSort('make')} class="flex items-center space-x-1 px-4 py-3 text-xs font-semibold text-neutral-600 dark:text-neutral-300 uppercase tracking-wider hover:text-neutral-900 dark:hover:text-white transition-colors w-full">
									<span>Make</span>
									{#if sortBy === 'make'}
										{#if sortDirection === 'asc'}<ChevronUp class="w-3.5 h-3.5" />{:else}<ChevronDown class="w-3.5 h-3.5" />{/if}
									{:else}
										<ArrowUpDown class="w-3.5 h-3.5 text-neutral-400" />
									{/if}
								</button>
							</th>
							<th class="text-left">
								<button type="button" onclick={() => handleSort('model')} class="flex items-center space-x-1 px-4 py-3 text-xs font-semibold text-neutral-600 dark:text-neutral-300 uppercase tracking-wider hover:text-neutral-900 dark:hover:text-white transition-colors w-full">
									<span>Model</span>
									{#if sortBy === 'model'}
										{#if sortDirection === 'asc'}<ChevronUp class="w-3.5 h-3.5" />{:else}<ChevronDown class="w-3.5 h-3.5" />{/if}
									{:else}
										<ArrowUpDown class="w-3.5 h-3.5 text-neutral-400" />
									{/if}
								</button>
							</th>
							<th class="text-left hidden md:table-cell">
								<button type="button" onclick={() => handleSort('year')} class="flex items-center space-x-1 px-4 py-3 text-xs font-semibold text-neutral-600 dark:text-neutral-300 uppercase tracking-wider hover:text-neutral-900 dark:hover:text-white transition-colors w-full">
									<span>Years</span>
									{#if sortBy === 'year'}
										{#if sortDirection === 'asc'}<ChevronUp class="w-3.5 h-3.5" />{:else}<ChevronDown class="w-3.5 h-3.5" />{/if}
									{:else}
										<ArrowUpDown class="w-3.5 h-3.5 text-neutral-400" />
									{/if}
								</button>
							</th>
							<th class="text-left hidden lg:table-cell">
								<button type="button" onclick={() => handleSort('length')} class="flex items-center space-x-1 px-4 py-3 text-xs font-semibold text-neutral-600 dark:text-neutral-300 uppercase tracking-wider hover:text-neutral-900 dark:hover:text-white transition-colors w-full">
									<span>Length</span>
									{#if sortBy === 'length'}
										{#if sortDirection === 'asc'}<ChevronUp class="w-3.5 h-3.5" />{:else}<ChevronDown class="w-3.5 h-3.5" />{/if}
									{:else}
										<ArrowUpDown class="w-3.5 h-3.5 text-neutral-400" />
									{/if}
								</button>
							</th>
							<th class="text-left hidden lg:table-cell">
								<span class="px-4 py-3 text-xs font-semibold text-neutral-600 dark:text-neutral-300 uppercase tracking-wider">Hull / Rig</span>
							</th>
							<th class="text-right">
								<button type="button" onclick={() => handleSort('averageListingPrice')} class="flex items-center justify-end space-x-1 px-4 py-3 text-xs font-semibold text-neutral-600 dark:text-neutral-300 uppercase tracking-wider hover:text-neutral-900 dark:hover:text-white transition-colors w-full">
									<span>Avg Price</span>
									{#if sortBy === 'averageListingPrice'}
										{#if sortDirection === 'asc'}<ChevronUp class="w-3.5 h-3.5" />{:else}<ChevronDown class="w-3.5 h-3.5" />{/if}
									{:else}
										<ArrowUpDown class="w-3.5 h-3.5 text-neutral-400" />
									{/if}
								</button>
							</th>
							<th class="text-right">
								<button type="button" onclick={() => handleSort('listingCount')} class="flex items-center justify-end space-x-1 px-4 py-3 text-xs font-semibold text-neutral-600 dark:text-neutral-300 uppercase tracking-wider hover:text-neutral-900 dark:hover:text-white transition-colors w-full">
									<span>Listings</span>
									{#if sortBy === 'listingCount'}
										{#if sortDirection === 'asc'}<ChevronUp class="w-3.5 h-3.5" />{:else}<ChevronDown class="w-3.5 h-3.5" />{/if}
									{:else}
										<ArrowUpDown class="w-3.5 h-3.5 text-neutral-400" />
									{/if}
								</button>
							</th>
						</tr>
					</thead>
					<tbody class="divide-y divide-neutral-200 dark:divide-neutral-700">
						{#each boats as boat (boat.id)}
							<tr
								onclick={() => viewBoatDetail(boat)}
								class="hover:bg-neutral-50 dark:hover:bg-neutral-750 cursor-pointer transition-colors duration-150"
							>
								<td class="px-4 py-3">
									<div class="flex items-center space-x-3">
										{#if boat.primaryImageUrl}
											<img
												src={boat.primaryImageUrl}
												alt="{boat.make} {boat.model}"
												class="w-10 h-10 rounded-md object-cover border border-neutral-200 dark:border-neutral-600"
											/>
										{:else}
											<div class="w-10 h-10 rounded-md bg-gradient-to-br from-ocean-100 to-ocean-200 dark:from-ocean-900 dark:to-ocean-800 flex items-center justify-center">
												<Sailboat class="w-5 h-5 text-ocean-600 dark:text-ocean-300" />
											</div>
										{/if}
										<span class="font-medium text-neutral-900 dark:text-white">{boat.make}</span>
									</div>
								</td>
								<td class="px-4 py-3">
									<span class="text-neutral-900 dark:text-white">{boat.model}</span>
									{#if boat.alternateName}
										<span class="text-xs text-neutral-500 dark:text-neutral-400 ml-1">({boat.alternateName})</span>
									{/if}
								</td>
								<td class="px-4 py-3 hidden md:table-cell">
									<span class="text-sm text-neutral-600 dark:text-neutral-300">{formatYearRange(boat.yearIntroduced, boat.yearDiscontinued)}</span>
								</td>
								<td class="px-4 py-3 hidden lg:table-cell">
									<span class="text-sm text-neutral-600 dark:text-neutral-300">{formatLength(boat.lengthOverall)}</span>
								</td>
								<td class="px-4 py-3 hidden lg:table-cell">
									<div class="flex flex-wrap gap-1">
										{#if boat.hullType}
											<span class="inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-blue-100 text-blue-800 dark:bg-blue-900/30 dark:text-blue-300">
												{boat.hullType}
											</span>
										{/if}
										{#if boat.rigType}
											<span class="inline-flex items-center px-2 py-0.5 rounded text-xs font-medium bg-purple-100 text-purple-800 dark:bg-purple-900/30 dark:text-purple-300">
												{boat.rigType}
											</span>
										{/if}
									</div>
								</td>
								<td class="px-4 py-3 text-right">
									<span class="text-sm font-medium text-neutral-900 dark:text-white">
										{formatPriceCompact(boat.averageListingPrice)}
									</span>
								</td>
								<td class="px-4 py-3 text-right">
									{#if boat.listingCount > 0}
										<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium bg-green-100 text-green-800 dark:bg-green-900/30 dark:text-green-300">
											{boat.listingCount}
										</span>
									{:else}
										<span class="text-xs text-neutral-400">0</span>
									{/if}
								</td>
							</tr>
						{/each}
					</tbody>
				</table>
			</div>

			<!-- Pagination -->
			{#if totalPages > 1}
				<div class="flex items-center justify-between px-4 py-3 border-t border-neutral-200 dark:border-neutral-700 bg-neutral-50 dark:bg-neutral-900">
					<div class="flex items-center space-x-2">
						<Button
							onclick={() => goToPage(currentPage - 1)}
							disabled={currentPage <= 1}
							variant="outline"
							size="sm"
						>
							<ChevronLeft class="w-4 h-4" />
						</Button>
						{#each Array.from({ length: Math.min(5, totalPages) }, (_, i) => {
							const start = Math.max(1, Math.min(currentPage - 2, totalPages - 4));
							return start + i;
						}).filter(p => p >= 1 && p <= totalPages) as page}
							<button type="button"
								onclick={() => goToPage(page)}
								class="px-3 py-1 text-sm rounded transition-colors
									{page === currentPage
										? 'bg-ocean-600 text-white'
										: 'text-neutral-700 dark:text-neutral-300 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
							>
								{page}
							</button>
						{/each}
						<Button
							onclick={() => goToPage(currentPage + 1)}
							disabled={currentPage >= totalPages}
							variant="outline"
							size="sm"
						>
							<ChevronRight class="w-4 h-4" />
						</Button>
					</div>
					<span class="text-sm text-neutral-500 dark:text-neutral-400">
						{totalCount.toLocaleString()} total models
					</span>
				</div>
			{/if}
		</div>
	{/if}

	<!-- Detail Modal -->
	{#if selectedBoat}
		<BoatDetailModal boat={selectedBoat} onClose={closeDetail} onNavigate={navigateToBoat} />
	{/if}
</div>
