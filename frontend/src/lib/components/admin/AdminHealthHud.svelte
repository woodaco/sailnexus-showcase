<script lang="ts">
	/**
	 * Admin dashboard health HUD (plan §8.1 band 1).
	 *
	 * Five click-through status pills: Scrapers / Enrichment / LLM / Database
	 * / Queues. Each surfaces a status (ok / degraded / down / unknown) sourced
	 * from `GET /api/admin/health` (AdminHealthController). Polled at the
	 * 'medium' cadence; pauses while the document is hidden via
	 * useAdminPolling.
	 *
	 * The HUD is the operator's first read of the system on login — its only
	 * job is to make it obvious within 1 second whether something needs
	 * attention.
	 */
	import { onMount } from 'svelte';
	import { ChevronRight, RefreshCw } from '@lucide/svelte';
	import { apiService } from '$lib/services/apiService';
	import { logger } from '$lib/utils/logger';
	import { AdminStatusBadge, useAdminPolling } from '$lib/components/admin/shell';

	interface HealthPill {
		state: 'ok' | 'degraded' | 'down' | 'unknown';
		message: string;
		detailUrl: string;
		count?: number | null;
	}

	interface HealthOverview {
		scrapers: HealthPill;
		enrichment: HealthPill;
		llm: HealthPill;
		database: HealthPill;
		queues: HealthPill;
		asOfUtc: string;
	}

	let overview = $state<HealthOverview | null>(null);
	let loading = $state(true);
	let error = $state<string | null>(null);

	async function load() {
		try {
			const resp = await apiService.get<HealthOverview>('/api/admin/health');
			if (resp.success && resp.data) {
				// Backend uses PascalCase via record DTOs; .NET serialiser maps
				// them to camelCase by default for the JSON response.
				overview = resp.data;
				error = null;
			} else if (resp.statusCode === 404) {
				// Endpoint not on this build — surface unknown across the
				// board so the HUD doesn't disappear silently.
				error = null;
				overview = null;
			} else {
				error = resp.error ?? 'Failed to load admin health';
			}
		} catch (err) {
			logger.error('Admin health load failed', err as Record<string, unknown>);
			error = err instanceof Error ? err.message : 'Failed to load admin health';
		} finally {
			loading = false;
		}
	}

	const polling = useAdminPolling('medium', load);

	onMount(() => {
		void load();
	});

	const pills = $derived.by<Array<{ key: string; title: string; pill: HealthPill }>>(() => {
		if (!overview) return [];
		return [
			{ key: 'scrapers', title: 'Scrapers', pill: overview.scrapers },
			{ key: 'enrichment', title: 'Enrichment', pill: overview.enrichment },
			{ key: 'llm', title: 'LLM', pill: overview.llm },
			{ key: 'database', title: 'Database', pill: overview.database },
			{ key: 'queues', title: 'Queues', pill: overview.queues }
		];
	});

	function stateRing(state: HealthPill['state']): string {
		switch (state) {
			case 'ok':
				return 'border-emerald-400/30 hover:border-emerald-400/60';
			case 'degraded':
				return 'border-amber-400/40 hover:border-amber-400/70';
			case 'down':
				return 'border-rose-500/50 hover:border-rose-500/80';
			default:
				return 'border-cyan-400/15 hover:border-cyan-400/40';
		}
	}
</script>

<section aria-label="Admin health HUD" class="rounded-xl border border-cyan-400/15 bg-slate-900/50 p-3 sm:p-4">
	<header class="mb-3 flex items-center justify-between gap-2">
		<div class="flex items-center gap-2">
			<h2 class="text-sm font-semibold text-cyan-100">System health</h2>
			{#if overview}
				<span class="text-[10px] text-cyan-300/60">
					updated {new Date(overview.asOfUtc).toLocaleTimeString()}
				</span>
			{/if}
		</div>
		<button
			type="button"
			class="inline-flex items-center gap-1 rounded-md border border-cyan-400/20 bg-cyan-400/5 px-1.5 py-1 text-[11px] text-cyan-200 hover:bg-cyan-400/10"
			onclick={() => polling.refresh()}
			aria-label="Refresh system health"
		>
			<RefreshCw class="h-3 w-3 {loading ? 'animate-spin' : ''}" aria-hidden="true" />
			Refresh
		</button>
	</header>

	{#if loading && !overview}
		<div class="grid grid-cols-2 gap-2 sm:grid-cols-5">
			{#each Array(5) as _, i (i)}
				<div class="h-[88px] animate-pulse rounded-lg border border-cyan-400/10 bg-slate-900/40"></div>
			{/each}
		</div>
	{:else if error}
		<div
			role="alert"
			class="rounded-md border border-rose-500/30 bg-rose-500/10 p-3 text-xs text-rose-200"
		>
			{error}
		</div>
	{:else if overview}
		<div class="grid grid-cols-2 gap-2 sm:grid-cols-5">
			{#each pills as p (p.key)}
				<a
					href={p.pill.detailUrl}
					class="group flex flex-col gap-1.5 rounded-lg border bg-slate-900/40 p-2.5 transition-colors {stateRing(p.pill.state)}"
					aria-label={`${p.title}: ${p.pill.message}`}
				>
					<div class="flex items-center justify-between gap-1">
						<span class="text-[10px] font-semibold uppercase tracking-wide text-cyan-300/70">
							{p.title}
						</span>
						<ChevronRight
							class="h-3 w-3 text-cyan-300/40 transition-transform group-hover:translate-x-0.5 group-hover:text-cyan-200"
							aria-hidden="true"
						/>
					</div>
					<AdminStatusBadge state={p.pill.state} size="sm" />
					<p class="line-clamp-2 text-[11px] leading-snug text-cyan-100/80">
						{p.pill.message}
					</p>
				</a>
			{/each}
		</div>
	{/if}
</section>
