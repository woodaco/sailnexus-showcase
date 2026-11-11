<script lang="ts">
	import { onMount } from 'svelte';
	import { page } from '$app/stores';
	import { goto } from '$app/navigation';
	import { AdminPage, AdminLoading, AdminError } from '$lib/components/admin/shell';
	import { scraperStore } from '$lib/stores/scraperStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import ScraperConfigurationForm from '$lib/components/admin/scrapers/ScraperConfigurationForm.svelte';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import { Button } from '$lib/components/ui/button';
	import { ArrowLeft, AlertTriangle } from '@lucide/svelte';
	import type { ScraperConfiguration, UpdateScraperRequest } from '$lib/types/scraper';

	let scraperId = $derived(parseInt($page.params.id!));
	let scraper = $derived(scraperStore.currentScraper);
	let loading = $derived(scraperStore.loading);
	let error = $derived(scraperStore.error);
	let user = $derived(authStore.user);

	onMount(async () => {
		if (!user?.roles.includes('Admin') && !user?.roles.includes('SuperAdmin')) {
			goto('/admin/scrapers');
			return;
		}

		await scraperStore.loadScraper(scraperId);
	});

	async function handleSave(config: ScraperConfiguration) {
		const updateData: UpdateScraperRequest = {
			id: scraperId,
			name: config.name,
			description: config.description || '',
			targetUrl: config.targetUrl,
			isActive: config.isActive,
			scheduleCron: config.scheduleCron,
			intervalMinutes: config.intervalMinutes,
			browserConfig: config.browserConfig,
			config: config.config,
			discoveryConfig: config.discoveryConfig,
			domainConfig: config.domainConfig,
			extractionConfig: config.extractionConfig,
			intelligentScrapingEnabled: config.intelligentScrapingEnabled,
			dataType: config.dataType,
			autoCreateBoatModels: config.autoCreateBoatModels,
			boatSpecsEnabled: config.boatSpecsEnabled,
			boatSpecsSchema: config.boatSpecsSchema,
		};
		const success = await scraperStore.updateScraper(scraperId, updateData);
		if (success) {
			notifications.add({ title: 'Success', message: 'Scraper updated successfully', type: 'success' });
			goto(`/admin/scrapers/${scraperId}`);
		} else {
			notifications.add({ title: 'Error', message: 'Failed to update scraper', type: 'error' });
		}
	}

	function handleCancel() {
		goto(`/admin/scrapers/${scraperId}`);
	}
</script>

<svelte:head>
	<title>Edit {scraper?.name || 'Scraper'} — SailNexus</title>
</svelte:head>

{#if loading}
	<AdminLoading label="Loading scraper…" />
{:else if error}
	<AdminError message={error} />
{:else if scraper}
	<AdminPage
		title={`Edit ${scraper?.name ?? 'scraper'}`}
		description="Configure scraper settings and parameters"
		breadcrumbs={[
			{ label: 'Scrapers', href: '/admin/scrapers' },
			{ label: scraper?.name ?? '', href: `/admin/scrapers/${scraperId}` },
			{ label: 'Edit' }
		]}
	>
		<ScraperConfigurationForm
			existingConfig={scraper}
			onSave={handleSave}
			onCancel={handleCancel}
		/>
	</AdminPage>
{:else}
	<Alert>
		<AlertTriangle class="h-4 w-4" />
		<AlertDescription>Scraper not found</AlertDescription>
	</Alert>
{/if}