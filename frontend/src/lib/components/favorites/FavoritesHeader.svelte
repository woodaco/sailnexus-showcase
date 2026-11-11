<script lang="ts">
	import {
		Heart, RefreshCw, Trash2, DollarSign, Anchor,
		TrendingDown, Clock, Ship, BarChart2, Eye
	} from '@lucide/svelte';
	import * as Button from '$lib/components/ui/button';
	import { Switch } from '$lib/components/ui/switch';
	import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
	import type { FavoriteBoatDto, FavoriteBoatModelDto } from '$lib/types/boat';

	let {
		activeTab,
		totalCount,
		totalModelsCount,
		loading,
		loadingModels,
		favoriteBoats,
		favoriteBoatModels,
		selectedIds,
		modelsSelectedIds,
		stats,
		modelsStats,
		formatPrice,
		autoWatchEnabled,
		onAutoWatchChange,
		onTabChange,
		onRefreshListings,
		onRefreshModels,
		onRemoveBatch,
		onRemoveModelsBatch
	}: {
		activeTab: 'listings' | 'models';
		totalCount: number;
		totalModelsCount: number;
		loading: boolean;
		loadingModels: boolean;
		favoriteBoats: FavoriteBoatDto[];
		favoriteBoatModels: FavoriteBoatModelDto[];
		selectedIds: Set<number>;
		modelsSelectedIds: Set<number>;
		stats: { total: number; withPriceChanges: number; avgPrice: number; recentlyAdded: number };
		modelsStats: { total: number; withListings: number; avgListingCount: number; recentlyAdded: number };
		formatPrice: (price: number | undefined) => string;
		autoWatchEnabled: boolean;
		onAutoWatchChange: (enabled: boolean) => void;
		onTabChange: (tab: 'listings' | 'models') => void;
		onRefreshListings: () => void;
		onRefreshModels: () => void;
		onRemoveBatch: () => void;
		onRemoveModelsBatch: () => void;
	} = $props();

	let favMax = $derived(subscriptionStore.usage?.maxFavorites ?? -1);
	let favUsed = $derived(subscriptionStore.usage?.favoritesUsed ?? totalCount);
	let nearLimit = $derived(favMax > 0 && favUsed >= favMax * 0.9);
</script>

