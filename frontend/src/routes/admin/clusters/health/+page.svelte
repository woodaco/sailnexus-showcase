<script lang="ts">
	import { onMount } from 'svelte';
	import { RefreshCw, Wrench, Zap } from '@lucide/svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError,
		AdminEmpty
	} from '$lib/components/admin/shell';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('ClusterHealthPage');

	onMount(() => {
		void Promise.all([
			clusterAdminStore.loadHealth(),
			clusterAdminStore.loadMaintenanceRuns()
		]);
	});

	const slot = $derived(clusterAdminStore.state.health);
	const data = $derived(slot.data);
	const runs = $derived(clusterAdminStore.state.maintenanceRuns.data ?? []);
	const maintenanceBusy = $derived(clusterAdminStore.state.maintenanceInFlight);

	function fmtNum(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return n.toLocaleString();
	}

	function fmtPct(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return `${n.toFixed(1)}%`;
	}

	function fmtTime(iso: string | null | undefined): string {
		if (!iso) return '—';
		return new Date(iso).toLocaleString();
	}

	const coverageColor = $derived(() => {
		if (!data) return 'text-cyan-100';
		const c = data.embeddingCoveragePercent;
		if (c >= 95) return 'text-emerald-300';
		if (c >= 75) return 'text-amber-300';
		return 'text-red-300';
	});

	async function reconcile() {
		try {
			const run = await clusterAdminStore.runReconcile();
			toastStore.success(
				'Reconcile started',
				`Run #${run.id}: ${run.itemsAffected.toLocaleString()} stale/never-indexed boats enqueued`
			);
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Reconcile failed';
			toastStore.error('Reconcile failed', msg);
			log.error('reconcile failed', { err });
		}
	}

	async function reindex(scope: 'stale' | 'all') {
		try {
			const run = await clusterAdminStore.runReindex(scope);
			toastStore.success(
				'Reindex started',
				`Run #${run.id} (scope=${run.scope}): ${run.itemsAffected.toLocaleString()} boats enqueued`
			);
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Reindex failed';
			toastStore.error('Reindex failed', msg);
			log.error('reindex failed', { err });
		}
	}

	function statusBadge(status: string): string {
		switch (status) {
			case 'Succeeded':
				return 'bg-emerald-500/20 text-emerald-200';
			case 'Failed':
				return 'bg-red-500/20 text-red-200';
			case 'Running':
				return 'bg-cyan-400/20 text-cyan-200 animate-pulse';
			default:
				return 'bg-slate-500/20 text-slate-200';
		}
	}
</script>

<svelte:head>
	<title>Cluster health — Admin</title>
</svelte:head>

