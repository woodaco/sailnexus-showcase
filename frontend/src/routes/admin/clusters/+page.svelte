<script lang="ts">
	import { onMount } from 'svelte';
	import { RefreshCw } from '@lucide/svelte';
	import { AdminPage, AdminSection } from '$lib/components/admin/shell';
	import ClusterOverviewPanel from '$lib/components/admin/clusters/ClusterOverviewPanel.svelte';
	import ClusterReclusterForm from '$lib/components/admin/clusters/ClusterReclusterForm.svelte';
	import ClusterReclusterProgress from '$lib/components/admin/clusters/ClusterReclusterProgress.svelte';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';

	onMount(() => {
		clusterAdminStore.initSignalRBridge();
		clusterAdminStore.loadOverview();
	});

	const loading = $derived(clusterAdminStore.state.overview.loading);
</script>

<svelte:head>
	<title>Clusters — Admin</title>
</svelte:head>

<AdminPage
	title="Clusters"
	description="Active analysis snapshot, embedding coverage, and recluster entry point. Use Browse to drill into individual segments."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Intelligence' },
		{ label: 'Clusters' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={() => clusterAdminStore.loadOverview()}
			disabled={loading}
			data-testid="cluster-overview-refresh"
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	<div class="flex flex-col gap-6" data-testid="cluster-overview-page">
		<ClusterOverviewPanel />

		<ClusterReclusterProgress />

		<AdminSection
			title="Trigger recluster"
			description="Re-run clustering with the parameters below. Writes a SemanticConfigChangeAudit row; live progress streams in via SignalR."
		>
			<ClusterReclusterForm />
		</AdminSection>
	</div>
</AdminPage>
