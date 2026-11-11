<script lang="ts">
	import { CheckCircle2, Loader2, X } from '@lucide/svelte';
	import { clusterAdminStore } from '$lib/stores/clusterAdminStore.svelte';

	const progress = $derived(clusterAdminStore.state.reclusterProgress);

	function fmtSec(ms: number): string {
		return `${(ms / 1000).toFixed(1)}s`;
	}
</script>

{#if progress}
	<aside
		class="rounded-lg border p-3"
		class:border-cyan-400={progress.stage !== 'finished'}
		class:border-emerald-400={progress.stage === 'finished'}
		class:bg-cyan-400-10={progress.stage !== 'finished'}
		class:bg-emerald-400-10={progress.stage === 'finished'}
		data-testid="cluster-recluster-progress"
		data-progress-stage={progress.stage}
	>
		<header class="flex items-center justify-between gap-2">
			<div class="flex items-center gap-2 text-sm">
				{#if progress.stage === 'finished'}
					<CheckCircle2 class="h-4 w-4 text-emerald-300" />
					<span class="font-medium text-emerald-100">Recluster complete</span>
				{:else}
					<Loader2 class="h-4 w-4 animate-spin text-cyan-300" />
					<span class="font-medium text-cyan-100">Reclustering — {progress.stage}</span>
				{/if}
				<span class="font-mono text-[11px] text-cyan-300/70">{progress.analysisId}</span>
			</div>
			<button
				type="button"
				class="rounded p-0.5 text-cyan-300/60 hover:bg-cyan-400/10 hover:text-cyan-100"
				onclick={() => clusterAdminStore.dismissProgress()}
				title="Dismiss"
			>
				<X class="h-3.5 w-3.5" />
			</button>
		</header>

		<div
			class="mt-2 h-1.5 overflow-hidden rounded bg-slate-900/80"
			role="progressbar"
			aria-valuemin="0"
			aria-valuemax="100"
			aria-valuenow={progress.percent}
		>
			<div
				class="h-full transition-all duration-500"
				class:bg-cyan-400={progress.stage !== 'finished'}
				class:bg-emerald-400={progress.stage === 'finished'}
				style="width: {progress.percent}%"
				data-testid="cluster-progress-bar"
			></div>
		</div>

		<dl class="mt-2 grid grid-cols-3 gap-2 text-[11px]">
			<div>
				<dt class="text-cyan-300/60">Percent</dt>
				<dd class="font-mono text-cyan-100">{progress.percent.toFixed(0)}%</dd>
			</div>
			{#if progress.finishedClusters !== null}
				<div>
					<dt class="text-cyan-300/60">Clusters</dt>
					<dd class="font-mono text-cyan-100">{progress.finishedClusters}</dd>
				</div>
				{#if progress.finishedSilhouette !== null}
					<div>
						<dt class="text-cyan-300/60">Silhouette</dt>
						<dd class="font-mono text-cyan-100">{progress.finishedSilhouette.toFixed(3)}</dd>
					</div>
				{/if}
			{:else}
				<div>
					<dt class="text-cyan-300/60">Elapsed</dt>
					<dd class="font-mono text-cyan-100">{fmtSec(Date.now() - progress.startedAt)}</dd>
				</div>
				<div></div>
			{/if}
		</dl>

		{#if progress.message}
			<p class="mt-1 text-[11px] text-cyan-200/80">{progress.message}</p>
		{/if}
	</aside>
{/if}

<style>
	.bg-cyan-400-10 {
		background-color: color-mix(in oklab, var(--color-cyan-400) 10%, transparent);
	}
	.bg-emerald-400-10 {
		background-color: color-mix(in oklab, var(--color-emerald-400) 10%, transparent);
	}
</style>