<AdminPage
	title="Cluster health"
	description="Embedding coverage, Qdrant ↔ SQL drift, indexing freshness, and a live maintenance runs log."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Intelligence' },
		{ label: 'Clusters', href: '/admin/clusters' },
		{ label: 'Health' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={() => {
				void Promise.all([
					clusterAdminStore.loadHealth(),
					clusterAdminStore.loadMaintenanceRuns()
				]);
			}}
			disabled={slot.loading}
		>
			<RefreshCw class="h-4 w-4 {slot.loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	<div class="flex flex-col gap-6" data-testid="cluster-health-page">
		<AdminSection title="Embedding coverage">
			{#if slot.loading && !data}
				<AdminLoading label="Loading health…" />
			{:else if slot.error}
				<AdminError
					title="Couldn't load health"
					message={slot.error}
					onRetry={() => clusterAdminStore.loadHealth()}
				/>
			{:else if data}
				<div class="grid grid-cols-2 gap-3 md:grid-cols-5" data-testid="cluster-health-cards">
					<div class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-3">
						<div class="text-xs uppercase tracking-wide text-cyan-300/70">Coverage</div>
						<div class="mt-1 font-mono text-2xl {coverageColor()}" data-testid="health-coverage">
							{fmtPct(data.embeddingCoveragePercent)}
						</div>
						<div class="mt-0.5 text-[10px] text-cyan-300/60">
							{fmtNum(data.indexedCount)} indexed
						</div>
					</div>
					<div class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-3">
						<div class="text-xs uppercase tracking-wide text-cyan-300/70">Stale (&gt;1d)</div>
						<div class="mt-1 font-mono text-2xl text-cyan-50">{fmtNum(data.staleCount)}</div>
						<div class="mt-0.5 text-[10px] text-cyan-300/60">re-index pending</div>
					</div>
					<div class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-3">
						<div class="text-xs uppercase tracking-wide text-cyan-300/70">Never indexed</div>
						<div class="mt-1 font-mono text-2xl text-cyan-50">{fmtNum(data.neverIndexedCount)}</div>
						<div class="mt-0.5 text-[10px] text-cyan-300/60">new arrivals</div>
					</div>
					<div class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-3">
						<div class="text-xs uppercase tracking-wide text-cyan-300/70">Qdrant ↔ SQL drift</div>
						<div
							class="mt-1 font-mono text-2xl"
							class:text-red-300={data.driftCount > 100}
							class:text-amber-300={data.driftCount > 0 && data.driftCount <= 100}
							class:text-emerald-300={data.driftCount === 0}
							data-testid="health-drift"
						>
							{fmtNum(data.driftCount)}
						</div>
						<div class="mt-0.5 text-[10px] text-cyan-300/60">
							{data.qdrantPointCount === null
								? 'Qdrant unreachable'
								: `${fmtNum(data.qdrantPointCount)} Qdrant pts vs ${fmtNum(data.sqlClusterItemCount)} SQL`}
						</div>
					</div>
					<div class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-3">
						<div class="text-xs uppercase tracking-wide text-cyan-300/70">Last reconcile</div>
						<div class="mt-1 font-mono text-base text-cyan-50" data-testid="health-last-reconcile">
							{fmtTime(data.lastReconcileAt)}
						</div>
						<div class="mt-0.5 text-[10px] text-cyan-300/60">
							succeeded runs only
						</div>
					</div>
				</div>
			{/if}
		</AdminSection>

		<AdminSection
			title="Maintenance"
			description="Reconcile re-enqueues stale + never-indexed boats; reindex re-embeds (stale only, or every active boat). Each run writes an audit row below."
		>
			<div class="flex flex-wrap gap-2">
				<button
					type="button"
					class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
					onclick={reconcile}
					disabled={maintenanceBusy}
					data-testid="reconcile-button"
				>
					<Wrench class="h-4 w-4" />
					Reconcile
				</button>
				<button
					type="button"
					class="inline-flex items-center gap-2 rounded-md border border-amber-400/30 bg-amber-400/10 px-3 py-1.5 text-sm font-medium text-amber-100 hover:bg-amber-400/20 disabled:opacity-50"
					onclick={() => reindex('stale')}
					disabled={maintenanceBusy}
					data-testid="reindex-stale-button"
				>
					<Zap class="h-4 w-4" />
					Reindex (stale only)
				</button>
				<button
					type="button"
					class="inline-flex items-center gap-2 rounded-md border border-red-400/30 bg-red-400/10 px-3 py-1.5 text-sm font-medium text-red-100 hover:bg-red-400/20 disabled:opacity-50"
					onclick={() => reindex('all')}
					disabled={maintenanceBusy}
					data-testid="reindex-all-button"
				>
					<Zap class="h-4 w-4" />
					Full reindex
				</button>
			</div>
		</AdminSection>

		<AdminSection title="Recent maintenance runs">
			{#if runs.length === 0}
				<AdminEmpty title="No maintenance runs yet" description="Trigger a reconcile or reindex above." />
			{:else}
				<div class="overflow-hidden rounded-md border border-cyan-400/10">
					<table class="w-full text-sm">
						<thead class="bg-slate-900/60 text-left text-[10px] uppercase tracking-wide text-cyan-300/70">
							<tr>
								<th class="px-3 py-2">Run</th>
								<th class="px-3 py-2">Kind</th>
								<th class="px-3 py-2">Scope</th>
								<th class="px-3 py-2">Started</th>
								<th class="px-3 py-2">Finished</th>
								<th class="px-3 py-2 text-right">Considered</th>
								<th class="px-3 py-2 text-right">Affected</th>
								<th class="px-3 py-2">Status</th>
								<th class="px-3 py-2">Triggered by</th>
							</tr>
						</thead>
						<tbody data-testid="maintenance-runs-table">
							{#each runs as r (r.id)}
								<tr class="border-t border-cyan-400/5" data-testid="maintenance-run-row" data-run-id={r.id}>
									<td class="px-3 py-1.5 font-mono text-[11px] text-cyan-200">#{r.id}</td>
									<td class="px-3 py-1.5 text-cyan-100">{r.kind}</td>
									<td class="px-3 py-1.5 font-mono text-[11px] text-cyan-200">{r.scope ?? '—'}</td>
									<td class="px-3 py-1.5 font-mono text-[11px] text-cyan-200">{fmtTime(r.startedAt)}</td>
									<td class="px-3 py-1.5 font-mono text-[11px] text-cyan-200">{fmtTime(r.finishedAt)}</td>
									<td class="px-3 py-1.5 text-right font-mono text-cyan-50">{r.itemsConsidered.toLocaleString()}</td>
									<td class="px-3 py-1.5 text-right font-mono text-cyan-50">{r.itemsAffected.toLocaleString()}</td>
									<td class="px-3 py-1.5">
										<span class="rounded px-1.5 py-0.5 text-[10px] {statusBadge(r.status)}">{r.status}</span>
									</td>
									<td class="px-3 py-1.5 font-mono text-[11px] text-cyan-300/70">{r.triggeredByUserId}</td>
								</tr>
							{/each}
						</tbody>
					</table>
				</div>
			{/if}
		</AdminSection>
	</div>
</AdminPage>
