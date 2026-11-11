<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import { Bot, DollarSign, ExternalLink, RefreshCw } from '@lucide/svelte';
	import { AUTONOMY_URL, probeAutonomyHealth, fetchAutonomyCosts } from '$lib/services/autonomyService';
	import { AdminPage, AdminSection } from '$lib/components/admin/shell';

	let iframeEl: HTMLIFrameElement | undefined = $state();
	let reachable = $state<boolean | null>(null);
	let checkInterval: number | undefined;
	let iframeKey = $state(0);

	type CostStats = {
		todayUsd?: number;
		last7dUsd?: number;
		monthToDateUsd?: number;
		runsToday?: number;
		runsLast7d?: number;
		tokensToday?: number;
		updatedAt?: string;
	};
	let costs = $state<CostStats | null>(null);
	let costsError = $state<string | null>(null);
	let costsInterval: number | undefined;

	const mountStamp = Date.now();
	const iframeSrc = $derived(`${AUTONOMY_URL}/?t=${mountStamp}-${iframeKey}`);

	async function probe() {
		reachable = await probeAutonomyHealth();
	}

	function reloadIframe() {
		iframeKey++;
	}

	async function fetchCosts() {
		try {
			const data = await fetchAutonomyCosts();
			const pick = (a: string, b: string): number | string | undefined => {
				const v = data[a] ?? data[b];
				if (v === undefined || v === null) return undefined;
				if (typeof v === 'number' || typeof v === 'string') return v;
				return undefined;
			};
			const num = (a: string, b: string): number | undefined => {
				const v = pick(a, b);
				return typeof v === 'number' ? v : undefined;
			};
			const str = (a: string, b: string): string | undefined => {
				const v = pick(a, b);
				return typeof v === 'string' ? v : undefined;
			};
			costs = {
				todayUsd: num('todayUsd', 'today_usd'),
				last7dUsd: num('last7dUsd', 'last_7d_usd'),
				monthToDateUsd: num('monthToDateUsd', 'month_to_date_usd'),
				runsToday: num('runsToday', 'runs_today'),
				runsLast7d: num('runsLast7d', 'runs_last_7d'),
				tokensToday: num('tokensToday', 'tokens_today'),
				updatedAt: str('updatedAt', 'updated_at')
			};
			costsError = null;
		} catch (err) {
			costsError = err instanceof Error ? err.message : 'fetch failed';
		}
	}

	function fmtUsd(n: number | undefined): string {
		if (n === undefined || n === null || Number.isNaN(n)) return '—';
		return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(n);
	}

	function fmtInt(n: number | undefined): string {
		if (n === undefined || n === null || Number.isNaN(n)) return '—';
		return new Intl.NumberFormat('en-US').format(n);
	}

	onMount(() => {
		probe();
		fetchCosts();
		checkInterval = window.setInterval(probe, 3000);
		costsInterval = window.setInterval(fetchCosts, 30000);
	});

	onDestroy(() => {
		if (checkInterval) window.clearInterval(checkInterval);
		if (costsInterval) window.clearInterval(costsInterval);
	});

	const statusLabel = $derived(
		reachable === false ? 'unreachable' : reachable === true ? 'connected' : 'checking…'
	);
	const statusClass = $derived(
		reachable === false
			? 'border-rose-400/40 bg-rose-400/10 text-rose-200'
			: reachable === true
				? 'border-emerald-400/40 bg-emerald-400/10 text-emerald-200'
				: 'border-cyan-400/30 bg-cyan-400/10 text-cyan-200'
	);
</script>

<svelte:head>
	<title>Autonomy — SailNexus</title>
</svelte:head>

<AdminPage
	title="Autonomy"
	description="Continuous-development control plane (embedded)"
