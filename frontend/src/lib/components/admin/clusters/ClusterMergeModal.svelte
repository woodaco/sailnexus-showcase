<script lang="ts">
	import { onMount } from 'svelte';
	import { GitMerge, X } from '@lucide/svelte';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('ClusterMergeModal');

	interface Props {
		open: boolean;
		sourceKey: string;
		sourceLabel: string;
		onClose: () => void;
		onMerged?: (targetKey: string) => void;
	}
	let { open, sourceKey, sourceLabel, onClose, onMerged }: Props = $props();

	let targetKey = $state<string | null>(null);
	let busy = $state(false);

	const list = $derived(clusterAdminStore.state.list);
	const candidates = $derived(
		(list.data?.items ?? []).filter((c) => c.key !== sourceKey)
	);

	onMount(() => {
		// Make sure we have a populated candidate list for the picker. This
		// uses the cached browse list if the user already visited Browse,
		// otherwise loads a generous page of 100.
		if (!list.data || list.data.items.length === 0) {
			clusterAdminStore.loadList({ page: 1, pageSize: 100, sort: 'size' });
		}
	});

	async function merge() {
		if (!targetKey) return;
		busy = true;
		try {
			await clusterAdminStore.mergeInto(sourceKey, targetKey);
			toastStore.success('Clusters merged', `${sourceKey} → ${targetKey}`);
			onMerged?.(targetKey);
			onClose();
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Merge failed';
			toastStore.error('Could not merge clusters', msg);
			log.error('merge failed', { err });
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
		aria-labelledby="cluster-merge-modal-title"
		data-testid="cluster-merge-modal"
	>
		<div class="w-full max-w-md rounded-lg border border-cyan-400/30 bg-slate-900 p-4 shadow-xl">
			<header class="mb-3 flex items-center justify-between">
				<h2 id="cluster-merge-modal-title" class="flex items-center gap-2 text-base font-semibold text-cyan-50">
					<GitMerge class="h-4 w-4" />
					Merge cluster into…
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
				Moving every member from <span class="font-mono text-cyan-100">{sourceLabel}</span> into the
				target cluster, then deleting the source. This is reversible only by re-running the
				clustering pipeline.
			</p>

			<label class="mb-3 block text-xs font-medium text-cyan-200">
				Target cluster
				<select
					class="mt-1 w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-2 py-1.5 text-sm text-cyan-100"
					bind:value={targetKey}
					data-testid="cluster-merge-target"
				>
					<option value={null}>— pick a target —</option>
					{#each candidates as c (c.key)}
						<option value={c.key}>{c.label || c.key} ({c.size})</option>
					{/each}
				</select>
			</label>

			<div class="flex justify-end gap-2">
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
					onclick={merge}
					disabled={busy || !targetKey}
					data-testid="cluster-merge-confirm"
				>
					<GitMerge class="h-4 w-4 {busy ? 'animate-spin' : ''}" />
					{busy ? 'Merging…' : 'Merge'}
				</button>
			</div>
		</div>
	</div>
{/if}
