<script lang="ts">
	import { onMount } from 'svelte';
	import { RefreshCw } from '@lucide/svelte';
	import { AdminPage, AdminSection } from '$lib/components/admin/shell';
	import ClusterBrowseGrid from '$lib/components/admin/clusters/ClusterBrowseGrid.svelte';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';

	onMount(() => {
		clusterAdminStore.loadList();
	});

	const loading = $derived(clusterAdminStore.state.list.loading);
</script>

<svelte:head>
	<title>Browse clusters — Admin</title>
</svelte:head>

<AdminPage
	title="Browse clusters"
	description="Every cluster in the active analysis. Sort by size, coherence, silhouette, median price, or label. Click a row to drill in."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Intelligence' },
		{ label: 'Clusters', href: '/admin/clusters' },
		{ label: 'Browse' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={() => clusterAdminStore.loadList()}
			disabled={loading}
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	<AdminSection title="Active analysis clusters">
		<ClusterBrowseGrid />
	</AdminSection>
</AdminPage>
