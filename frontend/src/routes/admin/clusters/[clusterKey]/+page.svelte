<script lang="ts">
	import { onMount } from 'svelte';
	import { page } from '$app/stores';
	import { AdminPage, AdminLoading, AdminError } from '$lib/components/admin/shell';
	import ClusterDetailHeader from '$lib/components/admin/clusters/ClusterDetailHeader.svelte';
	import ClusterMembersTable from '$lib/components/admin/clusters/ClusterMembersTable.svelte';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';

	const clusterKey = $derived($page.params.clusterKey ?? '');
	const slot = $derived(clusterAdminStore.state.detail);
	const detail = $derived(slot.data);

	onMount(() => {
		if (clusterKey) {
			clusterAdminStore.loadDetail(clusterKey);
			clusterAdminStore.loadMembers(clusterKey);
		}
		return () => clusterAdminStore.resetDetail();
	});
</script>

<svelte:head>
	<title>{detail?.summary.label || clusterKey} — Cluster · Admin</title>
</svelte:head>

<AdminPage
	title={detail?.summary.label || clusterKey || 'Cluster'}
	description="Cluster detail — members, similarity scores, price residuals, and operational actions (relabel / merge / split / move-items)."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Intelligence' },
		{ label: 'Clusters', href: '/admin/clusters' },
		{ label: 'Browse', href: '/admin/clusters/browse' },
		{ label: clusterKey ?? '' }
	]}
>
	<div class="flex flex-col gap-4" data-testid="cluster-detail-page">
		{#if slot.loading && !detail}
			<AdminLoading label="Loading cluster…" />
		{:else if slot.error}
			<AdminError
				title="Couldn't load cluster"
				message={slot.error}
				onRetry={() => clusterAdminStore.loadDetail(clusterKey)}
			/>
		{:else if detail}
			<ClusterDetailHeader {detail} />
			<section class="rounded-lg border border-cyan-400/10 bg-slate-900/30 p-4">
				<h3 class="mb-3 text-sm font-semibold uppercase tracking-wide text-cyan-300/80">
					Members
				</h3>
				<ClusterMembersTable {clusterKey} />
			</section>
		{/if}
	</div>
</AdminPage>
