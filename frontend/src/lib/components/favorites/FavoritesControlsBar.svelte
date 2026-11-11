<script lang="ts">
	import {
		Search, Filter, X, Calendar, DollarSign, MapPin,
		ArrowUp, ArrowDown, Grid3X3, List, Heart, Check,
		TrendingDown, Clock, Anchor, ChevronDown
	} from '@lucide/svelte';
	import * as DropdownMenu from '$lib/components/ui/dropdown-menu';
	import * as Button from '$lib/components/ui/button';
	import * as Input from '$lib/components/ui/input';

	let {
		searchQuery = $bindable(),
		filterType = $bindable(),
		sortBy,
		sortDirection,
		viewMode = $bindable(),
		selectAll,
		selectedIds,
		displayedCount,
		totalCount,
		onToggleSort,
		onToggleSelectAll
	}: {
		searchQuery: string;
		filterType: 'all' | 'priceDropped' | 'recent';
		sortBy: 'dateAdded' | 'price' | 'name' | 'location';
		sortDirection: 'asc' | 'desc';
		viewMode: 'grid' | 'list';
		selectAll: boolean;
		selectedIds: Set<number>;
		displayedCount: number;
		totalCount: number;
		onToggleSort: (field: 'dateAdded' | 'price' | 'name' | 'location') => void;
		onToggleSelectAll: () => void;
	} = $props();
</script>

<div
	class="bg-card dark:bg-neutral-800 rounded-2xl p-4 mb-6 shadow-depth-2 border border-border dark:border-neutral-700"
