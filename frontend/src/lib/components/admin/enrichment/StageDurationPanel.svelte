<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import {
		apiService,
		type EnrichmentStageDurationSummary
	} from '$lib/services/apiService';
	import { logger } from '$lib/utils/logger';
	import { Button } from '$lib/components/ui/button';

	/**
	 * Stage-duration drilldown for the admin enrichment dashboard. Polls the
	 * controller-backed sliding-window collector
	 * (`/api/boatenrichment/stage-durations`) and renders a per-stage
	 * p50/p95/p99 horizontal bar chart so an operator can see at a glance
	 * which pipeline stage is dragging.
	 *
	 * The bars are pure SVG — no chart-library dependency. Width is scaled
	 * to the global max across all stages so the visual ranks stages by
	 * absolute latency rather than per-stage proportion.
	 */

	interface Props {
		/** When the dashboard knows the feature flag is off, hide the polling
		 * spinner and just show an inert empty state. */
		disabled?: boolean;
	}

	let { disabled = false }: Props = $props();

	const WINDOW_OPTIONS: Array<{ hours: number; label: string }> = [
		{ hours: 1, label: '1h' },
		{ hours: 6, label: '6h' },
		{ hours: 24, label: '24h' }
	];

	const REFRESH_MS = 15_000;

	let windowHours = $state<number>(24);
	let summaries = $state<EnrichmentStageDurationSummary[]>([]);
	let loading = $state(false);
	let error = $state<string | null>(null);
	let lastUpdated = $state<Date | null>(null);

	let timer: ReturnType<typeof setInterval> | null = null;
	let abort: AbortController | null = null;

	const globalMax = $derived.by(() => {
		let m = 0;
		for (const s of summaries) {
			if (s.maxMs != null && s.maxMs > m) m = s.maxMs;
		}
		return m;
	});

	const hasAnySamples = $derived(summaries.some((s) => s.count > 0));

	async function load(): Promise<void> {
		if (disabled) return;
		abort?.abort();
		const ac = new AbortController();
		abort = ac;
		loading = true;
		try {
			const resp = await apiService.getEnrichmentStageDurations(windowHours);
			if (ac.signal.aborted) return;
			if (!resp.success || !resp.data) {
				error = resp.error ?? 'Failed to load stage durations';
				logger.warn('[enrichment-stage-duration] load failed', {
					statusCode: resp.statusCode,
					error: resp.error
				});
				return;
			}
			summaries = resp.data;
			lastUpdated = new Date();
			error = null;
		} catch (e) {
			if (ac.signal.aborted) return;
			error = e instanceof Error ? e.message : String(e);
			logger.error('[enrichment-stage-duration] load threw', {
				message: e instanceof Error ? e.message : String(e)
			});
		} finally {
			if (!ac.signal.aborted) loading = false;
		}
	}

	function setWindow(hours: number): void {
		if (hours === windowHours) return;
		windowHours = hours;
		void load();
	}

	function formatMs(value: number | null): string {
		if (value == null) return '—';
		if (value < 1) return `${value.toFixed(2)} ms`;
		if (value < 1000) return `${Math.round(value)} ms`;
		return `${(value / 1000).toFixed(2)} s`;
	}

	function barWidthPct(value: number | null): number {
		if (value == null || globalMax <= 0) return 0;
		return Math.max(2, Math.min(100, (value / globalMax) * 100));
	}

	onMount(() => {
		void load();
		if (!disabled) {
			timer = setInterval(() => void load(), REFRESH_MS);
		}
	});

	onDestroy(() => {
		if (timer) clearInterval(timer);
		abort?.abort();
	});
</script>

<section
	class="rounded-md border bg-card p-4"
	aria-label="Enrichment stage duration histogram"
