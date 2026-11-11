<script lang="ts">
	import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import ScrapersTab from '../sections/ScrapersTab.svelte';

	async function handleOptimizeScraper(scraperId: number) {
		try {
			await adaptiveLearningStore.optimizeLearningRules(scraperId);
			notifications.add({
				type: 'success',
				title: 'Optimization started',
				message: `Learning rules optimization started for scraper ${scraperId}`,
				duration: 3000
			});
		} catch (err) {
			notifications.add({
				type: 'error',
				title: 'Optimization failed',
				message: err instanceof Error ? err.message : 'Failed to optimize learning rules',
				duration: 5000
			});
		}
	}
</script>

<ScrapersTab
	store={adaptiveLearningStore}
	onRefresh={() => adaptiveLearningStore.loadScraperProfiles()}
	onOptimize={handleOptimizeScraper}
/>
