<script lang="ts">
	import { Sparkles, TrendingUp, TrendingDown, AlertTriangle, Check, ExternalLink, Clock } from '@lucide/svelte';
	import type { MarketContextDto } from '$lib/stores/analytics/types';
	import AttributionTooltip from './AttributionTooltip.svelte';

	interface Props {
		narrative: MarketContextDto | null;
		loading?: boolean;
		error?: string | null;
		segmentLabel?: string | null;
		onRetry?: () => void;
	}

	const {
		narrative,
		loading = false,
		error = null,
		segmentLabel = null,
		onRetry
	}: Props = $props();

	const verdictColor = $derived.by(() => {
		if (!narrative?.verdict) return 'neutral';
		const v = narrative.verdict.toLowerCase();
		if (v.includes('hot') || v.includes('bull')) return 'green';
		if (v.includes('cold') || v.includes('bear') || v.includes('slow')) return 'red';
		if (v.includes('insufficient')) return 'neutral';
		return 'amber';
	});

	const verdictStyles: Record<string, string> = {
		green:
			'bg-green-50 dark:bg-green-900/20 border-green-200 dark:border-green-800/50 text-green-900 dark:text-green-200',
		red: 'bg-red-50 dark:bg-red-900/20 border-red-200 dark:border-red-800/50 text-red-900 dark:text-red-200',
		amber:
			'bg-amber-50 dark:bg-amber-900/20 border-amber-200 dark:border-amber-800/50 text-amber-900 dark:text-amber-200',
		neutral:
			'bg-neutral-50 dark:bg-neutral-800 border-neutral-200 dark:border-neutral-700 text-neutral-800 dark:text-neutral-200'
	};

	function freshnessLabel(iso?: string): string {
		if (!iso) return '';
		const diffMs = Date.now() - new Date(iso).getTime();
		const mins = Math.max(0, Math.round(diffMs / 60000));
		if (mins < 1) return 'just now';
		if (mins < 60) return `${mins}m ago`;
		const hrs = Math.round(mins / 60);
		if (hrs < 24) return `${hrs}h ago`;
		return `${Math.round(hrs / 24)}d ago`;
	}

	function absoluteTimestamp(iso?: string): string {
		if (!iso) return '';
		try {
			const d = new Date(iso);
			return d.toLocaleString(undefined, {
				year: 'numeric',
				month: 'short',
				day: '2-digit',
				hour: '2-digit',
				minute: '2-digit',
				timeZoneName: 'short'
			});
		} catch {
			return iso;
		}
	}

	function isStale(iso?: string, thresholdMinutes = 60): boolean {
		if (!iso) return false;
		return Date.now() - new Date(iso).getTime() > thresholdMinutes * 60_000;
	}
</script>

<section
	class="relative overflow-hidden rounded-lg border border-neutral-200 dark:border-neutral-700 shadow-sm bg-gradient-to-br from-ocean-50/60 via-white to-purple-50/40 dark:from-ocean-900/20 dark:via-neutral-900 dark:to-purple-900/15"
