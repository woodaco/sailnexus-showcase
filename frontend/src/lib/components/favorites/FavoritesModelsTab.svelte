<script lang="ts">
	import {
		Search, Filter, X, Calendar, DollarSign, Anchor,
		ArrowUp, ArrowDown, Grid3X3, List, Check, ChevronDown,
		Clock, Ship, Tag, Wind, BarChart2, Ruler, Star,
		Eye, Trash2, Sailboat, Users, FileText
	} from '@lucide/svelte';
	import * as DropdownMenu from '$lib/components/ui/dropdown-menu';
	import * as Button from '$lib/components/ui/button';
	import * as Input from '$lib/components/ui/input';
	import * as Card from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { fly, scale } from 'svelte/transition';
	import { cubicOut } from 'svelte/easing';
	import type { FavoriteBoatModelDto } from '$lib/types/boat';

	let {
		loadingModels,
		favoriteBoatModels,
		displayedModels,
		modelsViewMode = $bindable(),
		modelsSearchQuery = $bindable(),
		modelsFilterType = $bindable(),
		modelsFilterCategory = $bindable(),
		modelsFilterRigType = $bindable(),
		modelsSortBy,
		modelsSortDirection,
		modelsSelectAll,
		modelsSelectedIds,
		totalModelsCount,
		uniqueCategories,
		uniqueRigTypes,
		formatPrice,
		formatDate,
		getStaggerDelay,
		getModelsActiveFilterCount,
		onToggleModelsSort,
		onToggleModelsSelectAll,
		onToggleModelSelection,
		onViewModelDetails,
		onRemoveModel,
		onClearModelsFilters
	}: {
		loadingModels: boolean;
		favoriteBoatModels: FavoriteBoatModelDto[];
		displayedModels: FavoriteBoatModelDto[];
		modelsViewMode: 'grid' | 'list';
		modelsSearchQuery: string;
		modelsFilterType: 'all' | 'hasListings' | 'recent' | 'byCategory' | 'byRigType';
		modelsFilterCategory: string;
		modelsFilterRigType: string;
		modelsSortBy: 'dateAdded' | 'name' | 'length' | 'listingCount' | 'avgPrice' | 'comfortRatio';
		modelsSortDirection: 'asc' | 'desc';
		modelsSelectAll: boolean;
		modelsSelectedIds: Set<number>;
		totalModelsCount: number;
		uniqueCategories: string[];
		uniqueRigTypes: string[];
		formatPrice: (price: number | undefined) => string;
		formatDate: (date: string) => string;
		getStaggerDelay: (index: number) => number;
		getModelsActiveFilterCount: () => number;
		onToggleModelsSort: (field: typeof modelsSortBy) => void;
		onToggleModelsSelectAll: () => void;
		onToggleModelSelection: (id: number) => void;
		onViewModelDetails: (model: FavoriteBoatModelDto) => void;
		onRemoveModel: (model: FavoriteBoatModelDto) => void;
		onClearModelsFilters: () => void;
	} = $props();
</script>

