<script lang="ts">
	import { onMount } from 'svelte';
	import {
		AlertCircle,
		AlertTriangle,
		ExternalLink,
		Info,
		RefreshCw,
		Siren
	} from '@lucide/svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError,
		AdminEmpty
	} from '$lib/components/admin/shell';
	import { listIncidents, type Incident, type IncidentSeverity, type IncidentsResponse } from '$lib/services/incidentsService';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('IncidentsPage');

	let data = $state<IncidentsResponse | null>(null);
	let loading = $state(true);
	let loadError = $state<string | null>(null);

	let severityFilter = $state<Set<IncidentSeverity>>(new Set());

	async function load() {
		loading = true;
		loadError = null;
		try {
			const sev = severityFilter.size > 0 ? Array.from(severityFilter) : undefined;
			data = await listIncidents({ severity: sev, limit: 200 });
		} catch (err) {
			loadError = err instanceof Error ? err.message : 'Failed to load incidents';
			log.error('list incidents failed', { err });
		} finally {
			loading = false;
		}
	}

	onMount(() => {
		void load();
		const id = setInterval(() => void load(), 15000);
		return () => clearInterval(id);
	});

	function toggleSeverity(s: IncidentSeverity) {
		const next = new Set(severityFilter);
		if (next.has(s)) next.delete(s);
		else next.add(s);
		severityFilter = next;
		void load();
	}

	function ageOf(opened: string): string {
		const t = new Date(opened).getTime();
		const sec = Math.max(0, Math.floor((Date.now() - t) / 1000));
		if (sec < 60) return `${sec}s ago`;
		const min = Math.floor(sec / 60);
		if (min < 60) return `${min}m ago`;
		const hr = Math.floor(min / 60);
		if (hr < 24) return `${hr}h ago`;
		return `${Math.floor(hr / 24)}d ago`;
	}

	function severityTone(s: IncidentSeverity) {
		switch (s) {
			case 'Critical':
				return 'border-rose-400/50 bg-rose-500/10 text-rose-100';
			case 'Warning':
				return 'border-amber-400/50 bg-amber-500/10 text-amber-100';
			case 'Info':
			default:
				return 'border-cyan-400/30 bg-cyan-500/10 text-cyan-100';
		}
	}

	const SEVERITY_ICONS: Record<IncidentSeverity, typeof Siren> = {
		Critical: AlertCircle,
		Warning: AlertTriangle,
		Info: Info
	};
</script>

<svelte:head>
	<title>Incidents — Admin</title>
</svelte:head>

<AdminPage
	title="Incidents"
	description="Live aggregate of broken state: failed Hangfire jobs (24h), stuck scraper runs, cancellation requests the worker hasn't honored. Auto-refreshes every 15 s — no acknowledge / resolve workflow, the list reflects reality and clears itself once the underlying state recovers."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Operations' },
		{ label: 'Incidents' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={load}
			disabled={loading}
			data-testid="incidents-reload"
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	{#if loading && !data}
		<AdminLoading label="Surveying incident sources…" />
	{:else if loadError}
		<AdminError title="Couldn't load incidents" message={loadError} onRetry={load} />
	{:else if data}
		<div class="flex flex-col gap-6" data-testid="incidents-page">
			<AdminSection title="Right now">
				<div class="grid grid-cols-3 gap-3">
					<button
						type="button"
						class="rounded-md border p-3 text-left transition-colors {severityFilter.has('Critical')
							? 'border-rose-400/60 bg-rose-500/15'
							: 'border-rose-400/20 bg-rose-500/5 hover:border-rose-400/40'}"
						onclick={() => toggleSeverity('Critical')}
						data-testid="severity-tile-critical"
					>
						<div class="flex items-center gap-2 text-xs uppercase tracking-wide text-rose-200">
							<AlertCircle class="h-3.5 w-3.5" /> Critical
						</div>
						<div class="mt-1 font-mono text-2xl font-semibold text-rose-100">
							{data.counts.critical}
						</div>
					</button>
					<button
						type="button"
						class="rounded-md border p-3 text-left transition-colors {severityFilter.has('Warning')
							? 'border-amber-400/60 bg-amber-500/15'
							: 'border-amber-400/20 bg-amber-500/5 hover:border-amber-400/40'}"
						onclick={() => toggleSeverity('Warning')}
						data-testid="severity-tile-warning"
					>
						<div class="flex items-center gap-2 text-xs uppercase tracking-wide text-amber-200">
							<AlertTriangle class="h-3.5 w-3.5" /> Warning
						</div>
						<div class="mt-1 font-mono text-2xl font-semibold text-amber-100">
							{data.counts.warning}
						</div>
					</button>
					<button
						type="button"
						class="rounded-md border p-3 text-left transition-colors {severityFilter.has('Info')
							? 'border-cyan-400/60 bg-cyan-500/15'
							: 'border-cyan-400/20 bg-cyan-500/5 hover:border-cyan-400/40'}"
						onclick={() => toggleSeverity('Info')}
						data-testid="severity-tile-info"
					>
						<div class="flex items-center gap-2 text-xs uppercase tracking-wide text-cyan-200">
							<Info class="h-3.5 w-3.5" /> Info
						</div>
						<div class="mt-1 font-mono text-2xl font-semibold text-cyan-100">
							{data.counts.info}
						</div>
					</button>
				</div>
				<p class="mt-2 text-xs text-cyan-300/60">
					Tap a tile to filter. Generated {ageOf(data.generatedAt)}.
				</p>
			</AdminSection>

			<AdminSection title={`Open incidents (${data.incidents.length})`}>
				{#if data.incidents.length === 0}
					<AdminEmpty
						title="Nothing's broken"
						description="No stuck runs, no recent failed jobs, no unhonored cancellations. Stay vigilant."
					/>
				{:else}
					<ul class="flex flex-col gap-2" data-testid="incidents-list">
						{#each data.incidents as inc (inc.id)}
							{@const Icon = SEVERITY_ICONS[inc.severity]}
							<li
								class="flex items-start gap-3 rounded-md border p-3 text-sm {severityTone(inc.severity)}"
								data-testid={`incident-${inc.id}`}
							>
								<Icon class="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true" />
								<div class="min-w-0 flex-1">
									<div class="flex flex-wrap items-baseline gap-x-2">
										<span class="font-medium">{inc.title}</span>
										<span class="text-[10px] uppercase tracking-wider opacity-70">
											{inc.source} · {inc.type}
										</span>
										<span class="ml-auto text-[10px] opacity-70">{ageOf(inc.openedAt)}</span>
									</div>
									<p class="mt-0.5 text-xs opacity-90">{inc.description}</p>
								</div>
								{#if inc.detailUrl}
									<a
										href={inc.detailUrl}
										class="ml-2 inline-flex items-center gap-1 self-center rounded-md border border-current/30 bg-current/5 px-2 py-1 text-xs hover:bg-current/10"
										aria-label="Triage this incident"
										data-testid={`incident-${inc.id}-triage`}
									>
										Triage <ExternalLink class="h-3 w-3" />
									</a>
								{/if}
							</li>
						{/each}
					</ul>
				{/if}
			</AdminSection>
		</div>
	{/if}
</AdminPage>
