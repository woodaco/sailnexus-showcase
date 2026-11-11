<script lang="ts">
	import { onMount } from 'svelte';
	import { RefreshCw, Star, Trash2, GitCompare } from '@lucide/svelte';
	import { AdminPage, AdminSection, AdminLoading, AdminError, AdminEmpty, AdminConfirm } from '$lib/components/admin/shell';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import type { AnalysisDiffDto } from '$lib/types/clusterAdmin';

	const log = logger.scoped('ClusterAnalysesPage');

	onMount(() => {
		clusterAdminStore.loadAnalyses();
	});

	const slot = $derived(clusterAdminStore.state.analyses);
	const data = $derived(slot.data);

	let busyId = $state<number | null>(null);
	let confirmDiscardId = $state<number | null>(null);
	let confirmDiscardLabel = $state<string>('');

	// Compare state
	let compareFrom = $state<number | null>(null);
	let compareTo = $state<number | null>(null);
	let diff = $state<AnalysisDiffDto | null>(null);
	let diffLoading = $state(false);
	let diffError = $state<string | null>(null);

	async function activate(id: number) {
		busyId = id;
		try {
			await clusterAdminStore.activateAnalysis(id);
			toastStore.success('Analysis activated', `Analysis #${id} is now active.`);
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Activate failed';
			toastStore.error('Could not activate', msg);
			log.error('activate failed', { err });
		} finally {
			busyId = null;
		}
	}

	function requestDiscard(id: number, label: string) {
		confirmDiscardId = id;
		confirmDiscardLabel = label;
	}

	async function discard() {
		if (confirmDiscardId === null) return;
		const id = confirmDiscardId;
		confirmDiscardId = null;
		busyId = id;
		try {
			await clusterAdminStore.discardAnalysis(id);
			toastStore.success('Analysis discarded', `Analysis #${id} and its clusters were removed.`);
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Discard failed';
			toastStore.error('Could not discard', msg);
			log.error('discard failed', { err });
		} finally {
			busyId = null;
		}
	}

	async function runCompare() {
		if (compareFrom === null || compareTo === null) return;
		diffLoading = true;
		diffError = null;
		diff = null;
		try {
			diff = await clusterAdminStore.compareAnalyses(compareFrom, compareTo);
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Compare failed';
			diffError = msg;
			log.error('compare failed', { err });
		} finally {
			diffLoading = false;
		}
	}

	function fmtScore(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return n.toFixed(3);
	}

	function fmtTime(iso: string): string {
		return new Date(iso).toLocaleString();
	}

	function fmtDelta(n: number): string {
		if (n > 0) return `+${n.toLocaleString()}`;
		return n.toLocaleString();
	}
</script>

<svelte:head>
	<title>Cluster analyses — Admin</title>
</svelte:head>

