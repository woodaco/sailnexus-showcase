<script lang="ts">
	import { goto } from '$app/navigation';
	import { Check, GitMerge, Pencil, Scissors, Sparkles, RefreshCw, X } from '@lucide/svelte';
	import type { ClusterDetailDto } from '$lib/types/clusterAdmin';
	import type { ClusterLabelSuggestion } from '$lib/services/clusterAdminService';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import ClusterMergeModal from './ClusterMergeModal.svelte';
	import ClusterSplitModal from './ClusterSplitModal.svelte';
	import ClusterLabelSuggestModal from './ClusterLabelSuggestModal.svelte';

	const log = logger.scoped('ClusterDetailHeader');

	interface Props {
		detail: ClusterDetailDto;
	}
	let { detail }: Props = $props();

	const summary = $derived(detail.summary);

	let editing = $state(false);
	let saving = $state(false);
	let editLabel = $state('');
	let editDescription = $state('');
	let editThemes = $state('');
	let mergeOpen = $state(false);
	let splitOpen = $state(false);
	let suggestOpen = $state(false);
	let resyncing = $state(false);

	function acceptSuggestion(suggestion: ClusterLabelSuggestion) {
		// Close any other open modal so they can't stack on top of the
		// relabel form. (Audit finding HIGH.)
		mergeOpen = false;
		splitOpen = false;
		editLabel = suggestion.label;
		editDescription = suggestion.description;
		editThemes = suggestion.keyThemes.join(', ');
		// If the relabel form isn't open yet, open it so the user can review
		// and save the suggestion.
		if (!editing) {
			editing = true;
		}
	}

	async function resync() {
		resyncing = true;
		try {
			const result = await clusterAdminStore.recomputeCentroid(summary.key);
			toastStore.success(
				'Centroid resynced',
				`Centroid + ${result.membersIndexed} members upserted to Qdrant (dim=${result.centroidDimension}).`
			);
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Resync failed';
			toastStore.error('Could not resync centroid', msg);
			log.error('resync failed', { err });
		} finally {
			resyncing = false;
		}
	}

	function startEdit() {
		editLabel = summary.label;
		editDescription = detail.description ?? '';
		editThemes = detail.keyThemes ?? '';
		editing = true;
	}

	function cancelEdit() {
		editing = false;
	}

	async function save() {
		if (!editLabel.trim()) {
			toastStore.error('Label required', 'Cluster label cannot be empty.');
			return;
		}
		saving = true;
		try {
			await clusterAdminStore.relabel(summary.key, {
				label: editLabel.trim(),
				description: editDescription.trim() || null,
				keyThemes: editThemes.trim() || null
			});
			toastStore.success('Cluster relabeled', `${summary.key} → ${editLabel.trim()}`);
			editing = false;
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Relabel failed';
			toastStore.error('Could not relabel cluster', msg);
			log.error('relabel failed', { err });
		} finally {
			saving = false;
		}
	}

	function fmtScore(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return n.toFixed(3);
	}

	function fmtPrice(n: number | null | undefined): string {
		if (n === null || n === undefined) return '—';
		return `$${Math.round(n).toLocaleString()}`;
	}
</script>

<header
	class="rounded-lg border border-cyan-400/15 bg-slate-900/40 p-4"
	data-testid="cluster-detail-header"
