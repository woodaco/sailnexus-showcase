<script lang="ts">
	import { onMount } from 'svelte';
	import { CheckCircle2, Database, FileSearch, Hammer, RefreshCw } from '@lucide/svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError
	} from '$lib/components/admin/shell';
	import {
		previewBoatNormalization,
		startBoatNormalization,
		pollBoatNormalizationRun,
		type NormalizationStats,
		type BoatNormalizationRunProgress
	} from '$lib/services/boatNormalizationService';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('BoatNormalizationPage');
	const VERIFY_TEXT = 'NORMALIZE';

	let preview = $state<NormalizationStats | null>(null);
	let lastRun = $state<BoatNormalizationRunProgress | null>(null);
	let lastRunAt = $state<Date | null>(null);
	let activeRun = $state<BoatNormalizationRunProgress | null>(null);
	let previewLoading = $state(true);
	let runLoading = $state(false);
	let previewError = $state<string | null>(null);
	let confirmOpen = $state(false);
	let verifyInput = $state('');

	// Poll cadence for the in-flight run. 2s keeps the UI responsive without
	// hammering Redis (the job batches 500 rows at a time, so progress updates
	// arrive at roughly that cadence too).
	const POLL_INTERVAL_MS = 2000;
	const POLL_MAX_DURATION_MS = 30 * 60 * 1000; // 30 minutes — well past any realistic run.

	async function loadPreview() {
		previewLoading = true;
		previewError = null;
		try {
			preview = await previewBoatNormalization();
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Failed to load preview';
			previewError = msg;
			log.error('preview failed', { err });
		} finally {
			previewLoading = false;
		}
	}

	onMount(loadPreview);

	let verifyInputEl: HTMLInputElement | null = $state(null);

	function openConfirm() {
		if (!preview || preview.listingsUpdated + preview.boatsUpdated === 0) return;
		confirmOpen = true;
		verifyInput = '';
		queueMicrotask(() => verifyInputEl?.focus());
	}

	function closeConfirm() {
		confirmOpen = false;
		verifyInput = '';
	}

	function handleDialogKeydown(e: KeyboardEvent) {
		if (!confirmOpen || runLoading) return;
		if (e.key === 'Escape') closeConfirm();
		else if (e.key === 'Enter' && verifyOk) void applyNormalization();
	}

	async function applyNormalization() {
		if (verifyInput.trim() !== VERIFY_TEXT) return;
		runLoading = true;
		try {
			const started = await startBoatNormalization();
			activeRun = started.progress;
			closeConfirm();

			const final = await waitForRunCompletion(started.runId);
			activeRun = null;

			if (final.status === 'Failed') {
				toastStore.error('Normalization failed', final.errorMessage ?? 'Run failed');
				log.error('run failed', { errorMessage: final.errorMessage });
				return;
			}

			lastRun = final;
			lastRunAt = final.completedAt ? new Date(final.completedAt) : new Date();
			toastStore.success(
				'Normalization applied',
				`Updated ${final.listingsUpdated} listings and ${final.boatsUpdated} boats.`
			);
			// Refresh preview — should now read as 0/0.
			await loadPreview();
		} catch (err) {
			activeRun = null;
			const msg = err instanceof Error ? err.message : 'Apply failed';
			toastStore.error('Normalization failed', msg);
			log.error('run failed', { err });
		} finally {
			runLoading = false;
		}
	}

	async function waitForRunCompletion(runId: string): Promise<BoatNormalizationRunProgress> {
		const startedPollingAt = Date.now();
		while (Date.now() - startedPollingAt < POLL_MAX_DURATION_MS) {
			await new Promise((r) => setTimeout(r, POLL_INTERVAL_MS));
			const snapshot = await pollBoatNormalizationRun(runId);
			if (!snapshot) {
				throw new Error('Lost track of run — progress key expired before completion');
			}
			activeRun = snapshot;
			if (snapshot.status === 'Completed' || snapshot.status === 'Failed') {
				return snapshot;
			}
		}
		throw new Error('Run did not complete within the polling window');
	}

	const totalPending = $derived(
		preview ? preview.listingsUpdated + preview.boatsUpdated : 0
	);

	const canApply = $derived(totalPending > 0 && !previewLoading && !runLoading);
	const verifyOk = $derived(verifyInput.trim() === VERIFY_TEXT);

	function fmt(n: number): string {
		return n.toLocaleString();
	}
</script>

<svelte:head>
	<title>Boat normalization — Admin</title>
</svelte:head>

