<script lang="ts">
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Search, RefreshCw, X, MapPin, Sparkles, Ship, Grid3X3, List, Map } from '@lucide/svelte';

	type LocationStatus = 'idle' | 'requesting' | 'granted' | 'denied' | 'unsupported';

	interface Props {
		searchQuery: string;
		isSearching: boolean;
		newBoatsCount: number;
		locationStatus: LocationStatus;
		isProUser: boolean;
		aiSearchEnabled: boolean;
		aiSearchActive: boolean;
		viewMode: 'grid' | 'list' | 'map';
		onSearch: () => void;
		onClearSearch: () => void;
		onKeyPress: (e: KeyboardEvent) => void;
		onUseLocation: () => void;
		onToggleAi: () => void;
		onChangeViewMode: (mode: 'grid' | 'list' | 'map') => void;
		onRefreshNew: () => void;
	}

	let {
		searchQuery = $bindable(),
		isSearching,
		newBoatsCount,
		locationStatus,
		isProUser,
		aiSearchEnabled,
		aiSearchActive,
		viewMode,
		onSearch,
		onClearSearch,
		onKeyPress,
		onUseLocation,
		onToggleAi,
		onChangeViewMode,
		onRefreshNew,
	}: Props = $props();
</script>

<div class="bg-white/90 dark:bg-slate-800/90 backdrop-blur-md rounded-2xl border border-ocean-200/50 dark:border-ocean-700/50 p-6 mb-6 shadow-xl focus-within:shadow-2xl focus-within:scale-[1.005] transition-all duration-300" role="search" aria-label="Search boat listings">
	<div class="flex flex-col xl:flex-row gap-4 items-stretch">
		<div class="flex-1 flex items-center gap-3">
			<div class="flex-1 relative">
				<Search class="w-5 h-5 absolute left-4 top-1/2 -translate-y-1/2 text-muted-foreground pointer-events-none" />
				<input
					bind:value={searchQuery}
					onkeypress={onKeyPress}
					placeholder="Search by make, model, location, or features..."
					data-testid="search-input"
					class="w-full pl-12 pr-4 py-3.5 text-base border-2 border-ocean-200 dark:border-ocean-700 hover:border-ocean-400 focus:border-ocean-500 focus:ring-2 focus:ring-ocean-500/20 transition-all duration-200 rounded-xl bg-white dark:bg-slate-800"
				/>
			</div>
			{#if searchQuery}
				<button type="button"
					onclick={onClearSearch}
					class="p-2.5 text-muted-foreground hover:text-foreground transition-all duration-200 hover:scale-110 rounded-lg hover:bg-muted"
					aria-label="Clear search"
				>
					<X class="w-5 h-5" />
				</button>
			{/if}
			<button type="button"
				onclick={onSearch}
				disabled={isSearching}
				data-testid="search-button"
				class="btn btn-primary px-6 py-3 rounded-xl whitespace-nowrap active:scale-[0.97] transition-transform duration-150"
			>
				{#if isSearching}
					<RefreshCw class="w-5 h-5 animate-spin" />
				{:else}
					Search
				{/if}
			</button>

			{#if newBoatsCount > 0}
				<button type="button"
					onclick={onRefreshNew}
					class="flex items-center gap-2 px-4 py-2.5 bg-gradient-to-r from-coral-500 to-coral-600 text-white rounded-xl shadow-lg hover:shadow-xl hover:scale-105 transition-all duration-300 animate-pulse"
					title="Click to refresh and see new boats"
					aria-label="{newBoatsCount} new boats available, click to refresh"
				>
					<Ship class="w-5 h-5" />
					<span class="font-semibold">{newBoatsCount} new</span>
					<RefreshCw class="w-4 h-4" />
				</button>
			{/if}
		</div>

		{#if locationStatus === 'idle' || locationStatus === 'unsupported'}
			{#if locationStatus !== 'unsupported'}
				<button type="button"
					onclick={onUseLocation}
					class="flex items-center gap-2 px-4 py-2.5 rounded-xl border-2 border-slate-200 dark:border-slate-600 bg-slate-50 dark:bg-slate-700 text-slate-600 dark:text-slate-400 hover:border-ocean-300 dark:hover:border-ocean-700 active:scale-[0.97] transition-all duration-300 text-sm font-semibold"
					aria-label="Use my location"
					data-testid="use-my-location-btn"
				>
					<MapPin class="w-4 h-4" />
					Use my location
				</button>
			{/if}
		{:else if locationStatus === 'requesting'}
			<span class="flex items-center gap-2 px-4 py-2.5 text-sm text-slate-500 dark:text-slate-400">
				<MapPin class="w-4 h-4 animate-pulse" />
				Locating…
			</span>
		{:else if locationStatus === 'denied'}
			<span class="flex items-center gap-2 px-4 py-2.5 text-sm text-slate-500 dark:text-slate-400" data-testid="location-denied-note">
				<MapPin class="w-4 h-4" />
				Using default map view
			</span>
		{/if}

		{#if isProUser}
			<div class="flex items-center gap-2" data-testid="ai-search-toggle-container">
				<button type="button"
					onclick={onToggleAi}
					class="flex items-center gap-2 px-4 py-2.5 rounded-xl border-2 active:scale-[0.97] transition-all duration-300 text-sm font-semibold {aiSearchEnabled ? 'bg-purple-100 dark:bg-purple-900/40 border-purple-400 dark:border-purple-600 text-purple-700 dark:text-purple-300 shadow-md' : 'bg-slate-50 dark:bg-slate-700 border-slate-200 dark:border-slate-600 text-slate-600 dark:text-slate-400 hover:border-purple-300 dark:hover:border-purple-700'}"
					aria-pressed={aiSearchEnabled}
					aria-label="Toggle AI-powered search"
					data-testid="ai-search-toggle"
				>
					<Sparkles class="w-4 h-4 {aiSearchEnabled ? 'text-purple-600 dark:text-purple-400' : 'text-slate-400'}" />
					AI Search
				</button>
				{#if aiSearchActive}
					<Badge class="bg-purple-500 text-white border-0 text-xs" data-testid="ai-search-active-badge">
						AI Active
					</Badge>
				{/if}
			</div>
		{/if}

		<div class="flex items-center gap-1 bg-slate-100 dark:bg-slate-700 p-1 rounded-xl border border-slate-200 dark:border-slate-600">
			<button type="button"
				onclick={() => onChangeViewMode('grid')}
				class="p-2.5 rounded-lg active:scale-[0.95] transition-all duration-200 {viewMode === 'grid' ? 'bg-white dark:bg-slate-600 text-ocean-600 dark:text-ocean-400 shadow-sm' : 'text-muted-foreground hover:bg-white/50 dark:hover:bg-slate-600/50'}"
				title="Grid view"
				aria-label="Grid view"
				aria-pressed={viewMode === 'grid'}
				data-testid="grid-view"
			>
				<Grid3X3 class="w-5 h-5" />
			</button>
			<button type="button"
				onclick={() => onChangeViewMode('list')}
				class="p-2.5 rounded-lg active:scale-[0.95] transition-all duration-200 {viewMode === 'list' ? 'bg-white dark:bg-slate-600 text-ocean-600 dark:text-ocean-400 shadow-sm' : 'text-muted-foreground hover:bg-white/50 dark:hover:bg-slate-600/50'}"
				title="List view"
				aria-label="List view"
				aria-pressed={viewMode === 'list'}
				data-testid="list-view"
			>
				<List class="w-5 h-5" />
			</button>
			<button type="button"
				onclick={() => onChangeViewMode('map')}
				class="p-2.5 rounded-lg active:scale-[0.95] transition-all duration-200 {viewMode === 'map' ? 'bg-white dark:bg-slate-600 text-ocean-600 dark:text-ocean-400 shadow-sm' : 'text-muted-foreground hover:bg-white/50 dark:hover:bg-slate-600/50'}"
				title="Map view"
				aria-label="Map view"
				aria-pressed={viewMode === 'map'}
				data-testid="map-view"
			>
				<Map class="w-5 h-5" />
			</button>
		</div>
	</div>
</div>