>
	{#snippet actions()}
		<span
			class="inline-flex items-center gap-1 rounded-full border px-2 py-0.5 font-mono text-xs {statusClass}"
		>
			<Bot class="h-3 w-3" />
			{statusLabel}
		</span>
		<button
			type="button"
			class="inline-flex items-center gap-1.5 rounded-md border border-cyan-400/30 bg-cyan-400/5 px-2.5 py-1.5 text-sm text-cyan-100 hover:bg-cyan-400/15"
			onclick={probe}
			title="Probe the autonomy service now"
		>
			<RefreshCw class="h-4 w-4" /> Probe
		</button>
		<button
			type="button"
			class="inline-flex items-center gap-1.5 rounded-md border border-cyan-400/30 bg-cyan-400/5 px-2.5 py-1.5 text-sm text-cyan-100 hover:bg-cyan-400/15"
			onclick={reloadIframe}
			title="Reload the embedded dashboard"
		>
			<RefreshCw class="h-4 w-4" /> Reload
		</button>
		<a
			href={AUTONOMY_URL}
			target="_blank"
			rel="noreferrer noopener"
			class="inline-flex items-center gap-1.5 rounded-md bg-cyan-500 px-2.5 py-1.5 text-sm font-semibold text-slate-950 hover:bg-cyan-400"
		>
			<ExternalLink class="h-4 w-4" /> Open
		</a>
	{/snippet}

	<div class="flex flex-col gap-4">
		<AdminSection title="Run cost" flush>
			<div class="grid grid-cols-2 gap-3 p-4 sm:grid-cols-2 sm:p-5 md:grid-cols-4">
				<div class="rounded-md border border-cyan-400/15 bg-slate-900/60 p-3">
					<div class="flex items-center gap-1 text-[10px] uppercase tracking-wide text-cyan-300/60">
						<DollarSign class="h-3 w-3" /> Today
					</div>
					<div class="mt-1 font-mono text-lg font-semibold text-cyan-50">
						{fmtUsd(costs?.todayUsd)}
					</div>
					<div class="text-[11px] font-mono text-cyan-300/60">
						{fmtInt(costs?.runsToday)} runs · {fmtInt(costs?.tokensToday)} tok
					</div>
				</div>
				<div class="rounded-md border border-cyan-400/15 bg-slate-900/60 p-3">
					<div class="text-[10px] uppercase tracking-wide text-cyan-300/60">Last 7 days</div>
					<div class="mt-1 font-mono text-lg font-semibold text-cyan-50">
						{fmtUsd(costs?.last7dUsd)}
					</div>
					<div class="text-[11px] font-mono text-cyan-300/60">
						{fmtInt(costs?.runsLast7d)} runs
					</div>
				</div>
				<div class="rounded-md border border-cyan-400/15 bg-slate-900/60 p-3">
					<div class="text-[10px] uppercase tracking-wide text-cyan-300/60">Month-to-date</div>
					<div class="mt-1 font-mono text-lg font-semibold text-cyan-50">
						{fmtUsd(costs?.monthToDateUsd)}
					</div>
					<div class="text-[11px] font-mono text-cyan-300/60">&nbsp;</div>
				</div>
				<div class="rounded-md border border-cyan-400/15 bg-slate-900/60 p-3">
					<div class="text-[10px] uppercase tracking-wide text-cyan-300/60">Updated</div>
					<div class="mt-1 font-mono text-sm text-cyan-50">
						{costs?.updatedAt ? new Date(costs.updatedAt).toLocaleTimeString() : '—'}
					</div>
					{#if costsError}
						<div class="text-[11px] font-mono text-rose-300" title={costsError}>
							cost feed unreachable
						</div>
					{:else}
						<div class="text-[11px] font-mono text-cyan-300/60">auto-refresh 30s</div>
					{/if}
				</div>
			</div>
		</AdminSection>

		{#if reachable === false}
			<div
				role="alert"
				class="rounded-lg border border-rose-500/40 bg-rose-500/10 p-3 text-sm text-rose-100"
			>
				<p class="font-semibold text-rose-200">Dashboard service unreachable</p>
				<p class="mt-1 text-rose-200/80">
					The autonomy service at <code class="rounded bg-slate-900/60 px-1 py-0.5 font-mono">
						{AUTONOMY_URL}
					</code> didn't respond to a health probe. The embedded view below may still load if your
					browser can reach it directly.
				</p>
				<pre
					class="mt-2 overflow-auto rounded-md border border-rose-500/30 bg-slate-950/60 p-2 font-mono text-[11px] text-rose-100"
				>systemctl --user status sailnexus-autonomy-web
systemctl --user restart sailnexus-autonomy-web</pre>
			</div>
		{/if}

		<AdminSection flush>
			<div class="relative h-[min(75vh,800px)] w-full overflow-hidden rounded-b-xl bg-slate-900">
				{#key iframeKey}
					<iframe
						bind:this={iframeEl}
						src={iframeSrc}
						title="Autonomy Dashboard"
						loading="eager"
						class="block h-full w-full border-0"
					></iframe>
				{/key}
			</div>
		</AdminSection>
	</div>
</AdminPage>
