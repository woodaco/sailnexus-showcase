<script lang="ts">
	import { Bell, Activity, Bookmark } from '@lucide/svelte';
	import FavoritesStatCard from './stats/FavoritesStatCard.svelte';
	import SimpleStatCard from './stats/SimpleStatCard.svelte';
	import AtlasStatCard from './stats/AtlasStatCard.svelte';
	import './stats/dashboardStatsCards.css';

	let {
		favoriteListingsCount,
		favoriteModelsCount,
		savedSearchesCount,
		priceAlertsCount,
		totalSearches
	}: {
		favoriteListingsCount: number;
		favoriteModelsCount: number;
		savedSearchesCount: number;
		priceAlertsCount: number;
		totalSearches: number;
	} = $props();
</script>

<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-5 gap-6 mb-8">
	<FavoritesStatCard {favoriteListingsCount} {favoriteModelsCount} />

	<SimpleStatCard
		theme="aqua"
		label="Saved Searches"
		count={savedSearchesCount}
		hint={savedSearchesCount === 0
			? 'Save a search to watch the market'
			: `${savedSearchesCount === 1 ? '1 search' : `${savedSearchesCount} searches`} watching the market`}
		icon={Bookmark}
		href="/app/boat-listings"
		delay={100}
		countTestid="saved-searches-count"
	/>

	<SimpleStatCard
		theme="emerald"
		label="Price Alerts"
		count={priceAlertsCount}
		hint={priceAlertsCount === 0
			? 'No alerts set — prices move every day'
			: `${priceAlertsCount === 1 ? '1 alert' : `${priceAlertsCount} alerts`} watching for price drops`}
		icon={Bell}
		href="/app/alerts"
		delay={200}
		countTestid="alerts-count"
	/>

	<SimpleStatCard
		theme="violet"
		label="Total Searches"
		count={totalSearches}
		hint={totalSearches === 0 ? 'Start browsing to build your history' : 'Your lifetime search activity'}
		icon={Activity}
		href="/app/boat-listings"
		delay={300}
		countTestid="total-searches-count"
	/>

	<AtlasStatCard />
</div>