>
	<div class="absolute top-0 right-0 w-40 h-40 bg-ocean-500/5 rounded-full -mr-20 -mt-20 pointer-events-none"></div>

	<div class="relative p-6">
		<header class="flex items-start justify-between gap-4 mb-4">
			<div class="flex items-center gap-2">
				<div class="w-9 h-9 rounded-full bg-gradient-to-br from-ocean-500 to-purple-500 flex items-center justify-center shadow-sm">
					<Sparkles class="w-4 h-4 text-white" />
				</div>
				<div>
					<h2 class="text-base font-semibold text-neutral-900 dark:text-white flex items-center gap-1.5">
						Market Snapshot
						{#if narrative}
							<AttributionTooltip
								source="Python LLM router (Qwen / Anthropic)"
								sampleSize={narrative.totalListings}
								methodology="MarketContextService → MarketNarrativeClient → /api/v1/llm/market-context-narrative"
								computedAt={narrative.computedAtUtc}
							/>
						{/if}
					</h2>
					<p class="text-xs text-neutral-500 dark:text-neutral-400">
						{segmentLabel ?? 'All market'}
						{#if narrative}
							<span
								data-testid="market-snapshot-freshness"
								class="inline-flex items-center gap-1 ml-1.5 {isStale(narrative.computedAtUtc) ? 'text-amber-600 dark:text-amber-400' : ''}"
								title={`Data refreshed ${absoluteTimestamp(narrative.computedAtUtc)}`}
							>
								<Clock class="w-3 h-3" aria-hidden="true" />
								<span>Updated {freshnessLabel(narrative.computedAtUtc)}</span>
								<span class="hidden sm:inline opacity-70">· {absoluteTimestamp(narrative.computedAtUtc)}</span>
								{#if isStale(narrative.computedAtUtc)}
									<span class="ml-1 text-[10px] uppercase tracking-wide font-semibold">stale</span>
								{/if}
							</span>
						{/if}
					</p>
				</div>
			</div>

			{#if narrative?.hotnessScore != null}
				<div
					class="px-3 py-1.5 rounded-full text-xs font-bold tabular-nums border {verdictStyles[verdictColor]}"
					title="Hotness score (0-100)"
				>
					Hotness {Math.round(Number(narrative.hotnessScore))}
				</div>
			{/if}
		</header>

		{#if loading}
			<div class="space-y-3 animate-pulse">
				<div class="h-5 w-2/3 bg-neutral-200 dark:bg-neutral-700 rounded"></div>
				<div class="h-4 w-full bg-neutral-200 dark:bg-neutral-700 rounded"></div>
				<div class="h-4 w-5/6 bg-neutral-200 dark:bg-neutral-700 rounded"></div>
				<div class="h-4 w-4/6 bg-neutral-200 dark:bg-neutral-700 rounded"></div>
			</div>
		{:else if error}
			<div class="text-sm text-red-600 dark:text-red-400">
				{error}
				{#if onRetry}
					<button
						type="button"
						onclick={onRetry}
						class="ml-2 underline decoration-dotted hover:text-red-800 dark:hover:text-red-200"
					>
						Retry
					</button>
				{/if}
			</div>
		{:else if !narrative}
			<p class="text-sm text-neutral-500 dark:text-neutral-400">
				No narrative available yet — check back once the market has enough data.
			</p>
		{:else}
			{#if narrative.headline}
				<p class="text-lg font-semibold text-neutral-900 dark:text-white leading-snug mb-2">
					{narrative.headline}
				</p>
			{/if}

			{#if narrative.summary}
				<p class="text-sm text-neutral-700 dark:text-neutral-300 leading-relaxed">
					{narrative.summary}
				</p>
			{/if}

			{#if narrative.marketTrend || narrative.inventoryLevel || narrative.demandIndicators}
				<div class="mt-4 flex flex-wrap gap-2 text-xs">
					{#if narrative.marketTrend}
						<span class="px-2 py-1 rounded bg-neutral-100 dark:bg-neutral-700 text-neutral-700 dark:text-neutral-200 inline-flex items-center gap-1">
							<TrendingUp class="w-3 h-3" /> Trend: {narrative.marketTrend}
						</span>
					{/if}
					{#if narrative.inventoryLevel}
						<span class="px-2 py-1 rounded bg-neutral-100 dark:bg-neutral-700 text-neutral-700 dark:text-neutral-200">
							Inventory: {narrative.inventoryLevel}
						</span>
					{/if}
					{#if narrative.demandIndicators}
						<span class="px-2 py-1 rounded bg-neutral-100 dark:bg-neutral-700 text-neutral-700 dark:text-neutral-200">
							Demand: {narrative.demandIndicators}
						</span>
					{/if}
					{#if narrative.bestBuyingWindow}
						<span class="px-2 py-1 rounded bg-ocean-100 dark:bg-ocean-900/30 text-ocean-800 dark:text-ocean-200">
							Best buying window: {narrative.bestBuyingWindow}
						</span>
					{/if}
				</div>
			{/if}

			{#if narrative.insights?.length || narrative.buyingTips?.length || narrative.redFlags?.length}
				<div class="mt-5 grid grid-cols-1 md:grid-cols-3 gap-3">
					{#if narrative.insights?.length}
						<div class="p-3 rounded-lg bg-white dark:bg-neutral-800/60 border border-neutral-200 dark:border-neutral-700">
							<div class="text-[10px] uppercase tracking-wide text-ocean-700 dark:text-ocean-300 font-semibold mb-1.5">
								Key insights
							</div>
							<ul class="space-y-1 text-xs text-neutral-700 dark:text-neutral-300">
								{#each narrative.insights.slice(0, 4) as item (item)}
									<li class="flex gap-1.5">
										<TrendingUp class="w-3 h-3 text-ocean-500 flex-shrink-0 mt-0.5" />
										<span>{item}</span>
									</li>
								{/each}
							</ul>
						</div>
					{/if}
					{#if narrative.buyingTips?.length}
						<div class="p-3 rounded-lg bg-white dark:bg-neutral-800/60 border border-green-200 dark:border-green-800/40">
							<div class="text-[10px] uppercase tracking-wide text-green-700 dark:text-green-300 font-semibold mb-1.5">
								Buying tips
							</div>
							<ul class="space-y-1 text-xs text-neutral-700 dark:text-neutral-300">
								{#each narrative.buyingTips.slice(0, 4) as tip (tip)}
									<li class="flex gap-1.5">
										<Check class="w-3 h-3 text-green-500 flex-shrink-0 mt-0.5" />
										<span>{tip}</span>
									</li>
								{/each}
							</ul>
						</div>
					{/if}
					{#if narrative.redFlags?.length}
						<div class="p-3 rounded-lg bg-white dark:bg-neutral-800/60 border border-red-200 dark:border-red-800/40">
							<div class="text-[10px] uppercase tracking-wide text-red-700 dark:text-red-300 font-semibold mb-1.5">
								Red flags
							</div>
							<ul class="space-y-1 text-xs text-neutral-700 dark:text-neutral-300">
								{#each narrative.redFlags.slice(0, 4) as flag (flag)}
									<li class="flex gap-1.5">
										<AlertTriangle class="w-3 h-3 text-red-500 flex-shrink-0 mt-0.5" />
										<span>{flag}</span>
									</li>
								{/each}
							</ul>
						</div>
					{/if}
				</div>
			{/if}

			{#if narrative.seasonalInsights}
				<p class="mt-4 text-xs text-neutral-500 dark:text-neutral-400 italic">
					<TrendingDown class="inline w-3 h-3" />
					{narrative.seasonalInsights}
				</p>
			{/if}

			{#if narrative.sources?.length}
				<div class="mt-4 pt-3 border-t border-neutral-200 dark:border-neutral-700/50">
					<div class="text-[10px] uppercase tracking-wide text-neutral-500 dark:text-neutral-400 font-semibold mb-1.5">
						Sources
					</div>
					<ul class="flex flex-wrap gap-x-4 gap-y-1 text-xs">
						{#each narrative.sources.slice(0, 6) as source (source.title)}
							<li>
								{#if source.url}
									<a
										href={source.url}
										target="_blank"
										rel="noopener noreferrer"
										class="inline-flex items-center gap-1 text-ocean-600 dark:text-ocean-400 hover:underline"
									>
										{source.title}
										<ExternalLink class="w-3 h-3" />
									</a>
								{:else}
									<span class="text-neutral-600 dark:text-neutral-400">{source.title}</span>
								{/if}
							</li>
						{/each}
					</ul>
				</div>
			{/if}

			<!-- Surface non-Ok statuses only when the computed summary above
			     is also missing — in the StatsOnlyNarrativeUnavailable case
			     the body already contains the headline + summary, so an
			     extra orange warning would just make the page look broken. -->
			{#if narrative.status && narrative.status !== 'Ok' && narrative.status !== 'StatsOnlyNarrativeUnavailable' && !narrative.summary}
				<p class="mt-3 text-[11px] text-neutral-500 dark:text-neutral-400">
					Note: {narrative.status}
				</p>
			{/if}
		{/if}
	</div>
</section>
