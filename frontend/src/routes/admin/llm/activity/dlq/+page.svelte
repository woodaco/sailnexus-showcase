<script lang="ts">
	/**
	 * Dead-letter queue admin for the LLM activity stream.
	 *
	 * Lists the last 10 entries on `llm:activity:dlq`. Replay republishes
	 * the original payload back to the main stream so the consumer picks
	 * it up; drop deletes the entry without replaying.
	 */
	import { onMount } from 'svelte';
	import {
		llmActivityDiagnosticsService,
		type LlmActivityDiagnostics
	} from '$lib/services/llmActivityDiagnosticsService';
	import { showConfirm } from '$lib/stores/confirmDialog.svelte';

	let diag = $state<LlmActivityDiagnostics | null>(null);
	let loading = $state(false);
	let error = $state<string | null>(null);
	let busyId = $state<string | null>(null);
	let toast = $state<string | null>(null);

	async function refresh() {
		loading = true;
		error = null;
		try {
			const resp = await llmActivityDiagnosticsService.get();
			if (resp.success && resp.data) {
				diag = resp.data;
			} else {
				error = resp.error ?? 'Failed to load diagnostics';
			}
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to load';
		} finally {
			loading = false;
		}
	}

	async function replay(streamId: string) {
		busyId = streamId;
		try {
			const resp = await llmActivityDiagnosticsService.replayDlq(streamId);
			toast = resp.success ? `Replayed ${streamId}` : `Replay failed: ${resp.error ?? 'unknown'}`;
			await refresh();
		} finally {
			busyId = null;
			setTimeout(() => (toast = null), 3000);
		}
	}

	async function drop(streamId: string) {
		const ok = await showConfirm({
			title: 'Drop DLQ entry?',
			message: `Drop DLQ entry ${streamId}? This cannot be undone.`,
			confirmLabel: 'Drop',
			variant: 'destructive'
		});
		if (!ok) return;
		busyId = streamId;
		try {
			const resp = await llmActivityDiagnosticsService.dropDlq(streamId);
			toast = resp.success ? `Dropped ${streamId}` : `Drop failed: ${resp.error ?? 'unknown'}`;
			await refresh();
		} finally {
			busyId = null;
			setTimeout(() => (toast = null), 3000);
		}
	}

	onMount(refresh);
</script>

<svelte:head>
	<title>LLM Activity DLQ</title>
</svelte:head>

<div class="flex h-[calc(100vh-3.5rem)] flex-col gap-4 p-4">
	<header class="flex items-end justify-between">
		<div>
			<h1 class="text-xl font-semibold text-slate-100">LLM Activity DLQ</h1>
			<p class="text-xs text-slate-400">
				Dead-letter queue for envelopes that exceeded the redelivery budget on
				<code class="text-slate-300">llm:activity</code>. Replay republishes; drop deletes.
			</p>
		</div>
		<button
			class="rounded-md border border-white/10 px-3 py-1 text-xs text-slate-200 hover:bg-white/5 disabled:opacity-50"
			disabled={loading}
			onclick={refresh}
		>
			{loading ? 'Loading…' : 'Refresh'}
		</button>
	</header>

	{#if error}
		<div role="alert" class="rounded-md border border-rose-500/30 bg-rose-500/10 px-3 py-2 text-xs text-rose-200">
			{error}
		</div>
	{/if}

	{#if toast}
		<div role="status" class="rounded-md border border-emerald-500/30 bg-emerald-500/10 px-3 py-2 text-xs text-emerald-200">
			{toast}
		</div>
	{/if}

	{#if diag}
		<section class="grid grid-cols-1 gap-3 md:grid-cols-4">
			<div class="rounded-md border border-white/5 bg-slate-900/40 p-3">
				<div class="text-[10px] uppercase tracking-wide text-slate-500">DLQ Length</div>
				<div class="font-mono text-lg text-rose-300">{diag.stream.dlqLength}</div>
			</div>
			<div class="rounded-md border border-white/5 bg-slate-900/40 p-3">
				<div class="text-[10px] uppercase tracking-wide text-slate-500">Stream Length</div>
				<div class="font-mono text-lg text-slate-200">{diag.stream.length}</div>
			</div>
			<div class="rounded-md border border-white/5 bg-slate-900/40 p-3">
				<div class="text-[10px] uppercase tracking-wide text-slate-500">Pending</div>
				<div class="font-mono text-lg text-amber-300">{diag.stream.pendingTotal}</div>
			</div>
			<div class="rounded-md border border-white/5 bg-slate-900/40 p-3">
				<div class="text-[10px] uppercase tracking-wide text-slate-500">Oldest Pending</div>
				<div class="font-mono text-lg text-slate-200">
					{diag.stream.oldestPendingMs == null ? '—' : `${Math.round(diag.stream.oldestPendingMs / 1000)}s`}
				</div>
			</div>
		</section>

		<section class="flex-1 overflow-auto rounded-lg border border-white/5 bg-slate-900/40">
			<table class="w-full text-left text-xs">
				<thead class="border-b border-white/5 bg-slate-900/80 text-[10px] uppercase tracking-wider text-slate-500">
					<tr>
						<th class="px-3 py-2">Stream ID</th>
						<th class="px-3 py-2">Kind</th>
						<th class="px-3 py-2">Event ID</th>
						<th class="px-3 py-2">Occurred</th>
						<th class="px-3 py-2">Reason</th>
						<th class="px-3 py-2 text-right">Actions</th>
					</tr>
				</thead>
				<tbody>
					{#each diag.dlqTail as entry (entry.streamId)}
						<tr class="border-b border-white/[0.03] hover:bg-white/[0.02]">
							<td class="px-3 py-2 font-mono text-slate-300">{entry.streamId}</td>
							<td class="px-3 py-2 text-violet-300">{entry.kind ?? '—'}</td>
							<td class="px-3 py-2 font-mono text-[10px] text-slate-400" title={entry.eventId ?? ''}>
								{entry.eventId ? entry.eventId.slice(0, 12) + '…' : '—'}
							</td>
							<td class="px-3 py-2 text-slate-400">{entry.occurredAt ?? '—'}</td>
							<td class="px-3 py-2 text-rose-200">{entry.reason ?? '—'}</td>
							<td class="px-3 py-2 text-right">
								<button
									class="mr-2 rounded border border-emerald-500/30 px-2 py-0.5 text-emerald-300 hover:bg-emerald-500/10 disabled:opacity-40"
									disabled={busyId === entry.streamId}
									onclick={() => replay(entry.streamId)}
								>
									Replay
								</button>
								<button
									class="rounded border border-rose-500/30 px-2 py-0.5 text-rose-300 hover:bg-rose-500/10 disabled:opacity-40"
									disabled={busyId === entry.streamId}
									onclick={() => drop(entry.streamId)}
								>
									Drop
								</button>
							</td>
						</tr>
					{:else}
						<tr>
							<td colspan="6" class="px-3 py-8 text-center text-slate-500">
								DLQ is empty — the consumer hasn't given up on anything yet.
							</td>
						</tr>
					{/each}
				</tbody>
			</table>
		</section>
	{/if}
</div>