>
	<div class="flex flex-col lg:flex-row lg:items-center gap-4">
		<!-- Search -->
		<div class="relative flex-1 max-w-md">
			<Search class="absolute left-3 top-1/2 -translate-y-1/2 w-5 h-5 text-neutral-400" />
			<Input.Root
				data-testid="favorites-search"
				type="text"
				placeholder="Search your favorites..."
				bind:value={searchQuery}
				class="pl-10 bg-neutral-50 dark:bg-neutral-900 border-neutral-200 dark:border-neutral-700"
			/>
			{#if searchQuery}
				<button type="button"
					class="absolute right-3 top-1/2 -translate-y-1/2 text-neutral-400 hover:text-neutral-600"
					onclick={() => searchQuery = ''}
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
					<Button.Root {...props} data-testid="filter-dropdown" variant="outline" class="gap-2">
						<Filter class="w-4 h-4" />
						{filterType === 'all' ? 'All Favorites' : filterType === 'priceDropped' ? 'Price Changed' : 'Recently Added'}
						<ChevronDown class="w-4 h-4" />
					</Button.Root>
				{/snippet}
			</DropdownMenu.Trigger>
			<DropdownMenu.Content>
				<DropdownMenu.Item onclick={() => filterType = 'all'}>
					<Heart class="w-4 h-4 mr-2" />
					All Favorites
					{#if filterType === 'all'}<Check class="w-4 h-4 ml-auto" />{/if}
				</DropdownMenu.Item>
				<DropdownMenu.Item onclick={() => filterType = 'priceDropped'}>
					<TrendingDown class="w-4 h-4 mr-2" />
					Price Changed
					{#if filterType === 'priceDropped'}<Check class="w-4 h-4 ml-auto" />{/if}
				</DropdownMenu.Item>
				<DropdownMenu.Item onclick={() => filterType = 'recent'}>
					<Clock class="w-4 h-4 mr-2" />
					Recently Added
					{#if filterType === 'recent'}<Check class="w-4 h-4 ml-auto" />{/if}
				</DropdownMenu.Item>
			</DropdownMenu.Content>
		</DropdownMenu.Root>

		<!-- Sort Buttons -->
		<div class="flex items-center gap-2" role="group" aria-label="Sort favorites">
			<span class="text-sm text-neutral-500 dark:text-neutral-400 mr-2">Sort:</span>
			<Button.Root
				data-testid="sort-by-date"
				data-state={sortBy === 'dateAdded' ? 'active' : 'inactive'}
				data-sort-direction={sortBy === 'dateAdded' ? sortDirection : undefined}
				aria-pressed={sortBy === 'dateAdded'}
				variant={sortBy === 'dateAdded' ? 'default' : 'outline'}
				size="sm"
				onclick={() => onToggleSort('dateAdded')}
				class="gap-1"
			>
				<Calendar class="w-4 h-4" />
				Date
				{#if sortBy === 'dateAdded'}
					{#if sortDirection === 'asc'}<ArrowUp class="w-3 h-3" />{:else}<ArrowDown class="w-3 h-3" />{/if}
				{/if}
			</Button.Root>
			<Button.Root
				data-testid="sort-by-price"
				data-state={sortBy === 'price' ? 'active' : 'inactive'}
				data-sort-direction={sortBy === 'price' ? sortDirection : undefined}
				aria-pressed={sortBy === 'price'}
				variant={sortBy === 'price' ? 'default' : 'outline'}
				size="sm"
				onclick={() => onToggleSort('price')}
				class="gap-1"
			>
				<DollarSign class="w-4 h-4" />
				Price
				{#if sortBy === 'price'}
					{#if sortDirection === 'asc'}<ArrowUp class="w-3 h-3" />{:else}<ArrowDown class="w-3 h-3" />{/if}
				{/if}
			</Button.Root>
			<Button.Root
				data-testid="sort-by-name"
				data-state={sortBy === 'name' ? 'active' : 'inactive'}
				data-sort-direction={sortBy === 'name' ? sortDirection : undefined}
				aria-pressed={sortBy === 'name'}
				variant={sortBy === 'name' ? 'default' : 'outline'}
				size="sm"
				onclick={() => onToggleSort('name')}
				class="gap-1"
			>
				<Anchor class="w-4 h-4" />
				Name
				{#if sortBy === 'name'}
					{#if sortDirection === 'asc'}<ArrowUp class="w-3 h-3" />{:else}<ArrowDown class="w-3 h-3" />{/if}
				{/if}
			</Button.Root>
			<Button.Root
				data-testid="sort-by-location"
				data-state={sortBy === 'location' ? 'active' : 'inactive'}
				data-sort-direction={sortBy === 'location' ? sortDirection : undefined}
				aria-pressed={sortBy === 'location'}
				variant={sortBy === 'location' ? 'default' : 'outline'}
				size="sm"
				onclick={() => onToggleSort('location')}
				class="gap-1"
			>
				<MapPin class="w-4 h-4" />
				Location
				{#if sortBy === 'location'}
					{#if sortDirection === 'asc'}<ArrowUp class="w-3 h-3" />{:else}<ArrowDown class="w-3 h-3" />{/if}
				{/if}
			</Button.Root>
		</div>

		<!-- View Mode Toggle -->
		<div class="flex items-center gap-1 border border-border dark:border-neutral-700 rounded-lg p-1 ml-auto" role="group" aria-label="View mode">
			<Button.Root
				data-testid="view-grid"
				variant="ghost"
				size="icon"
				onclick={() => viewMode = 'grid'}
				class={viewMode === 'grid' ? 'bg-rose-100 dark:bg-rose-900 text-rose-700 dark:text-rose-200' : ''}
				aria-label="Grid view"
				aria-pressed={viewMode === 'grid'}
			>
				<Grid3X3 class="w-4 h-4" />
			</Button.Root>
			<Button.Root
				data-testid="view-list"
				variant="ghost"
				size="icon"
				onclick={() => viewMode = 'list'}
				class={viewMode === 'list' ? 'bg-rose-100 dark:bg-rose-900 text-rose-700 dark:text-rose-200' : ''}
				aria-label="List view"
				aria-pressed={viewMode === 'list'}
			>
				<List class="w-4 h-4" />
			</Button.Root>
		</div>
	</div>

	<!-- Selection Controls -->
	{#if displayedCount > 0}
		<div class="flex items-center gap-4 mt-4 pt-4 border-t border-border dark:border-neutral-700">
			<label class="flex items-center gap-2 cursor-pointer">
				<input
					data-testid="select-all"
					type="checkbox"
					checked={selectAll}
					onchange={onToggleSelectAll}
					class="w-4 h-4 rounded border-neutral-300 text-rose-600 focus:ring-rose-500"
				/>
				<span class="text-sm text-neutral-600 dark:text-neutral-400">
					Select All ({displayedCount})
				</span>
			</label>

			{#if selectedIds.size > 0}
				<span class="text-sm text-rose-600 dark:text-rose-400 font-medium">
					{selectedIds.size} selected
				</span>
			{/if}

			<span class="text-sm text-neutral-500 dark:text-neutral-400 ml-auto">
				Showing {displayedCount} of {totalCount} favorites
			</span>
		</div>
	{/if}
</div>
