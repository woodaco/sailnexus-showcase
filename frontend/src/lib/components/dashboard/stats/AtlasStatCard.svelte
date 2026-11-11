<script lang="ts">
	import { Star } from '@lucide/svelte';
	import { fly } from 'svelte/transition';
	import { goto } from '$app/navigation';
	import { atlasStore } from '$lib/stores/atlasStore.svelte';

	const atlasProgress = $derived(atlasStore.progress);
	const atlasRankFraction = $derived(atlasStore.rankProgressFraction);
</script>

<div
	class="stat-card stat-card-atlas"
	in:fly={{ y: 20, duration: 400, delay: 200 }}
	onclick={() => goto('/app/atlas')}
	role="link"
	tabindex="0"
	onkeydown={(e) => e.key === 'Enter' && goto('/app/atlas')}
	data-testid="stat-card-atlas"
>
	<div class="stat-card-sweep stat-card-sweep-ocean"></div>
	<div class="stat-card-top">
		<div class="flex items-center justify-between gap-3">
			<p class="stat-card-label stat-card-label-ocean">Atlas Rank</p>
			<div class="stat-card-icon stat-card-icon-ocean">
				<Star class="w-7 h-7 text-white" />
			</div>
		</div>
		<p class="stat-card-number stat-card-number-ocean text-xl" data-testid="dashboard-atlas-rank">
			{atlasProgress.currentRankName}
		</p>
	</div>
	<div class="stat-card-footer stat-card-footer-ocean">
		{#if atlasProgress.xpTotal > 0}
			<div class="w-full">
				<div class="flex items-center justify-between text-[10px] mb-1">
					<span class="text-ocean-700 dark:text-ocean-300 font-medium">{atlasProgress.xpTotal.toLocaleString()} XP</span>
					{#if atlasProgress.nextRankName}
						<span class="text-ocean-500 dark:text-ocean-400">{atlasProgress.nextRankName}</span>
					{/if}
				</div>
				<div class="h-1.5 w-full bg-ocean-200 dark:bg-ocean-900 rounded-full overflow-hidden">
					<div
						class="h-full bg-gradient-to-r from-ocean-500 to-aqua-400 rounded-full transition-all duration-500"
						style="width: {Math.round(atlasRankFraction * 100)}%"
					></div>
				</div>
			</div>
		{:else}
			<span class="stat-card-footer-hint">
				Start reading to earn your first rank
			</span>
		{/if}
	</div>
</div>
