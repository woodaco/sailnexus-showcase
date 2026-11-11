<script lang="ts">
	import { Scissors, X } from '@lucide/svelte';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import type { SplitRequest } from '$lib/services/clusterAdminService';

	const log = logger.scoped('ClusterSplitModal');

	interface Props {
		open: boolean;
		sourceKey: string;
		sourceLabel: string;
		sourceSize: number;
		onClose: () => void;
		onSplit?: (firstNewKey: string) => void;
	}
	let { open, sourceKey, sourceLabel, sourceSize, onClose, onSplit }: Props = $props();

	let algorithm = $state<SplitRequest['algorithm']>('kmeans');
	let k = $state(2);
	let randomSeed = $state(42);
	let busy = $state(false);

	const maxK = $derived(Math.max(2, Math.min(12, sourceSize - 1)));

	async function split() {
		busy = true;
		try {
			const result = await clusterAdminStore.split(sourceKey, {
				algorithm,
				k,
				randomSeed
			});
			toastStore.success(
				'Cluster split',
				`${sourceKey} → ${result.newClusterKeys.length} sub-clusters (${result.totalItemsMoved} items moved).`
			);
			if (result.newClusterKeys.length > 0) {
				onSplit?.(result.newClusterKeys[0]);
			}
			onClose();
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Split failed';
			toastStore.error('Could not split cluster', msg);
			log.error('split failed', { err });
		} finally {
			busy = false;
		}
	}
</script>

{#if open}
	<div
		class="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/70 backdrop-blur-sm"
		role="dialog"
		aria-modal="true"
		aria-labelledby="cluster-split-modal-title"
		data-testid="cluster-split-modal"
	>
		<div class="w-full max-w-md rounded-lg border border-cyan-400/30 bg-slate-900 p-4 shadow-xl">
			<header class="mb-3 flex items-center justify-between">
				<h2 id="cluster-split-modal-title" class="flex items-center gap-2 text-base font-semibold text-cyan-50">
					<Scissors class="h-4 w-4" />
					Split cluster
				</h2>
				<button
					type="button"
					class="rounded p-1 text-cyan-300/60 hover:bg-cyan-400/10 hover:text-cyan-100"
					onclick={onClose}
					aria-label="Close"
				>
					<X class="h-4 w-4" />
				</button>
			</header>

			<p class="mb-3 text-sm text-cyan-200/90">
				Partition <span class="font-mono text-cyan-100">{sourceLabel}</span> ({sourceSize} items) into K
				sub-clusters. New clusters inherit the source's lineage. The source row is then deleted.
			</p>

			<div class="grid grid-cols-2 gap-3">
				<label class="flex flex-col gap-1 text-xs text-cyan-200">
					Algorithm
					<select
						class="rounded-md border border-cyan-400/20 bg-slate-900/60 px-2 py-1.5 text-sm text-cyan-100"
						bind:value={algorithm}
						data-testid="cluster-split-algorithm"
					>
						<option value="kmeans">KMeans</option>
						<option value="hierarchical">Hierarchical</option>
					</select>
				</label>
				<label class="flex flex-col gap-1 text-xs text-cyan-200">
					K (sub-clusters)
					<input
						type="number"
						min={2}
						max={maxK}
						bind:value={k}
						class="rounded-md border border-cyan-400/20 bg-slate-900/60 px-2 py-1.5 font-mono text-sm text-cyan-100"
						data-testid="cluster-split-k"
					/>
				</label>
				{#if algorithm === 'kmeans'}
					<label class="flex flex-col gap-1 text-xs text-cyan-200">
						Random seed
						<input
							type="number"
							bind:value={randomSeed}
							class="rounded-md border border-cyan-400/20 bg-slate-900/60 px-2 py-1.5 font-mono text-sm text-cyan-100"
						/>
					</label>
				{/if}
			</div>

			<div class="mt-4 flex justify-end gap-2">
				<button
					type="button"
					class="rounded-md border border-cyan-400/15 bg-slate-900/40 px-3 py-1.5 text-sm text-cyan-300/80 hover:text-cyan-100"
					onclick={onClose}
					disabled={busy}
				>
					Cancel
				</button>
				<button
					type="button"
					class="inline-flex items-center gap-2 rounded-md border border-cyan-400/50 bg-cyan-500/20 px-3 py-1.5 text-sm font-medium text-cyan-50 hover:bg-cyan-500/30 disabled:opacity-50"
					onclick={split}
					disabled={busy || k < 2 || k >= sourceSize}
					data-testid="cluster-split-confirm"
				>
					<Scissors class="h-4 w-4 {busy ? 'animate-spin' : ''}" />
					{busy ? 'Splitting…' : 'Split'}
				</button>
			</div>
		</div>
	</div>
{/if}