>
	<div class="flex flex-wrap items-start justify-between gap-3">
		<div class="min-w-0 flex-1">
			{#if !editing}
				<div class="flex items-center gap-2">
					<h2 class="truncate text-xl font-semibold text-cyan-50" data-testid="cluster-detail-label">
						{summary.label || summary.key}
					</h2>
					<button
						type="button"
						class="rounded p-1 text-cyan-300/60 hover:bg-cyan-400/10 hover:text-cyan-100"
						onclick={startEdit}
						title="Relabel"
						data-testid="cluster-relabel-button"
					>
						<Pencil class="h-3.5 w-3.5" />
					</button>
					<button
						type="button"
						class="rounded p-1 text-cyan-300/60 hover:bg-cyan-400/10 hover:text-cyan-100"
						onclick={() => (mergeOpen = true)}
						title="Merge into another cluster"
						data-testid="cluster-merge-button"
					>
						<GitMerge class="h-3.5 w-3.5" />
					</button>
					<button
						type="button"
						class="rounded p-1 text-cyan-300/60 hover:bg-cyan-400/10 hover:text-cyan-100"
						onclick={() => (splitOpen = true)}
						title="Split into sub-clusters"
						data-testid="cluster-split-button"
					>
						<Scissors class="h-3.5 w-3.5" />
					</button>
					<button
						type="button"
						class="rounded p-1 text-cyan-300/60 hover:bg-amber-400/15 hover:text-amber-200"
						onclick={() => (suggestOpen = true)}
						title="Ask the LLM for label suggestions"
						data-testid="cluster-suggest-label-button"
					>
						<Sparkles class="h-3.5 w-3.5" />
					</button>
					<button
						type="button"
						class="rounded p-1 text-cyan-300/60 hover:bg-cyan-400/10 hover:text-cyan-100 disabled:opacity-40"
						onclick={resync}
						disabled={resyncing}
						title="Recompute centroid + resync Qdrant"
						data-testid="cluster-resync-button"
					>
						<RefreshCw class="h-3.5 w-3.5 {resyncing ? 'animate-spin' : ''}" />
					</button>
				</div>
				<div class="mt-1 flex flex-wrap items-center gap-2 font-mono text-[11px] text-cyan-300/70">
					<span data-testid="cluster-detail-key">{summary.key}</span>
					{#if summary.parentKey}
						<span class="text-amber-300/80">↑ parent {summary.parentKey}</span>
					{/if}
					{#if summary.algorithmUsed}
						<span class="rounded bg-cyan-500/10 px-1.5 py-0.5">{summary.algorithmUsed}</span>
					{/if}
					{#if summary.isOutlier}
						<span class="rounded bg-amber-500/20 px-1.5 py-0.5 text-amber-200">OUTLIER</span>
					{/if}
				</div>
				{#if detail.description}
					<p class="mt-2 text-sm text-cyan-200/90">{detail.description}</p>
				{/if}
				{#if detail.keyThemes}
					<div class="mt-2 flex flex-wrap gap-1">
						{#each detail.keyThemes.split(/[,;]/).map(t => t.trim()).filter(Boolean) as theme}
							<span class="rounded bg-slate-800/80 px-1.5 py-0.5 text-[11px] text-cyan-300">
								{theme}
							</span>
						{/each}
					</div>
				{/if}
			{:else}
				<form
					class="flex flex-col gap-2"
					data-testid="cluster-relabel-form"
					onsubmit={(e) => { e.preventDefault(); void save(); }}
				>
					<label class="flex flex-col gap-1 text-xs text-cyan-200">
						Label
						<input
							type="text"
							class="rounded-md border border-cyan-400/30 bg-slate-900/60 px-2 py-1 text-sm text-cyan-50 focus:border-cyan-400/60 focus:outline-none"
							bind:value={editLabel}
							autofocus
							maxlength="200"
							data-testid="cluster-relabel-label"
						/>
					</label>
					<label class="flex flex-col gap-1 text-xs text-cyan-200">
						Description
						<textarea
							class="min-h-[3rem] rounded-md border border-cyan-400/30 bg-slate-900/60 px-2 py-1 text-sm text-cyan-50 focus:border-cyan-400/60 focus:outline-none"
							bind:value={editDescription}
							maxlength="1000"
						></textarea>
					</label>
					<label class="flex flex-col gap-1 text-xs text-cyan-200">
						Key themes (comma-separated)
						<input
							type="text"
							class="rounded-md border border-cyan-400/30 bg-slate-900/60 px-2 py-1 text-sm text-cyan-50 focus:border-cyan-400/60 focus:outline-none"
							bind:value={editThemes}
							maxlength="500"
						/>
					</label>
					<div class="flex gap-2">
						<button
							type="submit"
							class="inline-flex items-center gap-1 rounded-md border border-cyan-400/50 bg-cyan-500/20 px-3 py-1 text-xs font-medium text-cyan-50 hover:bg-cyan-500/30 disabled:opacity-50"
							disabled={saving || !editLabel.trim()}
							data-testid="cluster-relabel-save"
						>
							<Check class="h-3 w-3" />
							{saving ? 'Saving…' : 'Save'}
						</button>
						<button
							type="button"
							class="inline-flex items-center gap-1 rounded-md border border-cyan-400/15 bg-slate-900/40 px-3 py-1 text-xs text-cyan-300/80 hover:text-cyan-100"
							onclick={cancelEdit}
							disabled={saving}
						>
							<X class="h-3 w-3" />
							Cancel
						</button>
					</div>
				</form>
			{/if}
		</div>

		<dl class="grid grid-cols-2 gap-x-4 gap-y-1 text-xs">
			<dt class="text-cyan-300/60">Size</dt>
			<dd class="text-right font-mono text-cyan-100" data-testid="cluster-detail-size">
				{summary.size.toLocaleString()}
			</dd>
			<dt class="text-cyan-300/60">Coherence</dt>
			<dd class="text-right font-mono text-cyan-100">{fmtScore(summary.coherenceScore)}</dd>
			<dt class="text-cyan-300/60">Silhouette</dt>
			<dd class="text-right font-mono text-cyan-100">{fmtScore(summary.silhouetteScore)}</dd>
			<dt class="text-cyan-300/60">Median price</dt>
			<dd class="text-right font-mono text-cyan-100">{fmtPrice(summary.centroidPriceP50)}</dd>
			<dt class="text-cyan-300/60">Price range</dt>
			<dd class="text-right font-mono text-cyan-100">
				{fmtPrice(detail.centroidPriceP10)} – {fmtPrice(detail.centroidPriceP90)}
			</dd>
			{#if detail.lastOperationKind}
				<dt class="text-cyan-300/60">Last op</dt>
				<dd class="text-right font-mono text-cyan-100">{detail.lastOperationKind}</dd>
			{/if}
		</dl>
	</div>
</header>

<ClusterMergeModal
	open={mergeOpen}
	sourceKey={summary.key}
	sourceLabel={summary.label || summary.key}
	onClose={() => (mergeOpen = false)}
	onMerged={(targetKey) => goto(`/admin/clusters/${encodeURIComponent(targetKey)}`)}
/>

<ClusterSplitModal
	open={splitOpen}
	sourceKey={summary.key}
	sourceLabel={summary.label || summary.key}
	sourceSize={summary.size}
	onClose={() => (splitOpen = false)}
	onSplit={(firstNewKey) => goto(`/admin/clusters/${encodeURIComponent(firstNewKey)}`)}
/>

<ClusterLabelSuggestModal
	open={suggestOpen}
	clusterKey={summary.key}
	onClose={() => (suggestOpen = false)}
	onAccept={acceptSuggestion}
/>
