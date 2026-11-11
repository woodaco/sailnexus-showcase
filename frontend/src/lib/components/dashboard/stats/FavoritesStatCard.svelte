<script lang="ts">
	import { Heart, DollarSign, Anchor } from '@lucide/svelte';
	import { fly } from 'svelte/transition';
	import { goto } from '$app/navigation';

	interface Props {
		favoriteListingsCount: number;
		favoriteModelsCount: number;
	}
	let { favoriteListingsCount, favoriteModelsCount }: Props = $props();

	let favoritesTotal = $derived(favoriteListingsCount + favoriteModelsCount);
	let hasListings = $derived(favoriteListingsCount > 0);
	let hasModels = $derived(favoriteModelsCount > 0);
</script>

<div
	class="stat-card stat-card-favorites"
	in:fly={{ y: 20, duration: 400, delay: 0 }}
	onclick={() => goto('/app/favorites')}
	role="link"
	tabindex="0"
	onkeydown={(e) => e.key === 'Enter' && goto('/app/favorites')}
	data-testid="stat-card-favorites"
>
	<div class="stat-card-sweep stat-card-sweep-rose"></div>

	<div class="stat-card-top">
		<div class="flex items-center justify-between gap-3">
			<p class="stat-card-label stat-card-label-rose">Favorites</p>
			<div class="stat-card-icon stat-card-icon-rose">
				<Heart class="w-7 h-7 text-white" />
			</div>
		</div>
		<p class="stat-card-number stat-card-number-rose" data-testid="dashboard-favorites-count">
			{favoritesTotal}
		</p>
	</div>

	<div class="stat-card-footer stat-card-footer-rose">
		{#if favoritesTotal > 0}
			<div class="fav-chips" aria-label="Favorites breakdown">
				{#if hasListings}
					<span class="fav-chip fav-chip-listings" data-testid="dashboard-favorites-listings">
						<DollarSign class="fav-chip-icon" />
						<span class="fav-chip-count">{favoriteListingsCount}</span>
						<span class="fav-chip-label">listing{favoriteListingsCount === 1 ? '' : 's'}</span>
					</span>
				{/if}
				{#if hasModels}
					<span class="fav-chip fav-chip-models" data-testid="dashboard-favorites-models">
						<Anchor class="fav-chip-icon" />
						<span class="fav-chip-count">{favoriteModelsCount}</span>
						<span class="fav-chip-label">model{favoriteModelsCount === 1 ? '' : 's'}</span>
					</span>
				{/if}
			</div>
		{:else}
			<p class="fav-chips-empty">
				<Heart class="w-3 h-3" />
				Save your first boat to start tracking
			</p>
		{/if}
	</div>
</div>