<!-- Hero Header Section -->
<div class="bg-gradient-to-r from-rose-50 via-pink-50/50 to-rose-50 dark:from-rose-700 dark:via-pink-700 dark:to-coral-700 border-b border-rose-100 dark:border-transparent relative overflow-hidden">
	<!-- Background Pattern -->
	<div class="absolute inset-0 bg-wave-pattern opacity-20 hidden dark:block"></div>
	<div class="absolute inset-0 bg-gradient-to-r from-black/10 to-transparent hidden dark:block"></div>

	<div class="container-wide py-4 lg:py-6 relative z-10">
		<div class="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4">
			<!-- Left cluster: Title + Tabs (always grouped so tabs stay put) -->
			<div class="flex flex-col sm:flex-row sm:items-center gap-4">
				<!-- Title Section -->
				<div class="flex items-center gap-3">
					<div class="w-10 h-10 bg-rose-100 dark:bg-white/20 rounded-xl flex items-center justify-center backdrop-blur-sm border border-rose-200 dark:border-white/30">
						<Heart class="w-5 h-5 text-rose-600 dark:text-white fill-current" />
					</div>
					<div>
						<h1 data-testid="favorites-title" class="text-2xl md:text-3xl font-bold text-neutral-900 dark:text-white dark:drop-shadow-lg">
							Favorites
						</h1>
						<p data-testid="favorites-page-count" aria-live="polite" class="text-sm text-neutral-600 dark:text-white/90 font-medium">
							{#if loading}
								<span class="flex items-center gap-2">
									<RefreshCw class="w-4 h-4 animate-spin" />
									Loading...
								</span>
							{:else}
								<span class="font-bold">{totalCount}</span> boat{totalCount !== 1 ? 's' : ''} saved
							{/if}
						</p>
						{#if !loading && favMax > 0}
							<span
								data-testid="favorites-counter"
								class="inline-flex items-center gap-1 text-xs font-semibold mt-0.5 px-2 py-0.5 rounded-full {nearLimit ? 'bg-amber-500/80 text-white warning' : 'bg-rose-100 text-rose-700 dark:bg-white/20 dark:text-white/90'}"
							>
								{favUsed}/{favMax}
							</span>
						{/if}
					</div>
				</div>

				<!-- Tabs -->
				<div class="flex gap-2" role="tablist" aria-label="Favorites view">
					<button
						type="button"
						role="tab"
						aria-selected={activeTab === 'listings'}
						aria-label="Show favorite listings ({totalCount})"
						data-testid="favorites-tab-listings"
						onclick={() => onTabChange('listings')}
						class="px-4 py-2 rounded-lg font-medium hover:scale-[1.02] active:scale-[0.98] transition-all duration-200 {activeTab === 'listings' ? 'bg-card text-rose-600 shadow-sm' : 'bg-rose-100 text-rose-700 hover:bg-rose-200 border border-rose-200 dark:bg-white/20 dark:text-white dark:hover:bg-white/30 dark:border-white/30'}"
					>
						<span class="flex items-center gap-2">
							<DollarSign class="w-4 h-4" />
							Listings ({totalCount})
						</span>
					</button>
					<button
						type="button"
						role="tab"
						aria-selected={activeTab === 'models'}
						aria-label="Show favorite boat models ({totalModelsCount})"
						data-testid="favorites-tab-models"
						onclick={() => onTabChange('models')}
						class="px-4 py-2 rounded-lg font-medium hover:scale-[1.02] active:scale-[0.98] transition-all duration-200 {activeTab === 'models' ? 'bg-card text-rose-600 shadow-sm' : 'bg-rose-100 text-rose-700 hover:bg-rose-200 border border-rose-200 dark:bg-white/20 dark:text-white dark:hover:bg-white/30 dark:border-white/30'}"
					>
						<span class="flex items-center gap-2">
							<Anchor class="w-4 h-4" />
							Boat Models ({totalModelsCount})
						</span>
					</button>
				</div>
			</div>

			<!-- Right cluster: Stats + Action buttons (always rendered so left cluster never shifts) -->
			<div class="flex flex-col sm:flex-row sm:items-center gap-3 min-h-[2.5rem]">
			<!-- Stats Cards - Inline for Listings -->
			{#if activeTab === 'listings'}
				{#if loading}
					<!-- Stats Skeleton -->
					<div class="flex flex-wrap gap-3">
						<div class="bg-card dark:bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-border dark:border-white/20 shadow-sm dark:shadow-none flex items-center gap-2 min-w-[80px]">
							<div class="w-4 h-4 bg-neutral-200 dark:bg-white/30 rounded animate-pulse"></div>
							<div class="w-8 h-4 bg-neutral-200 dark:bg-white/30 rounded animate-pulse"></div>
						</div>
						<div class="bg-card dark:bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-border dark:border-white/20 shadow-sm dark:shadow-none flex items-center gap-2 min-w-[100px]">
							<div class="w-4 h-4 bg-neutral-200 dark:bg-white/30 rounded animate-pulse"></div>
							<div class="w-8 h-4 bg-neutral-200 dark:bg-white/30 rounded animate-pulse"></div>
						</div>
						<div class="bg-card dark:bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-border dark:border-white/20 shadow-sm dark:shadow-none flex items-center gap-2 min-w-[100px]">
							<div class="w-4 h-4 bg-neutral-200 dark:bg-white/30 rounded animate-pulse"></div>
							<div class="w-12 h-4 bg-neutral-200 dark:bg-white/30 rounded animate-pulse"></div>
						</div>
					</div>
				{:else if favoriteBoats.length > 0}
				<div class="flex flex-wrap gap-3">
					<div class="bg-card dark:bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-border dark:border-white/20 shadow-sm dark:shadow-none flex items-center gap-2">
						<Heart class="w-4 h-4 text-rose-500 dark:text-white/80" />
						<span class="text-neutral-900 dark:text-white font-semibold">{stats.total}</span>
						<span class="text-neutral-500 dark:text-white/70 text-sm">saved</span>
					</div>
					<div class="bg-card dark:bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-border dark:border-white/20 shadow-sm dark:shadow-none flex items-center gap-2">
						<TrendingDown class="w-4 h-4 text-rose-500 dark:text-white/80" />
						<span class="text-neutral-900 dark:text-white font-semibold">{stats.withPriceChanges}</span>
						<span class="text-neutral-500 dark:text-white/70 text-sm">price drops</span>
					</div>
					<div class="bg-card dark:bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-border dark:border-white/20 shadow-sm dark:shadow-none flex items-center gap-2">
						<DollarSign class="w-4 h-4 text-rose-500 dark:text-white/80" />
						<span class="text-neutral-900 dark:text-white font-semibold">{formatPrice(stats.avgPrice)}</span>
						<span class="text-neutral-500 dark:text-white/70 text-sm">avg</span>
					</div>
				</div>
				{/if}
			{/if}

			<!-- Stats Cards - Inline for Boat Models -->
			{#if activeTab === 'models'}
				{#if loadingModels}
					<!-- Stats Skeleton -->
					<div class="flex flex-wrap gap-3">
						<div class="bg-card dark:bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-border dark:border-white/20 shadow-sm dark:shadow-none flex items-center gap-2 min-w-[80px]">
							<div class="w-4 h-4 bg-neutral-200 dark:bg-white/30 rounded animate-pulse"></div>
							<div class="w-8 h-4 bg-neutral-200 dark:bg-white/30 rounded animate-pulse"></div>
						</div>
						<div class="bg-card dark:bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-border dark:border-white/20 shadow-sm dark:shadow-none flex items-center gap-2 min-w-[100px]">
							<div class="w-4 h-4 bg-neutral-200 dark:bg-white/30 rounded animate-pulse"></div>
							<div class="w-8 h-4 bg-neutral-200 dark:bg-white/30 rounded animate-pulse"></div>
						</div>
						<div class="bg-card dark:bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-border dark:border-white/20 shadow-sm dark:shadow-none flex items-center gap-2 min-w-[80px]">
							<div class="w-4 h-4 bg-neutral-200 dark:bg-white/30 rounded animate-pulse"></div>
							<div class="w-8 h-4 bg-neutral-200 dark:bg-white/30 rounded animate-pulse"></div>
						</div>
					</div>
				{:else if favoriteBoatModels.length > 0}
				<div class="flex flex-wrap gap-3">
					<div class="bg-card dark:bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-border dark:border-white/20 shadow-sm dark:shadow-none flex items-center gap-2">
						<Ship class="w-4 h-4 text-rose-500 dark:text-white/80" />
						<span class="text-neutral-900 dark:text-white font-semibold">{modelsStats.total}</span>
						<span class="text-neutral-500 dark:text-white/70 text-sm">models</span>
					</div>
					<div class="bg-card dark:bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-border dark:border-white/20 shadow-sm dark:shadow-none flex items-center gap-2">
						<BarChart2 class="w-4 h-4 text-rose-500 dark:text-white/80" />
						<span class="text-neutral-900 dark:text-white font-semibold">{modelsStats.withListings}</span>
						<span class="text-neutral-500 dark:text-white/70 text-sm">with listings</span>
					</div>
					<div class="bg-card dark:bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-border dark:border-white/20 shadow-sm dark:shadow-none flex items-center gap-2">
						<Clock class="w-4 h-4 text-rose-500 dark:text-white/80" />
						<span class="text-neutral-900 dark:text-white font-semibold">{modelsStats.recentlyAdded}</span>
						<span class="text-neutral-500 dark:text-white/70 text-sm">recent</span>
					</div>
				</div>
				{/if}
			{/if}

			<!-- Action Buttons -->
			{#if (activeTab === 'listings' && !loading && favoriteBoats.length > 0) || (activeTab === 'models' && !loadingModels && favoriteBoatModels.length > 0)}
				<div class="flex gap-2">
					<Button.Root
						data-testid="refresh-favorites-btn"
						variant="secondary"
						size="sm"
						onclick={activeTab === 'listings' ? onRefreshListings : onRefreshModels}
						class="bg-card border-border text-neutral-700 hover:bg-neutral-100 dark:bg-white/20 dark:backdrop-blur-md dark:border-white/30 dark:text-white dark:hover:bg-white/30 active:scale-[0.97] transition-all duration-300"
					>
						<RefreshCw class="w-4 h-4 mr-1" />
						Refresh
					</Button.Root>

					{#if activeTab === 'listings'}
						<Button.Root
							data-testid="batch-remove-btn"
							variant="secondary"
							size="sm"
							onclick={onRemoveBatch}
							disabled={selectedIds.size === 0}
							aria-disabled={selectedIds.size === 0}
							title={selectedIds.size === 0 ? 'Select one or more favorites to remove' : `Remove ${selectedIds.size} selected`}
							class="bg-red-500/80 backdrop-blur-md border-red-300/30 text-white hover:bg-red-600/90 active:scale-[0.97] transition-all duration-300 disabled:opacity-50 disabled:cursor-not-allowed disabled:hover:bg-red-500/80"
						>
							<Trash2 class="w-4 h-4 mr-1" />
							Remove{selectedIds.size > 0 ? ` (${selectedIds.size})` : ''}
						</Button.Root>
					{/if}

					{#if activeTab === 'models'}
						<Button.Root
							variant="secondary"
							size="sm"
							onclick={onRemoveModelsBatch}
							disabled={modelsSelectedIds.size === 0}
							aria-disabled={modelsSelectedIds.size === 0}
							title={modelsSelectedIds.size === 0 ? 'Select one or more boat models to remove' : `Remove ${modelsSelectedIds.size} selected`}
							class="bg-red-500/80 backdrop-blur-md border-red-300/30 text-white hover:bg-red-600/90 active:scale-[0.97] transition-all duration-300 disabled:opacity-50 disabled:cursor-not-allowed disabled:hover:bg-red-500/80"
						>
							<Trash2 class="w-4 h-4 mr-1" />
							Remove{modelsSelectedIds.size > 0 ? ` (${modelsSelectedIds.size})` : ''}
						</Button.Root>
					{/if}
				</div>
			{/if}
			</div>
		</div>

		<!-- Auto-watch Toggle -->
		{#if activeTab === 'listings' && !loading}
			<div class="mt-3 pt-3 border-t border-rose-200/50 dark:border-white/10">
				<label
					data-testid="auto-watch-toggle"
					class="inline-flex items-center gap-2.5 cursor-pointer select-none group/watch"
				>
					<Switch
						checked={autoWatchEnabled}
						onCheckedChange={(checked: boolean) => onAutoWatchChange(checked)}
					/>
					<Eye class="w-4 h-4 text-rose-600 dark:text-white/80 transition-colors {autoWatchEnabled ? 'text-primary dark:text-primary' : ''}" />
					<span class="text-sm font-medium text-neutral-700 dark:text-white/90 group-hover/watch:text-neutral-900 dark:group-hover/watch:text-white transition-colors">
						Auto-watch new favorites
					</span>
					{#if autoWatchEnabled}
						<span class="text-xs px-1.5 py-0.5 rounded-full bg-primary/10 text-primary dark:bg-primary/20 dark:text-primary font-medium">
							ON
						</span>
					{/if}
				</label>
			</div>
		{/if}
	</div>
</div>

<style>
	.bg-wave-pattern {
		background-image: url("data:image/svg+xml,%3Csvg width='60' height='60' viewBox='0 0 60 60' xmlns='http://www.w3.org/2000/svg'%3E%3Cg fill='none' fill-rule='evenodd'%3E%3Cg fill='%23ffffff' fill-opacity='0.1'%3E%3Cpath d='M36 34v-4h-2v4h-4v2h4v4h2v-4h4v-2h-4zm0-30V0h-2v4h-4v2h4v4h2V6h4V4h-4zM6 34v-4H4v4H0v2h4v4h2v-4h4v-2H6zM6 4V0H4v4H0v2h4v4h2V6h4V4H6z'/%3E%3C/g%3E%3C/g%3E%3C/svg%3E");
	}
</style>
