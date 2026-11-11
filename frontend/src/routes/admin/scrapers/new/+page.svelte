<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { AdminPage } from '$lib/components/admin/shell';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { scraperStore } from '$lib/stores/scraperStore.svelte';
	import ScraperConfigurationForm from '$lib/components/admin/scrapers/ScraperConfigurationForm.svelte';
	import { ArrowLeft } from '@lucide/svelte';
	import type { CreateScraperRequest } from '$lib/types/scraper';

	let user = $derived(authStore.user);

	onMount(async () => {
		// Wait for auth store to finish initializing
		const maxWait = 50;
		for (let i = 0; i < maxWait; i++) {
			if (authStore.isReady) break;
			await new Promise(r => setTimeout(r, 100));
		}

		if (!user?.roles?.includes('Admin') && !user?.roles?.includes('SuperAdmin')) {
			goto('/admin/scrapers');
			return;
		}
	});

	async function handleSave(config: CreateScraperRequest) {
		try {
			const success = await scraperStore.createScraper(config);
			if (success) {
				await goto('/admin/scrapers');
			}
		} catch (error) {
			logger.error('Failed to create scraper:', error);
			toastStore.error(
				'Failed to create scraper',
				error instanceof Error ? error.message : 'An unexpected error occurred. Please try again.'
			);
		}
	}

	function handleCancel() {
		goto('/admin/scrapers');
	}
</script>

<svelte:head>
	<title>Create New Scraper — SailNexus</title>
</svelte:head>

<AdminPage
	title="Create new scraper"
	description="Configure a new Python scraper for your target website"
	breadcrumbs={[{ label: 'Scrapers', href: '/admin/scrapers' }, { label: 'New' }]}
>
	<ScraperConfigurationForm
		existingConfig={null}
		onSave={handleSave}
		onCancel={handleCancel}
	/>
</AdminPage>