<AdminPage
	title="Analyses"
	description="Every clustering run, newest first. Activate to switch the active analysis; compare any two runs to see born / died / survived deltas."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Intelligence' },
		{ label: 'Clusters', href: '/admin/clusters' },
		{ label: 'Analyses' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={() => clusterAdminStore.loadAnalyses()}
			disabled={slot.loading}
		>
			<RefreshCw class="h-4 w-4 {slot.loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	<div class="flex flex-col gap-6">
		<AdminSection title="History">
			{#if slot.loading && !data}
				<AdminLoading label="Loading analyses…" />
			{:else if slot.error}
				<AdminError title="Couldn't load analyses" message={slot.error} onRetry={() => clusterAdminStore.loadAnalyses()} />
			{:else if data && data.items.length === 0}
				<AdminEmpty title="No analyses yet" description="Trigger an initial recluster from the Overview tab." />
			{:else if data}
				<div class="overflow-hidden rounded-md border border-cyan-400/10">
					<table class="w-full text-sm">
						<thead class="bg-slate-900/60 text-left text-[10px] uppercase tracking-wide text-cyan-300/70">
							<tr>
								<th class="px-3 py-2">Analysis</th>
								<th class="px-3 py-2">When</th>
								<th class="px-3 py-2 text-right">Clusters</th>
								<th class="px-3 py-2 text-right">Items</th>
								<th class="hidden px-3 py-2 text-right md:table-cell">Silhouette</th>
								<th class="hidden px-3 py-2 text-right md:table-cell">Coherence</th>
								<th class="px-3 py-2 text-right">Actions</th>
							</tr>
						</thead>
						<tbody data-testid="cluster-analyses-table">
							{#each data.items as a (a.id)}
								<tr class="border-t border-cyan-400/5" data-testid="analysis-row" data-analysis-id={a.id}>
									<td class="px-3 py-1.5">
										<div class="flex min-w-0 flex-col">
											<span class="truncate text-cyan-100">{a.algorithm ?? 'unknown'}</span>
											<span class="truncate font-mono text-[10px] text-cyan-300/60">
												{a.analysisId}
												{#if a.isActive}
													<span class="ml-1 rounded bg-emerald-500/20 px-1 text-[9px] text-emerald-200">ACTIVE</span>
												{/if}
											</span>
										</div>
									</td>
									<td class="px-3 py-1.5 font-mono text-[11px] text-cyan-200">{fmtTime(a.createdAt)}</td>
									<td class="px-3 py-1.5 text-right font-mono text-cyan-50">{a.clusterCount.toLocaleString()}</td>
									<td class="px-3 py-1.5 text-right font-mono text-cyan-50">{a.itemCount.toLocaleString()}</td>
									<td class="hidden px-3 py-1.5 text-right font-mono text-cyan-50 md:table-cell">{fmtScore(a.averageSilhouette)}</td>
									<td class="hidden px-3 py-1.5 text-right font-mono text-cyan-50 md:table-cell">{fmtScore(a.averageCoherence)}</td>
									<td class="px-3 py-1.5 text-right">
										<div class="flex justify-end gap-1">
											<button
												type="button"
												class="inline-flex items-center gap-1 rounded border border-cyan-400/15 px-1.5 py-0.5 text-[11px] text-cyan-300 hover:bg-cyan-400/10 disabled:opacity-40"
												onclick={() => activate(a.id)}
												disabled={a.isActive || busyId === a.id}
												title={a.isActive ? 'Already active' : 'Make active'}
												data-testid="analysis-activate-button"
											>
												<Star class="h-3 w-3" />
												Activate
											</button>
											<button
												type="button"
												class="inline-flex items-center gap-1 rounded border border-red-400/15 px-1.5 py-0.5 text-[11px] text-red-300 hover:bg-red-400/10 disabled:opacity-40"
												onclick={() => requestDiscard(a.id, a.analysisId)}
												disabled={a.isActive || busyId === a.id}
												title={a.isActive ? 'Activate another first' : 'Discard'}
												data-testid="analysis-discard-button"
											>
												<Trash2 class="h-3 w-3" />
												Discard
											</button>
										</div>
									</td>
								</tr>
							{/each}
						</tbody>
					</table>
				</div>
			{/if}
		</AdminSection>

		<AdminSection title="Compare two analyses" description="Born = new in target, Died = removed, Survived = present in both with size + coherence delta.">
			<div class="flex flex-wrap items-end gap-3">
				<label class="flex flex-col gap-1 text-xs text-cyan-200">
					From
					<select
						class="rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-1.5 text-sm text-cyan-100"
						bind:value={compareFrom}
						data-testid="compare-from-select"
					>
						<option value={null}>—</option>
						{#each data?.items ?? [] as a (a.id)}
							<option value={a.id}>#{a.id} {a.algorithm ?? ''} ({a.clusterCount} clusters)</option>
						{/each}
					</select>
				</label>
				<label class="flex flex-col gap-1 text-xs text-cyan-200">
					To
					<select
						class="rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-1.5 text-sm text-cyan-100"
						bind:value={compareTo}
						data-testid="compare-to-select"
					>
						<option value={null}>—</option>
						{#each data?.items ?? [] as a (a.id)}
							<option value={a.id}>#{a.id} {a.algorithm ?? ''} ({a.clusterCount} clusters)</option>
						{/each}
					</select>
				</label>
				<button
					type="button"
					class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
					disabled={compareFrom === null || compareTo === null || compareFrom === compareTo || diffLoading}
					onclick={runCompare}
					data-testid="compare-run"
				>
					<GitCompare class="h-4 w-4 {diffLoading ? 'animate-spin' : ''}" />
					Compare
				</button>
			</div>

			{#if diffError}
				<AdminError title="Compare failed" message={diffError} onRetry={runCompare} />
			{:else if diff}
				<div class="mt-4 grid grid-cols-1 gap-4 lg:grid-cols-3" data-testid="compare-result">
					<section class="rounded-md border border-emerald-400/15 bg-slate-900/40 p-3">
						<h3 class="text-xs font-semibold uppercase tracking-wide text-emerald-300">
							Born ({diff.born.length})
						</h3>
						<ul class="mt-2 flex flex-col gap-1 text-xs">
							{#each diff.born as c (c.key)}
								<li class="flex justify-between gap-2">
									<span class="truncate text-cyan-100">{c.label || c.key}</span>
									<span class="font-mono text-cyan-300/70">{c.size}</span>
								</li>
							{:else}
								<li class="text-cyan-300/60">No new clusters.</li>
							{/each}
						</ul>
					</section>
					<section class="rounded-md border border-red-400/15 bg-slate-900/40 p-3">
						<h3 class="text-xs font-semibold uppercase tracking-wide text-red-300">
							Died ({diff.died.length})
						</h3>
						<ul class="mt-2 flex flex-col gap-1 text-xs">
							{#each diff.died as c (c.key)}
								<li class="flex justify-between gap-2">
									<span class="truncate text-cyan-100">{c.label || c.key}</span>
									<span class="font-mono text-cyan-300/70">{c.size}</span>
								</li>
							{:else}
								<li class="text-cyan-300/60">No clusters removed.</li>
							{/each}
						</ul>
					</section>
					<section class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-3">
						<h3 class="text-xs font-semibold uppercase tracking-wide text-cyan-300">
							Survived ({diff.survived.length})
						</h3>
						<ul class="mt-2 flex flex-col gap-1 text-xs">
							{#each diff.survived.slice(0, 12) as s (s.key)}
								<li class="flex flex-wrap items-baseline justify-between gap-2">
									<span class="truncate text-cyan-100">{s.label || s.key}</span>
									<span class="font-mono">
										<span
											class:text-emerald-300={s.sizeDelta > 0}
											class:text-red-300={s.sizeDelta < 0}
											class:text-cyan-300={s.sizeDelta === 0}
										>{fmtDelta(s.sizeDelta)}</span>
										<span class="text-cyan-300/60">size</span>
									</span>
								</li>
							{/each}
							{#if diff.survived.length > 12}
								<li class="text-cyan-300/60">+ {diff.survived.length - 12} more</li>
							{/if}
						</ul>
					</section>
				</div>
			{/if}
		</AdminSection>
	</div>
</AdminPage>

<AdminConfirm
	open={confirmDiscardId !== null}
	title="Discard analysis?"
	description={`Permanently remove analysis ${confirmDiscardLabel} and all of its clusters. This cannot be undone.`}
	confirmLabel="Discard"
	destructive
	onConfirm={discard}
	onCancel={() => { confirmDiscardId = null; }}
/>
