<script lang="ts">
	import {
		Search,
		Bell,
		BellOff,
		Eye,
		Plus,
		Calendar,
		Filter,
		Loader2,
		Ship,
		Sailboat,
		Share2,
		Play,
		Edit3,
		ChevronDown,
		ChevronUp,
		Trash2,
		Copy
	} from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import { fly } from 'svelte/transition';
	import type { SavedSearchDto } from '$lib/services/apiService';
	import {
		parseListingSearchCriteria,
		parseModelSearchCriteria
	} from '$lib/utils/savedSearchConversion';

	function parseSearchCriteria(search: SavedSearchDto): Record<string, unknown> {
		const parsed = search.searchType === 'models'
			? parseModelSearchCriteria(search.searchCriteria)
			: parseListingSearchCriteria(search.searchCriteria);
		return parsed as unknown as Record<string, unknown>;
	}

	let {
		filteredSavedSearches,
		searchFilterMode,
		expandedSearchId,
		runningSearchId,
		onSearchFilterModeChange,
		onRunSavedSearch,
		onStartEditSearch,
		onStartShareSearch,
		onStartDeleteSearch,
		onDuplicateSearch,
		onToggleSearchExpanded,
		formatDate,
		formatSearchCriteria
	}: {
		filteredSavedSearches: SavedSearchDto[];
		searchFilterMode: 'all' | 'with-notifications' | 'without-notifications';
		expandedSearchId: number | null;
		runningSearchId: number | null;
		onSearchFilterModeChange: (mode: 'all' | 'with-notifications' | 'without-notifications') => void;
		onRunSavedSearch: (searchId: number) => void;
		onStartEditSearch: (search: SavedSearchDto) => void;
		onStartShareSearch: (search: SavedSearchDto) => void;
		onStartDeleteSearch: (search: SavedSearchDto) => void;
		onDuplicateSearch: (search: SavedSearchDto) => void;
		onToggleSearchExpanded: (searchId: number) => void;
		formatDate: (dateString: string) => string;
		formatSearchCriteria: (rawCriteria: Record<string, unknown> | object) => { label: string; value: string }[];
	} = $props();

	let sortMode = $state<'created' | 'last-run' | 'name'>('created');

	let sortedSearches = $derived((() => {
		const sorted = [...filteredSavedSearches];
		switch (sortMode) {
			case 'last-run':
				sorted.sort((a, b) => {
					const aDate = a.lastRunDate ? new Date(a.lastRunDate).getTime() : 0;
					const bDate = b.lastRunDate ? new Date(b.lastRunDate).getTime() : 0;
					return bDate - aDate;
				});
				break;
			case 'name':
				sorted.sort((a, b) => a.name.localeCompare(b.name));
				break;
			case 'created':
			default:
				sorted.sort((a, b) => new Date(b.createdDate).getTime() - new Date(a.createdDate).getTime());
				break;
		}
		return sorted;
	})());
</script>

