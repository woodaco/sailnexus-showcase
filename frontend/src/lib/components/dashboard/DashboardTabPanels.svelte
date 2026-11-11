<script lang="ts">
	/**
	 * Dashboard tab-panel router. Switches between Overview/Favorites/Searches/
	 * Alerts based on the active tab. Coordinator owns the data + handlers and
	 * passes them through wholesale.
	 */
	import DashboardOverviewTab from './DashboardOverviewTab.svelte';
	import DashboardFavoritesTab from './DashboardFavoritesTab.svelte';
	import DashboardSearchesTab from './DashboardSearchesTab.svelte';
	import DashboardAlertsTab from './DashboardAlertsTab.svelte';
	import type { BoatListing, FavoriteBoatDto, FavoriteBoatModelDto } from '$lib/types/boat';
	import type { AlertSubscription, SavedSearchDto } from '$lib/services/apiService';
	import type {
		RecentlyViewedBoatDto,
		RecommendationDto
	} from '$lib/types/dashboard';

	interface Props {
		activeTab: 'overview' | 'favorites' | 'searches' | 'alerts';
		favoriteBoats: (BoatListing | FavoriteBoatDto)[];
		favoriteBoatModels: FavoriteBoatModelDto[];
		priceAlerts: AlertSubscription[];
		recommendations: RecommendationDto[];
		recentViews: RecentlyViewedBoatDto[];
		recentViewsLoading: boolean;
		filteredSavedSearches: SavedSearchDto[];
		searchFilterMode: 'all' | 'with-notifications' | 'without-notifications';
		expandedSearchId: number | null;
		runningSearchId: number | null;
		comparisonBoatIds: Set<number>;
		formatPrice: (n: number | null | undefined) => string;
		formatDate: (d: string | Date) => string;
		getBoatId: (boat: BoatListing | FavoriteBoatDto) => number;
		isFavorited: (boat: BoatListing | FavoriteBoatDto) => boolean;
		formatSearchCriteria: (
			c: Record<string, unknown> | object
		) => { label: string; value: string }[];
		onSearchFilterModeChange: (
			mode: 'all' | 'with-notifications' | 'without-notifications'
		) => void;
		onRunSavedSearch: (id: number) => void;
		onStartEditSearch: (s: SavedSearchDto) => void;
		onStartShareSearch: (s: SavedSearchDto) => void;
		onStartDeleteSearch: (s: SavedSearchDto) => void;
		onDuplicateSearch: (s: SavedSearchDto) => void;
		onToggleSearchExpanded: (id: number) => void;
		onDeletePriceAlert: (id: number) => void;
		onCreateAlert: () => void;
		onToggleAlertActive: (id: number, isActive: boolean) => void;
		onViewBoatListing: (boat: BoatListing | FavoriteBoatDto) => void;
		onFavoriteBoat: (boat: BoatListing | FavoriteBoatDto) => void;
		onCompareBoat: (boat: BoatListing | FavoriteBoatDto) => void;
		onDiscoverBoat: (boat: BoatListing | FavoriteBoatDto) => void;
		onViewBoatModel: (model: FavoriteBoatModelDto) => void;
		onRemoveBoatModel: (model: FavoriteBoatModelDto) => void;
	}

	let p: Props = $props();
</script>

{#if p.activeTab === 'overview'}
	<div role="tabpanel" id="dashboard-panel-overview" aria-labelledby="dashboard-tab-overview" tabindex="0">
		<DashboardOverviewTab
			favoriteBoats={p.favoriteBoats}
			favoriteBoatModels={p.favoriteBoatModels}
			priceAlerts={p.priceAlerts}
			recommendations={p.recommendations}
			recentViews={p.recentViews}
			recentViewsLoading={p.recentViewsLoading}
			formatPrice={p.formatPrice}
			getBoatId={p.getBoatId}
			onDeletePriceAlert={p.onDeletePriceAlert}
			onCreateAlert={p.onCreateAlert}
			onToggleAlertActive={p.onToggleAlertActive}
			onViewBoatListing={p.onViewBoatListing}
			onFavoriteBoat={p.onFavoriteBoat}
			onCompareBoat={p.onCompareBoat}
			onDiscoverBoat={p.onDiscoverBoat}
			onViewBoatModel={p.onViewBoatModel}
			isFavorited={p.isFavorited}
			comparisonBoatIds={p.comparisonBoatIds}
		/>
	</div>
{:else if p.activeTab === 'favorites'}
	<div role="tabpanel" id="dashboard-panel-favorites" aria-labelledby="dashboard-tab-favorites" tabindex="0">
		<DashboardFavoritesTab
			favoriteBoats={p.favoriteBoats}
			favoriteBoatModels={p.favoriteBoatModels}
			getBoatId={p.getBoatId}
			onViewBoatListing={p.onViewBoatListing}
			onFavoriteBoat={p.onFavoriteBoat}
			onCompareBoat={p.onCompareBoat}
			onDiscoverBoat={p.onDiscoverBoat}
			onViewBoatModel={p.onViewBoatModel}
			onRemoveBoatModel={p.onRemoveBoatModel}
			isFavorited={p.isFavorited}
			comparisonBoatIds={p.comparisonBoatIds}
		/>
	</div>
{:else if p.activeTab === 'searches'}
	<div role="tabpanel" id="dashboard-panel-searches" aria-labelledby="dashboard-tab-searches" tabindex="0">
		<DashboardSearchesTab
			filteredSavedSearches={p.filteredSavedSearches}
			searchFilterMode={p.searchFilterMode}
			expandedSearchId={p.expandedSearchId}
			runningSearchId={p.runningSearchId}
			onSearchFilterModeChange={p.onSearchFilterModeChange}
			onRunSavedSearch={p.onRunSavedSearch}
			onStartEditSearch={p.onStartEditSearch}
			onStartShareSearch={p.onStartShareSearch}
			onStartDeleteSearch={p.onStartDeleteSearch}
			onDuplicateSearch={p.onDuplicateSearch}
			onToggleSearchExpanded={p.onToggleSearchExpanded}
			formatDate={p.formatDate}
			formatSearchCriteria={p.formatSearchCriteria}
		/>
	</div>
{:else if p.activeTab === 'alerts'}
	<div role="tabpanel" id="dashboard-panel-alerts" aria-labelledby="dashboard-tab-alerts" tabindex="0">
		<DashboardAlertsTab
			priceAlerts={p.priceAlerts}
			formatPrice={p.formatPrice}
			formatDate={p.formatDate}
			onDeletePriceAlert={p.onDeletePriceAlert}
			onCreateAlert={p.onCreateAlert}
			onToggleAlertActive={p.onToggleAlertActive}
		/>
	</div>
{/if}