<AdminPage
	title="Boat normalization"
	description="One-shot maintenance: collapse historical Make/Model casing onto the canonical alias map. Idempotent — only writes rows that actually change."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Intelligence' },
		{ label: 'Boat normalization' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={loadPreview}
			disabled={previewLoading || runLoading}
		>
			<RefreshCw class="h-4 w-4 {previewLoading ? 'animate-spin' : ''}" />
			Re-scan
		</button>
	{/snippet}

	<div class="flex flex-col gap-6" data-testid="boat-normalization-page">
		<AdminSection
			title="Dry-run preview"
			description="Scan every Boat + BoatListing row and report how many would change."
		>
			{#if previewLoading}
				<AdminLoading label="Scanning rows…" />
			{:else if previewError}
				<AdminError
					title="Couldn't load preview"
					message={previewError}
					onRetry={loadPreview}
				/>
			{:else if preview}
				<div class="grid grid-cols-2 gap-3 md:grid-cols-4">
					<div class="rounded-lg border border-cyan-400/15 bg-slate-900/40 p-3">
						<div class="flex items-center gap-2 text-xs uppercase tracking-wide text-cyan-300/70">
							<Database class="h-3.5 w-3.5" />
							Listings scanned
						</div>
						<div class="mt-1 font-mono text-2xl font-semibold text-cyan-50">
							{fmt(preview.listingsScanned)}
						</div>
					</div>
					<div class="rounded-lg border border-cyan-400/15 bg-slate-900/40 p-3">
						<div class="flex items-center gap-2 text-xs uppercase tracking-wide text-cyan-300/70">
							<FileSearch class="h-3.5 w-3.5" />
							Listings updated
						</div>
						<div
							class="mt-1 font-mono text-2xl font-semibold"
							class:text-amber-200={preview.listingsUpdated > 0}
							class:text-emerald-200={preview.listingsUpdated === 0}
							data-testid="listings-updated"
						>
							{fmt(preview.listingsUpdated)}
						</div>
					</div>
					<div class="rounded-lg border border-cyan-400/15 bg-slate-900/40 p-3">
						<div class="flex items-center gap-2 text-xs uppercase tracking-wide text-cyan-300/70">
							<Database class="h-3.5 w-3.5" />
							Boats scanned
						</div>
						<div class="mt-1 font-mono text-2xl font-semibold text-cyan-50">
							{fmt(preview.boatsScanned)}
						</div>
					</div>
					<div class="rounded-lg border border-cyan-400/15 bg-slate-900/40 p-3">
						<div class="flex items-center gap-2 text-xs uppercase tracking-wide text-cyan-300/70">
							<FileSearch class="h-3.5 w-3.5" />
							Boats updated
						</div>
						<div
							class="mt-1 font-mono text-2xl font-semibold"
							class:text-amber-200={preview.boatsUpdated > 0}
							class:text-emerald-200={preview.boatsUpdated === 0}
							data-testid="boats-updated"
						>
							{fmt(preview.boatsUpdated)}
						</div>
					</div>
				</div>

				{#if totalPending === 0}
					<div
						role="status"
						class="mt-4 flex items-center gap-2 rounded-md border border-emerald-400/30 bg-emerald-400/10 px-3 py-2 text-sm text-emerald-200"
					>
						<CheckCircle2 class="h-4 w-4" aria-hidden="true" />
						All rows are already normalized. Nothing to apply.
					</div>
				{:else}
					<div
						class="mt-4 flex flex-col gap-3 rounded-md border border-amber-400/30 bg-amber-400/10 px-3 py-3 text-sm text-amber-100 sm:flex-row sm:items-center sm:justify-between"
					>
						<div class="flex items-center gap-2">
							<Hammer class="h-4 w-4" aria-hidden="true" />
							{fmt(totalPending)} rows would be rewritten.
						</div>
						<button
							type="button"
							class="inline-flex items-center gap-2 rounded-md border border-amber-400/50 bg-amber-400/20 px-3 py-1.5 text-sm font-medium text-amber-50 hover:bg-amber-400/30 disabled:opacity-50"
							onclick={openConfirm}
							disabled={!canApply}
							data-testid="apply-button"
						>
							Apply normalization
						</button>
					</div>
				{/if}
			{/if}
		</AdminSection>

		{#if activeRun}
			<AdminSection title="Run in progress">
				<dl class="grid grid-cols-2 gap-3 text-sm md:grid-cols-4">
					<div>
						<dt class="text-xs uppercase tracking-wide text-cyan-300/60">Status</dt>
						<dd class="font-mono text-amber-200" data-testid="active-run-status">
							{activeRun.status}
						</dd>
					</div>
					<div>
						<dt class="text-xs uppercase tracking-wide text-cyan-300/60">Listings</dt>
						<dd class="font-mono text-cyan-100">
							{fmt(activeRun.listingsUpdated)} / {fmt(activeRun.listingsScanned)}
						</dd>
					</div>
					<div>
						<dt class="text-xs uppercase tracking-wide text-cyan-300/60">Boats</dt>
						<dd class="font-mono text-cyan-100">
							{fmt(activeRun.boatsUpdated)} / {fmt(activeRun.boatsScanned)}
						</dd>
					</div>
					<div>
						<dt class="text-xs uppercase tracking-wide text-cyan-300/60">Run ID</dt>
						<dd class="font-mono text-xs text-cyan-300/70">{activeRun.runId}</dd>
					</div>
				</dl>
			</AdminSection>
		{/if}

		{#if lastRun && lastRunAt}
			<AdminSection title="Last run">
				<dl class="grid grid-cols-2 gap-3 text-sm md:grid-cols-4">
					<div>
						<dt class="text-xs uppercase tracking-wide text-cyan-300/60">When</dt>
						<dd class="font-mono text-cyan-100" data-testid="last-run-at">
							{lastRunAt.toLocaleString()}
						</dd>
					</div>
					<div>
						<dt class="text-xs uppercase tracking-wide text-cyan-300/60">Listings</dt>
						<dd class="font-mono text-cyan-100">
							{fmt(lastRun.listingsUpdated)} / {fmt(lastRun.listingsScanned)}
						</dd>
					</div>
					<div>
						<dt class="text-xs uppercase tracking-wide text-cyan-300/60">Boats</dt>
						<dd class="font-mono text-cyan-100">
							{fmt(lastRun.boatsUpdated)} / {fmt(lastRun.boatsScanned)}
						</dd>
					</div>
					<div>
						<dt class="text-xs uppercase tracking-wide text-cyan-300/60">Mode</dt>
						<dd class="font-mono text-emerald-200">applied</dd>
					</div>
				</dl>
			</AdminSection>
		{/if}

		<AdminSection title="Notes">
			<ul class="list-disc space-y-1 pl-5 text-sm text-cyan-300/80">
				<li>
					Backed by <code class="rounded bg-slate-900/60 px-1 text-xs">BoatDataNormalizer</code> — the
					same canonical alias map used at scrape-time for new rows.
				</li>
				<li>
					Operation is idempotent. Re-running with no pending changes is a no-op.
				</li>
				<li>
					Apply enqueues a background Hangfire job and polls progress; the UI stays responsive
					even on very large datasets.
				</li>
			</ul>
		</AdminSection>
	</div>
</AdminPage>

<svelte:window onkeydown={handleDialogKeydown} />

{#if confirmOpen}
	<div
		class="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/70 backdrop-blur-sm"
		role="presentation"
		onclick={(e) => {
			if (e.target === e.currentTarget && !runLoading) closeConfirm();
		}}
	>
		<div
			class="w-full max-w-md rounded-lg border border-amber-400/30 bg-slate-950 p-5 shadow-xl"
			role="dialog"
			aria-modal="true"
			aria-labelledby="normalize-confirm-title"
			data-testid="normalize-confirm-dialog"
		>
			<h2 id="normalize-confirm-title" class="mb-1 text-base font-semibold text-amber-200">
				Apply normalization?
			</h2>
			<p class="mb-3 text-sm text-cyan-300/70">
				{fmt(totalPending)} rows will be rewritten. This action is idempotent but writes directly
				to <code class="rounded bg-slate-900/60 px-1 text-xs">Boats</code> and
				<code class="rounded bg-slate-900/60 px-1 text-xs">BoatListings</code>. Type
				<strong class="text-amber-100">{VERIFY_TEXT}</strong> to confirm.
			</p>
			<label for="normalize-verify" class="sr-only">Type {VERIFY_TEXT} to confirm</label>
			<input
				id="normalize-verify"
				type="text"
				bind:value={verifyInput}
				bind:this={verifyInputEl}
				autocomplete="off"
				spellcheck="false"
				placeholder={VERIFY_TEXT}
				class="mb-4 w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-2 text-sm font-mono text-cyan-100 placeholder-cyan-300/30 focus:border-amber-400/60 focus:outline-none"
				data-testid="normalize-verify-input"
			/>
			<div class="flex justify-end gap-2">
				<button
					type="button"
					class="rounded-md border border-cyan-400/20 bg-slate-900/40 px-3 py-1.5 text-sm text-cyan-200 hover:text-cyan-100"
					onclick={closeConfirm}
					disabled={runLoading}
				>
					Cancel
				</button>
				<button
					type="button"
					class="rounded-md border border-amber-400/40 bg-amber-500/20 px-3 py-1.5 text-sm font-medium text-amber-100 hover:bg-amber-500/30 disabled:opacity-40"
					onclick={applyNormalization}
					disabled={!verifyOk || runLoading}
					data-testid="normalize-confirm-button"
				>
					{runLoading ? 'Applying…' : 'Apply'}
				</button>
			</div>
		</div>
	</div>
{/if}