<!-- Saved Searches Tab Container -->
<div class="group relative bg-card dark:bg-neutral-900/50
	rounded-2xl border border-border/60 dark:border-neutral-700/50
	shadow-depth-1 hover:shadow-depth-2 transition-all duration-500 overflow-hidden">

	<!-- Top accent gradient bar -->
	<div class="absolute top-0 left-0 right-0 h-1
		bg-gradient-to-r from-aqua-400 via-ocean-400 to-aqua-400"></div>

	<!-- Header -->
	<div class="flex items-center justify-between px-6 py-5 border-b border-neutral-100 dark:border-neutral-800">
		<h3 class="text-xl font-bold text-neutral-900 dark:text-white flex items-center gap-3">
			<div class="w-8 h-8 rounded-lg bg-gradient-to-br from-aqua-100 to-aqua-200
				dark:from-aqua-900 dark:to-aqua-800 flex items-center justify-center">
				<Search class="w-4 h-4 text-aqua-600 dark:text-aqua-400" />
			</div>
			Saved Searches
		</h3>
			<div class="flex items-center gap-3">
			<!-- Sort dropdown -->
			<select
				name="sort"
				data-testid="sort-searches"
				value={sortMode}
				onchange={(e) => sortMode = (e.target as HTMLSelectElement).value as typeof sortMode}
				class="text-sm border border-border dark:border-neutral-700 rounded-lg px-3 py-1.5
					bg-card dark:bg-neutral-800 text-neutral-700 dark:text-neutral-300
					focus:outline-none focus:ring-2 focus:ring-ocean-500"
			>
				<option value="created">Newest First</option>
				<option value="last-run">Last Run</option>
				<option value="name">Name</option>
			</select>
			<!-- Filter dropdown -->
			<select
				name="filter"
				data-testid="search-filter-select"
				value={searchFilterMode}
				onchange={(e) => onSearchFilterModeChange((e.target as HTMLSelectElement).value as typeof searchFilterMode)}
				class="text-sm border border-border dark:border-neutral-700 rounded-lg px-3 py-1.5
					bg-card dark:bg-neutral-800 text-neutral-700 dark:text-neutral-300
					focus:outline-none focus:ring-2 focus:ring-ocean-500"
			>
				<option value="all">All Searches</option>
				<option value="with-notifications">With Notifications</option>
				<option value="without-notifications">Without Notifications</option>
			</select>
			<Button href="/app/boat-listings" variant="secondary" icon={Plus} iconPosition="left"
				class="text-sm">
				New Search
			</Button>
		</div>
	</div>

	<!-- Body -->
	<div class="p-6">
	{#if sortedSearches.length > 0}
		<div class="space-y-4" data-testid="saved-searches-list">
			{#each sortedSearches as search}
				<div class="group/card relative overflow-hidden rounded-xl border border-neutral-200 dark:border-neutral-700
					hover:border-ocean-300 dark:hover:border-ocean-600 hover:shadow-lg
					hover:-translate-y-0.5 transition-all duration-300 hover:scale-[1.01]"
					data-testid="saved-search-card"
					data-search-name={search.name}>

					<!-- Status indicator bar -->
					<div class="absolute top-0 left-0 right-0 h-1
						{search.alertEnabled
							? 'bg-gradient-to-r from-emerald-400 via-emerald-500 to-emerald-400'
							: 'bg-gradient-to-r from-neutral-300 via-neutral-400 to-neutral-300 dark:from-neutral-600 dark:via-neutral-500 dark:to-neutral-600'}">
					</div>

					<!-- Main content -->
					<div class="p-4 pt-5">
						<div class="flex items-start justify-between gap-4">
							<!-- Left side: Info -->
							<div class="flex-1 min-w-0">
								<div class="flex items-center gap-3 mb-2">
									<!-- Search type badge -->
									<span class="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium
										{search.searchType === 'models'
											? 'bg-aqua-100 text-aqua-700 dark:bg-aqua-900/30 dark:text-aqua-300'
											: 'bg-ocean-100 text-ocean-700 dark:bg-ocean-900/30 dark:text-ocean-300'}">
										{#if search.searchType === 'models'}
											<Sailboat class="w-3 h-3 mr-1" />
											Models
										{:else}
											<Ship class="w-3 h-3 mr-1" />
											Listings
										{/if}
									</span>

									<!-- Notification status -->
									{#if search.alertEnabled}
										<span class="inline-flex items-center text-xs text-emerald-600 dark:text-emerald-400" data-testid="alerts-on-indicator">
											<Bell class="w-3 h-3 mr-1" />
											Alerts On
										</span>
									{:else}
										<span class="inline-flex items-center text-xs text-neutral-500 dark:text-neutral-400" data-testid="alerts-off-indicator">
											<BellOff class="w-3 h-3 mr-1" />
											Alerts Off
										</span>
									{/if}
								</div>

								<h4 class="font-semibold text-neutral-900 dark:text-white text-lg line-clamp-1 mb-1" data-testid="search-name">
									{search.name}
								</h4>

								<div class="flex items-center gap-4 text-sm text-neutral-500 dark:text-neutral-400">
									<span class="flex items-center gap-1" data-testid="search-result-count">
										<Eye class="w-3.5 h-3.5" />
										{search.resultCount} results
									</span>
									{#if search.lastRunDate}
										<span class="flex items-center gap-1">
											<Calendar class="w-3.5 h-3.5" />
											Last run: {formatDate(search.lastRunDate)}
										</span>
									{/if}
								</div>
							</div>

							<!-- Right side: Actions -->
							<div class="flex items-center gap-2">
								<!-- Run button -->
								<Button
									variant="primary"
									size="sm"
									onclick={() => onRunSavedSearch(search.id)}
									disabled={runningSearchId === search.id}
									data-testid="run-search-btn"
									class="bg-gradient-to-r from-ocean-500 to-aqua-500 hover:from-ocean-600 hover:to-aqua-600 active:scale-[0.97] transition-transform duration-150"
								>
									{#if runningSearchId === search.id}
										<Loader2 class="w-4 h-4 mr-1 animate-spin" />
									{:else}
										<Play class="w-4 h-4 mr-1" />
									{/if}
									Run
								</Button>

								<!-- Edit button -->
								<Button
									variant="ghost"
									size="sm"
									onclick={() => onStartEditSearch(search)}
									data-testid="edit-search-btn"
									title="Edit search"
									class="text-neutral-600 hover:text-ocean-600 dark:text-neutral-400 dark:hover:text-ocean-400 active:scale-[0.97] transition-transform duration-150"
								>
									<Edit3 class="w-4 h-4" />
								</Button>

								<!-- Share button -->
								<Button
									variant="ghost"
									size="sm"
									onclick={() => onStartShareSearch(search)}
									data-testid="share-search-btn"
									title="Share search"
									class="text-neutral-600 hover:text-ocean-600 dark:text-neutral-400 dark:hover:text-ocean-400 active:scale-[0.97] transition-transform duration-150"
								>
									<Share2 class="w-4 h-4" />
								</Button>

								<!-- Duplicate button -->
								<Button
									variant="ghost"
									size="sm"
									onclick={() => onDuplicateSearch(search)}
									data-testid="duplicate-search-btn"
									title="Duplicate search"
									class="text-neutral-600 hover:text-ocean-600 dark:text-neutral-400 dark:hover:text-ocean-400 active:scale-[0.97] transition-transform duration-150"
								>
									<Copy class="w-4 h-4" />
								</Button>

								<!-- Delete button -->
								<Button
									variant="ghost"
									size="sm"
									onclick={() => onStartDeleteSearch(search)}
									data-testid="delete-search-btn"
									title="Delete search"
									class="text-neutral-600 hover:text-red-600 dark:text-neutral-400 dark:hover:text-red-400 active:scale-[0.97] transition-transform duration-150"
								>
									<Trash2 class="w-4 h-4" />
								</Button>

								<!-- Expand/collapse button -->
								<Button
									variant="ghost"
									size="sm"
									onclick={() => onToggleSearchExpanded(search.id)}
									data-testid="expand-search-btn"
									title="Show search criteria"
									class="text-neutral-600 dark:text-neutral-400 active:scale-[0.97] transition-transform duration-150"
								>
									{#if expandedSearchId === search.id}
										<ChevronUp class="w-4 h-4" />
									{:else}
										<ChevronDown class="w-4 h-4" />
									{/if}
								</Button>
							</div>
						</div>

						<!-- Expandable filter preview -->
						{#if expandedSearchId === search.id}
							{@const parsedCriteria = parseSearchCriteria(search)}
							<div class="mt-4 pt-4 border-t border-neutral-100 dark:border-neutral-800"
								transition:fly={{ y: -10, duration: 200 }}>
								<div class="flex items-center gap-2 mb-3">
									<Filter class="w-4 h-4 text-ocean-500" />
									<span class="text-sm font-medium text-neutral-700 dark:text-neutral-300">
										Search Criteria
									</span>
								</div>

								{#if Object.keys(parsedCriteria).length > 0}
									<div class="flex flex-wrap gap-2">
										{#each formatSearchCriteria(parsedCriteria) as { label, value }}
											<span class="inline-flex items-center px-3 py-1.5 rounded-lg text-xs
												bg-neutral-100 dark:bg-neutral-800 text-neutral-700 dark:text-neutral-300
												hover:scale-105 transition-transform duration-200">
												<span class="font-medium mr-1">{label}:</span>
												{value}
											</span>
										{/each}
									</div>
								{:else}
									<p class="text-sm text-neutral-500 dark:text-neutral-400 italic">
										No specific filters - searching all {search.searchType === 'models' ? 'boat models' : 'listings'}
									</p>
								{/if}
							</div>
						{/if}
					</div>
				</div>
			{/each}
		</div>
	{:else}
		<div class="group/empty relative flex flex-col items-center justify-center min-h-[300px] p-12
			bg-gradient-to-br from-aqua-100 via-aqua-50 to-ocean-100
			dark:from-neutral-900 dark:via-neutral-900/90 dark:to-neutral-900/80
			rounded-2xl overflow-hidden cursor-default">
			<div class="absolute -top-24 -right-24 w-64 h-64
				bg-gradient-to-br from-aqua-200/30 to-transparent dark:from-aqua-800/10 rounded-full blur-3xl pointer-events-none"></div>
			<div class="absolute -bottom-24 -left-24 w-64 h-64
				bg-gradient-to-br from-ocean-200/30 to-transparent dark:from-ocean-800/10 rounded-full blur-3xl pointer-events-none"></div>

			<div class="relative mb-8">
				<div class="w-24 h-24 rounded-3xl bg-gradient-to-br from-aqua-400 to-ocean-500
					flex items-center justify-center shadow-ocean-lg
					group-hover/empty:scale-110 group-hover/empty:rotate-3 transition-all duration-300 group-hover/empty:shadow-2xl">
					<Search class="w-12 h-12 text-white" />
				</div>
			</div>

			<h4 class="text-2xl font-bold text-neutral-800 dark:text-neutral-100 mb-3 relative z-10">
				No saved searches
			</h4>
			<p class="text-base text-neutral-600 dark:text-neutral-400 mb-8 max-w-sm text-center leading-relaxed relative z-10">
				Save your searches to easily find boats that match your criteria
			</p>
			<Button href="/app/boat-listings"
				class="bg-gradient-to-r from-aqua-600 to-ocean-600 hover:from-aqua-500 hover:to-ocean-500
					text-white px-8 py-3 text-base font-semibold rounded-xl
					shadow-ocean hover:shadow-ocean-lg hover:scale-105 transition-all duration-300 relative z-10">
				Create Search
			</Button>
		</div>
	{/if}
	</div>
</div>
