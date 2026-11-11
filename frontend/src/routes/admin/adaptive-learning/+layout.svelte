<script lang="ts">
	import { onMount } from 'svelte';
	import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { AdminPage, AdminLoading, AdminError } from '$lib/components/admin/shell';
	import { tabsForParent } from '$lib/components/admin/sidebar/adminMenuConfig';
	import { Button } from '$lib/components/ui/button';
	import { RefreshCw } from '@lucide/svelte';
	import { formatRelativeTime } from '$lib/utils/dateUtils';
	import type { Snippet } from 'svelte';

	interface Props {
		children: Snippet;
	}

	let { children }: Props = $props();

	let loading = $state(false);
	let refreshing = $state(false);
	let error = $state<string | null>(null);

	const tabs = tabsForParent('Adaptive learning');

	// Load every section independently. Promise.allSettled (not Promise.all) so
	// one failing endpoint doesn't blank the entire section — we render whatever
	// loaded and warn about the rest. Only a total failure shows the full-page
	// error.
	async function loadAll() {
		if (!authStore.isAuthenticated || !authStore.token) return;
		error = null;
		const results = await Promise.allSettled([
			adaptiveLearningStore.loadSystemStatistics(),
			adaptiveLearningStore.loadScraperProfiles(),
			adaptiveLearningStore.loadLearningEvents(),
			adaptiveLearningStore.loadRulePerformances(),
			adaptiveLearningStore.loadConfiguration()
		]);
		const failed = results.filter((r) => r.status === 'rejected').length;
		if (failed === results.length) {
			error = 'Failed to load adaptive learning data';
		} else if (failed > 0) {
			notifications.add({
				type: 'warning',
				title: 'Partial load',
				message: `${failed} of ${results.length} sections failed to load — showing what's available.`,
				duration: 5000
			});
		}
	}

	async function refresh() {
		refreshing = true;
		await loadAll();
		refreshing = false;
	}

	onMount(async () => {
		try {
			loading = true;
			let attempts = 0;
			while ((!authStore.isReady || !authStore.token) && attempts < 50) {
				await new Promise((resolve) => setTimeout(resolve, 100));
				attempts++;
			}
			if (!authStore.isAuthenticated || !authStore.token) return;

			// Subscribe to live SignalR fan-outs so rule/optimization events
			// patch the store without a manual refresh. Idempotent.
			adaptiveLearningStore.initSignalRBridge();

			await loadAll();
		} finally {
			loading = false;
		}
	});
</script>

<svelte:head>
	<title>Adaptive learning — SailNexus</title>
</svelte:head>

<AdminPage
	title="Adaptive learning"
	description="Monitor + tune the adaptive learning system for web scrapers"
	{tabs}
>
	{#if loading}
		<AdminLoading label="Loading adaptive learning data…" />
	{:else if error}
		<AdminError message={error} onRetry={refresh} />
	{:else}
		<div class="flex items-center justify-end gap-3 mb-4 text-sm text-muted-foreground">
			{#if adaptiveLearningStore.lastFetch}
				<span data-testid="adaptive-last-updated">
					Updated {formatRelativeTime(adaptiveLearningStore.lastFetch)}
				</span>
			{/if}
			<Button
				variant="outline"
				size="sm"
				onclick={refresh}
				disabled={refreshing}
				data-testid="adaptive-refresh"
			>
				<RefreshCw class="w-4 h-4 mr-1 {refreshing ? 'animate-spin' : ''}" />
				Refresh
			</Button>
		</div>
		{@render children()}
	{/if}
</AdminPage>