>
	<header class="mb-3 flex flex-wrap items-center justify-between gap-2">
		<div>
			<h2 class="text-sm font-semibold">Stage duration percentiles</h2>
			<p class="text-xs text-muted-foreground">
				Per-stage p50 / p95 / p99 over the selected window. Source:
				<code class="font-mono">enrichment_stage_duration_ms</code>.
			</p>
		</div>
		<div class="flex items-center gap-2">
			<div
				class="inline-flex rounded-md border bg-background p-0.5"
				role="tablist"
				aria-label="Time window"
			>
				{#each WINDOW_OPTIONS as opt (opt.hours)}
					<button
						type="button"
						role="tab"
						aria-selected={windowHours === opt.hours}
						class="rounded px-2 py-1 text-xs font-medium transition-colors {windowHours ===
						opt.hours
							? 'bg-primary text-primary-foreground'
							: 'text-muted-foreground hover:text-foreground'}"
						onclick={() => setWindow(opt.hours)}
						disabled={disabled || loading}
					>
						{opt.label}
					</button>
				{/each}
			</div>
			<Button
				variant="outline"
				size="sm"
				onclick={() => void load()}
				disabled={disabled || loading}
			>
				{loading ? 'Refreshing…' : 'Refresh'}
			</Button>
		</div>
	</header>

	{#if error}
		<div
			role="alert"
			class="mb-3 rounded border border-destructive/40 bg-destructive/10 p-2 text-xs text-destructive"
		>
			{error}
		</div>
	{/if}

	{#if !hasAnySamples}
		<div class="py-6 text-center text-sm text-muted-foreground">
			{#if disabled}
				Enrichment is disabled; no samples to show.
			{:else if loading}
				Loading…
			{:else}
				No enrichment stages have completed in the last {WINDOW_OPTIONS.find(
					(o) => o.hours === windowHours
				)?.label}.
			{/if}
		</div>
	{:else}
		<div class="space-y-3">
			{#each summaries as row (row.stage)}
				<div class="space-y-1">
					<div class="flex items-center justify-between text-xs">
						<span class="font-medium">{row.stage}</span>
						<span class="text-muted-foreground">
							n={row.count} · max {formatMs(row.maxMs)}
						</span>
					</div>
					{#if row.count === 0}
						<div class="rounded bg-muted/40 px-2 py-1 text-xs text-muted-foreground">
							no samples
						</div>
					{:else}
						<div class="space-y-0.5" aria-label={`${row.stage} percentiles`}>
							<div class="flex items-center gap-2 text-xs">
								<span class="w-8 text-muted-foreground">p50</span>
								<div class="relative h-3 flex-1 rounded bg-muted">
									<div
										class="absolute inset-y-0 left-0 rounded bg-emerald-500/70"
										style="width: {barWidthPct(row.p50Ms)}%"
									></div>
								</div>
								<span class="w-20 text-right font-mono">{formatMs(row.p50Ms)}</span>
							</div>
							<div class="flex items-center gap-2 text-xs">
								<span class="w-8 text-muted-foreground">p95</span>
								<div class="relative h-3 flex-1 rounded bg-muted">
									<div
										class="absolute inset-y-0 left-0 rounded bg-amber-500/70"
										style="width: {barWidthPct(row.p95Ms)}%"
									></div>
								</div>
								<span class="w-20 text-right font-mono">{formatMs(row.p95Ms)}</span>
							</div>
							<div class="flex items-center gap-2 text-xs">
								<span class="w-8 text-muted-foreground">p99</span>
								<div class="relative h-3 flex-1 rounded bg-muted">
									<div
										class="absolute inset-y-0 left-0 rounded bg-rose-500/70"
										style="width: {barWidthPct(row.p99Ms)}%"
									></div>
								</div>
								<span class="w-20 text-right font-mono">{formatMs(row.p99Ms)}</span>
							</div>
						</div>
					{/if}
				</div>
			{/each}
		</div>
	{/if}

	{#if lastUpdated}
		<div class="mt-3 text-right text-[10px] text-muted-foreground">
			Updated {lastUpdated.toLocaleTimeString()} · refreshes every {Math.round(
				REFRESH_MS / 1000
			)}s
		</div>
	{/if}
</section>