<!-- Controls Bar for Boat Models -->
{#if loadingModels}
	<!-- Controls Bar Skeleton -->
	<div class="bg-card dark:bg-neutral-800 rounded-2xl p-4 mb-6 shadow-depth-2 border border-border dark:border-neutral-700">
		<div class="flex flex-col lg:flex-row lg:items-center gap-4">
			<div class="relative flex-1 max-w-md h-10 bg-neutral-200 dark:bg-neutral-700 rounded-lg animate-pulse"></div>
			<div class="h-10 w-32 bg-neutral-200 dark:bg-neutral-700 rounded-lg animate-pulse"></div>
			<div class="flex items-center gap-2">
				<div class="h-8 w-16 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse"></div>
				<div class="h-8 w-16 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse"></div>
				<div class="h-8 w-16 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse"></div>
				<div class="h-8 w-20 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse"></div>
			</div>
			<div class="h-10 w-20 bg-neutral-200 dark:bg-neutral-700 rounded-lg animate-pulse ml-auto"></div>
		</div>
	</div>
{:else if favoriteBoatModels.length > 0}
	<div
		class="bg-card dark:bg-neutral-800 rounded-2xl p-4 mb-6 shadow-depth-2 border border-border dark:border-neutral-700"
	>
		<div class="flex flex-col lg:flex-row lg:items-center gap-4">
			<!-- Search -->
			<div class="relative flex-1 max-w-md">
				<Search class="absolute left-3 top-1/2 -translate-y-1/2 w-5 h-5 text-neutral-400" />
				<Input.Root
					type="text"
					placeholder="Search models by make, model, designer..."
					bind:value={modelsSearchQuery}
					class="pl-10 bg-neutral-50 dark:bg-neutral-900 border-neutral-200 dark:border-neutral-700"
				/>
				{#if modelsSearchQuery}
					<button type="button"
						class="absolute right-3 top-1/2 -translate-y-1/2 text-neutral-400 hover:text-neutral-600"
						onclick={() => modelsSearchQuery = ''}
						aria-label="Clear search"
					>
						<X class="w-4 h-4" />
					</button>
				{/if}
			</div>

			<!-- Filter Dropdown -->
			<DropdownMenu.Root>
				<DropdownMenu.Trigger>
					{#snippet child({ props })}
						<Button.Root {...props} variant="outline" class="gap-2">
							<Filter class="w-4 h-4" />
							{#if modelsFilterType === 'all'}
								All Models
							{:else if modelsFilterType === 'hasListings'}
								Has Listings
							{:else if modelsFilterType === 'recent'}
								Recently Added
							{:else if modelsFilterType === 'byCategory'}
								{modelsFilterCategory || 'By Category'}
							{:else if modelsFilterType === 'byRigType'}
								{modelsFilterRigType || 'By Rig Type'}
							{/if}
							{#if getModelsActiveFilterCount() > 0}
								<Badge class="ml-1 bg-rose-500 text-white text-xs px-1.5 py-0.5">{getModelsActiveFilterCount()}</Badge>
							{/if}
							<ChevronDown class="w-4 h-4" />
						</Button.Root>
					{/snippet}
				</DropdownMenu.Trigger>
				<DropdownMenu.Content class="w-56">
					<DropdownMenu.Item onclick={() => { modelsFilterType = 'all'; modelsFilterCategory = ''; modelsFilterRigType = ''; }}>
						<Ship class="w-4 h-4 mr-2" />
						All Models
						{#if modelsFilterType === 'all'}<Check class="w-4 h-4 ml-auto" />{/if}
					</DropdownMenu.Item>
					<DropdownMenu.Item onclick={() => modelsFilterType = 'hasListings'}>
						<BarChart2 class="w-4 h-4 mr-2" />
						Has Active Listings
						{#if modelsFilterType === 'hasListings'}<Check class="w-4 h-4 ml-auto" />{/if}
					</DropdownMenu.Item>
					<DropdownMenu.Item onclick={() => modelsFilterType = 'recent'}>
						<Clock class="w-4 h-4 mr-2" />
						Recently Added
						{#if modelsFilterType === 'recent'}<Check class="w-4 h-4 ml-auto" />{/if}
					</DropdownMenu.Item>
					<DropdownMenu.Separator />
					<DropdownMenu.Label>By Category</DropdownMenu.Label>
					{#each uniqueCategories as category}
						<DropdownMenu.Item onclick={() => { modelsFilterType = 'byCategory'; modelsFilterCategory = category; }}>
							<Tag class="w-4 h-4 mr-2" />
							{category}
							{#if modelsFilterType === 'byCategory' && modelsFilterCategory === category}<Check class="w-4 h-4 ml-auto" />{/if}
						</DropdownMenu.Item>
					{/each}
					{#if uniqueRigTypes.length > 0}
						<DropdownMenu.Separator />
						<DropdownMenu.Label>By Rig Type</DropdownMenu.Label>
						{#each uniqueRigTypes as rigType}
							<DropdownMenu.Item onclick={() => { modelsFilterType = 'byRigType'; modelsFilterRigType = rigType; }}>
								<Wind class="w-4 h-4 mr-2" />
								{rigType}
								{#if modelsFilterType === 'byRigType' && modelsFilterRigType === rigType}<Check class="w-4 h-4 ml-auto" />{/if}
							</DropdownMenu.Item>
						{/each}
					{/if}
				</DropdownMenu.Content>
			</DropdownMenu.Root>

			<!-- Sort Buttons -->
			<div class="flex items-center gap-2 flex-wrap">
				<span class="text-sm text-neutral-500 dark:text-neutral-400 mr-2">Sort:</span>
				<Button.Root
					variant={modelsSortBy === 'dateAdded' ? 'default' : 'outline'}
					size="sm"
					onclick={() => onToggleModelsSort('dateAdded')}
					class="gap-1"
				>
					<Calendar class="w-4 h-4" />
					Date
					{#if modelsSortBy === 'dateAdded'}
						{#if modelsSortDirection === 'asc'}<ArrowUp class="w-3 h-3" />{:else}<ArrowDown class="w-3 h-3" />{/if}
					{/if}
				</Button.Root>
				<Button.Root
					variant={modelsSortBy === 'name' ? 'default' : 'outline'}
					size="sm"
					onclick={() => onToggleModelsSort('name')}
					class="gap-1"
				>
					<Anchor class="w-4 h-4" />
					Name
					{#if modelsSortBy === 'name'}
						{#if modelsSortDirection === 'asc'}<ArrowUp class="w-3 h-3" />{:else}<ArrowDown class="w-3 h-3" />{/if}
					{/if}
				</Button.Root>
				<Button.Root
					variant={modelsSortBy === 'length' ? 'default' : 'outline'}
					size="sm"
					onclick={() => onToggleModelsSort('length')}
					class="gap-1"
				>
					<Ruler class="w-4 h-4" />
					Length
					{#if modelsSortBy === 'length'}
						{#if modelsSortDirection === 'asc'}<ArrowUp class="w-3 h-3" />{:else}<ArrowDown class="w-3 h-3" />{/if}
					{/if}
				</Button.Root>
				<Button.Root
					variant={modelsSortBy === 'listingCount' ? 'default' : 'outline'}
					size="sm"
					onclick={() => onToggleModelsSort('listingCount')}
					class="gap-1"
				>
					<BarChart2 class="w-4 h-4" />
					Listings
					{#if modelsSortBy === 'listingCount'}
						{#if modelsSortDirection === 'asc'}<ArrowUp class="w-3 h-3" />{:else}<ArrowDown class="w-3 h-3" />{/if}
					{/if}
				</Button.Root>
				<Button.Root
					variant={modelsSortBy === 'avgPrice' ? 'default' : 'outline'}
					size="sm"
					onclick={() => onToggleModelsSort('avgPrice')}
					class="gap-1"
				>
					<DollarSign class="w-4 h-4" />
					Avg Price
					{#if modelsSortBy === 'avgPrice'}
						{#if modelsSortDirection === 'asc'}<ArrowUp class="w-3 h-3" />{:else}<ArrowDown class="w-3 h-3" />{/if}
					{/if}
				</Button.Root>
			</div>

			<!-- View Mode Toggle -->
			<div class="flex items-center gap-1 border border-border dark:border-neutral-700 rounded-lg p-1 ml-auto">
				<Button.Root
					variant="ghost"
					size="icon"
					onclick={() => modelsViewMode = 'grid'}
					class={modelsViewMode === 'grid' ? 'bg-rose-100 dark:bg-rose-900 text-rose-700 dark:text-rose-200' : ''}
					aria-label="Grid view"
				>
					<Grid3X3 class="w-4 h-4" />
				</Button.Root>
				<Button.Root
					variant="ghost"
					size="icon"
					onclick={() => modelsViewMode = 'list'}
					class={modelsViewMode === 'list' ? 'bg-rose-100 dark:bg-rose-900 text-rose-700 dark:text-rose-200' : ''}
					aria-label="List view"
				>
					<List class="w-4 h-4" />
				</Button.Root>
			</div>
		</div>

		<!-- Selection Controls -->
		{#if displayedModels.length > 0}
			<div class="flex items-center gap-4 mt-4 pt-4 border-t border-border dark:border-neutral-700">
				<label class="flex items-center gap-2 cursor-pointer">
					<input
						type="checkbox"
						checked={modelsSelectAll}
						onchange={onToggleModelsSelectAll}
						class="w-4 h-4 rounded border-neutral-300 text-rose-600 focus:ring-rose-500"
					/>
					<span class="text-sm text-neutral-600 dark:text-neutral-400">
						Select All ({displayedModels.length})
					</span>
				</label>

				{#if modelsSelectedIds.size > 0}
					<span class="text-sm text-rose-600 dark:text-rose-400 font-medium">
						{modelsSelectedIds.size} selected
					</span>
				{/if}

				<span class="text-sm text-neutral-500 dark:text-neutral-400 ml-auto">
					Showing {displayedModels.length} of {totalModelsCount} models
				</span>
			</div>
		{/if}
	</div>
{/if}

<!-- Loading State -->
{#if loadingModels}
	<div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 3xl:grid-cols-5 4xl:grid-cols-6 gap-6 min-h-[400px]">
		{#each Array(4) as _}
			<div class="bg-card dark:bg-neutral-800 rounded-2xl overflow-hidden shadow-depth-1 border border-border dark:border-neutral-700">
				<div class="aspect-[4/3] bg-neutral-200 dark:bg-neutral-700 animate-pulse"></div>
				<div class="p-4 space-y-3">
					<div class="h-5 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse w-3/4"></div>
					<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded animate-pulse w-1/2"></div>
				</div>
			</div>
		{/each}
	</div>
<!-- Models Grid/List -->
{:else if displayedModels.length > 0}
	<div class="{modelsViewMode === 'grid' ? 'grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 3xl:grid-cols-5 4xl:grid-cols-6 gap-6' : 'space-y-4'} min-h-[400px]">
		{#each displayedModels as model, i (model.id ?? `model-${i}`)}
			<div
				class="group relative"
				in:fly={{ y: 15, duration: 250, delay: getStaggerDelay(i), easing: cubicOut }}
				out:scale={{ duration: 150 }}
			>
				<Card.Root class="overflow-hidden bg-card dark:bg-neutral-800 border-border dark:border-neutral-700 transition-all duration-300 hover:shadow-depth-3 hover:-translate-y-1 group-hover:border-rose-300 dark:group-hover:border-rose-700 {modelsSelectedIds.has(model.id) ? 'ring-2 ring-rose-500' : ''}">
					<!-- Stretched navigation link — covers the whole card while leaving
					     interactive overlays (checkbox, action buttons) on a higher z-index.
					     Buttons MUST NOT be nested inside <a>, which is why this is a sibling
					     overlay rather than wrapping the card content. -->
					<a
						href="/app/boats/{model.boatId}"
						class="absolute inset-0 z-10 rounded-2xl focus:outline-none focus-visible:ring-2 focus-visible:ring-rose-500 focus-visible:ring-offset-2"
						aria-label="View details for {model.make} {model.model}"
					>
						<span class="sr-only">View details for {model.make} {model.model}</span>
					</a>

					<!-- Selection Checkbox (above the stretched link) -->
					<div class="absolute top-3 left-3 z-20">
						<button
							type="button"
							role="checkbox"
							aria-checked={modelsSelectedIds.has(model.id)}
							aria-label="Select {model.make} {model.model}"
							onclick={(e) => { e.preventDefault(); e.stopPropagation(); onToggleModelSelection(model.id); }}
							class="flex items-center justify-center w-6 h-6 bg-card dark:bg-neutral-800 rounded-md border-2 border-neutral-300 dark:border-neutral-600 cursor-pointer hover:border-rose-500 transition-colors shadow-sm {modelsSelectedIds.has(model.id) ? 'border-rose-500 bg-rose-500' : ''}"
						>
							{#if modelsSelectedIds.has(model.id)}
								<Check class="w-4 h-4 text-white" />
							{/if}
						</button>
					</div>

					<!-- Image -->
					<div class="relative aspect-[4/3] overflow-hidden bg-neutral-100 dark:bg-neutral-900">
						{#if model.primaryImageUrl}
							<img
								src={model.primaryImageUrl}
								alt="{model.make} {model.model}"
								class="w-full h-full object-cover transition-transform duration-500 group-hover:scale-110"
							/>
						{:else}
							<div class="w-full h-full flex items-center justify-center">
								<Anchor class="w-16 h-16 text-neutral-300 dark:text-neutral-600" />
							</div>
						{/if}

						<!-- Action Overlay (z-20 so buttons sit above the stretched link) -->
						<div class="absolute inset-0 z-20 bg-gradient-to-t from-black/60 via-transparent to-transparent opacity-0 group-hover:opacity-100 focus-within:opacity-100 transition-opacity duration-300 pointer-events-none">
							<div class="absolute bottom-3 right-3 flex gap-2 pointer-events-auto">
								<Button.Root
									variant="secondary"
									size="icon"
									onclick={(e) => { e.preventDefault(); e.stopPropagation(); onViewModelDetails(model); }}
									class="bg-white/90 hover:bg-white text-neutral-800 w-9 h-9"
									title="View Details"
									aria-label="View Details"
								>
									<Eye class="w-4 h-4" />
								</Button.Root>

								<Button.Root
									variant="secondary"
									size="icon"
									onclick={(e) => { e.preventDefault(); e.stopPropagation(); onRemoveModel(model); }}
									class="bg-red-500/90 hover:bg-red-600 text-white w-9 h-9"
									title="Remove from Favorites"
									aria-label="Remove from Favorites"
								>
									<Trash2 class="w-4 h-4" />
								</Button.Root>
							</div>
						</div>

						<!-- Badges -->
						<div class="absolute top-3 right-3 z-20 flex flex-col gap-2 pointer-events-none">
							{#if model.listingCount > 0}
								<Badge class="bg-ocean-500 text-white border-0 shadow-lg">
									{model.listingCount} listing{model.listingCount !== 1 ? 's' : ''}
								</Badge>
							{/if}
							{#if model.category}
								<Badge class="bg-neutral-900/70 text-white border-0 shadow-lg text-xs">
									{model.category}
								</Badge>
							{/if}
						</div>
					</div>

					<!-- Content -->
					<Card.Content class="p-4">
						<h3 class="font-semibold text-neutral-900 dark:text-white line-clamp-2 mb-2 group-hover:text-rose-600 dark:group-hover:text-rose-400 transition-colors">
							{model.make} {model.model}
						</h3>

						<div class="flex items-center gap-2 text-sm text-neutral-500 dark:text-neutral-400 mb-3">
							{#if model.yearIntroduced}
								<span>{model.yearIntroduced}{model.yearDiscontinued ? `-${model.yearDiscontinued}` : '+'}</span>
								<span class="text-neutral-300 dark:text-neutral-600">•</span>
							{/if}
							{#if model.lengthOverall}
								<span>{model.lengthOverall}ft</span>
							{/if}
							{#if model.rigType}
								<span class="text-neutral-300 dark:text-neutral-600">•</span>
								<span>{model.rigType}</span>
							{/if}
						</div>

						{#if model.designer}
							<div class="flex items-center gap-1.5 text-sm text-neutral-500 dark:text-neutral-400 mb-3">
								<Star class="w-4 h-4 flex-shrink-0" />
								<span class="truncate">{model.designer}</span>
							</div>
						{/if}

						<!-- Performance Stats -->
						{#if model.comfortRatio || model.capsizeScreeningFormula}
							<div class="flex items-center gap-3 text-xs text-neutral-500 dark:text-neutral-400 mb-3">
								{#if model.comfortRatio}
									<span title="Comfort Ratio" class="flex items-center gap-1">
										<Users class="w-3 h-3" />
										CR: {model.comfortRatio.toFixed(1)}
									</span>
								{/if}
								{#if model.capsizeScreeningFormula}
									<span title="Capsize Screening" class="flex items-center gap-1">
										<Sailboat class="w-3 h-3" />
										CSF: {model.capsizeScreeningFormula.toFixed(2)}
									</span>
								{/if}
							</div>
						{/if}

						{#if model.averageListingPrice}
							<div class="flex items-center justify-between">
								<span class="text-lg font-bold text-rose-600 dark:text-rose-400">
									{formatPrice(model.averageListingPrice)} avg
								</span>
								{#if model.minListingPrice && model.maxListingPrice && model.minListingPrice !== model.maxListingPrice}
									<span class="text-xs text-neutral-400">
										{formatPrice(model.minListingPrice)} - {formatPrice(model.maxListingPrice)}
									</span>
								{/if}
							</div>
						{/if}

						<!-- Date Added -->
						<div class="mt-3 flex items-center gap-1.5 text-xs text-neutral-400">
							<Clock class="w-3 h-3" />
							Added {formatDate(model.dateAdded)}
						</div>

						{#if model.notes}
							<div class="mt-2 text-xs text-neutral-500 dark:text-neutral-400 bg-neutral-50 dark:bg-neutral-900 rounded px-2 py-1 line-clamp-2">
								<FileText class="w-3 h-3 inline mr-1" />
								{model.notes}
							</div>
						{/if}
					</Card.Content>
				</Card.Root>
			</div>
		{/each}
	</div>
<!-- No Matches State -->
{:else if favoriteBoatModels.length > 0 && displayedModels.length === 0}
	<div
		class="flex flex-col items-center justify-center py-16 text-center"
		in:scale={{ duration: 400 }}
	>
		<div class="w-20 h-20 bg-amber-100 dark:bg-amber-900/30 rounded-full flex items-center justify-center mb-6">
			<Search class="w-10 h-10 text-amber-500" />
		</div>
		<h3 class="text-2xl font-bold text-neutral-700 dark:text-neutral-300 mb-2">No Matches Found</h3>
		<p class="text-neutral-500 dark:text-neutral-500 mb-6 max-w-md">
			No boat models match your current search or filter criteria.
		</p>
		<Button.Root onclick={onClearModelsFilters} variant="outline">
			<X class="w-4 h-4 mr-2" />
			Clear Filters
		</Button.Root>
	</div>
<!-- Empty State -->
{:else}
	<div
		class="flex flex-col items-center justify-center py-20 text-center"
		in:scale={{ duration: 400, delay: 200 }}
	>
		<div class="relative mb-8">
			<div class="w-32 h-32 bg-rose-100 dark:bg-rose-900/30 rounded-full flex items-center justify-center">
				<Anchor class="w-16 h-16 text-rose-300 dark:text-rose-700" />
			</div>
		</div>

		<h3 class="text-2xl font-bold text-neutral-700 dark:text-neutral-300 mb-2">No favorite boat models yet</h3>
		<p class="text-neutral-500 dark:text-neutral-500 mb-8 max-w-md">
			Browse boat models and save your favorites by clicking the heart icon on any boat you're interested in.
		</p>

		<Button.Root href="/app/boats" variant="default" size="lg" class="bg-rose-500 hover:bg-rose-600">
			<Anchor class="w-5 h-5 mr-2" />
			Explore Boat Models
		</Button.Root>
	</div>
{/if}
