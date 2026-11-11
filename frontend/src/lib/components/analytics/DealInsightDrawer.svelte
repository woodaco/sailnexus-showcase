<script lang="ts">
	import { onMount } from 'svelte';
	import {
		X,
		Sparkles,
		Shield,
		TrendingUp,
		Handshake,
		ExternalLink,
		AlertTriangle,
		Check,
		Loader2,
		Anchor
	} from '@lucide/svelte';
	import { goto } from '$app/navigation';
	import { apiService } from '$lib/services/apiService';
	import { logger } from '$lib/utils/logger';
	import { formatPriceCompact } from '$lib/utils/boat';
	import type { TopDealDto } from '$lib/stores/analytics/types';

	interface Props {
		deal: TopDealDto | null;
		onClose: () => void;
	}

	interface AnalysisSummary {
		boatId: number;
		hasStoredAnalysis: boolean;
		overallScore?: number | null;
		textSummary?: string | null;
		keyInsights: string[];
		redFlags: string[];
		conditionScore?: number | null;
		authenticityScore?: number | null;
		overallCondition?: string | null;
		riskLevel?: string | null;
		analysisDate?: string | null;
		hasCondition: boolean;
		hasMarket: boolean;
		hasNegotiation: boolean;
		hasAuthenticity: boolean;
	}

	const { deal, onClose }: Props = $props();

	let summary = $state<AnalysisSummary | null>(null);
	let summaryLoading = $state(false);
	let summaryError = $state<string | null>(null);

	let generating = $state<Record<string, boolean>>({});
	let genMessage = $state<Record<string, string | null>>({});

	async function loadSummary(id: number) {
		summaryLoading = true;
		summaryError = null;
		try {
			const res = await apiService.get<AnalysisSummary>(`/api/boats/${id}/analysis-summary`);
			if (!res.success) {
				summaryError = res.error ?? 'Failed to load analysis';
			} else {
				summary = res.data ?? null;
			}
		} catch (e) {
			summaryError = e instanceof Error ? e.message : 'Failed to load analysis';
			logger.error('analysis-summary load failed', e);
		} finally {
			summaryLoading = false;
		}
	}

	async function triggerGeneration(section: 'market' | 'negotiation' | 'authenticity' | 'condition') {
		if (!deal) return;
		generating = { ...generating, [section]: true };
		genMessage = { ...genMessage, [section]: null };
		try {
			const route: Record<string, string> = {
				market: `/api/boats/${deal.boatListingId}/market-prediction`,
				negotiation: `/api/boats/${deal.boatListingId}/negotiation-strategy`,
				authenticity: `/api/boats/${deal.boatListingId}/authenticity-verification`,
				condition: `/api/boats/${deal.boatListingId}/condition-analysis`
			};
			const res = await apiService.post<unknown>(route[section], {});
			if (res.success) {
				genMessage = {
					...genMessage,
					[section]: res.statusCode === 202
						? 'Queued — results typically ready in 30–60 seconds. Reopen this panel to see them.'
						: 'Generated. Reopen to see results.'
				};
				// Refresh summary to pick up any immediately-stored result.
				await loadSummary(deal.boatListingId);
			} else {
				genMessage = { ...genMessage, [section]: res.error ?? 'Generation failed' };
			}
		} catch (e) {
			genMessage = {
				...genMessage,
				[section]: e instanceof Error ? e.message : 'Generation failed'
			};
		} finally {
			generating = { ...generating, [section]: false };
		}
	}

	$effect(() => {
		if (deal) {
			summary = null;
			summaryError = null;
			genMessage = {};
			void loadSummary(deal.boatListingId);
		}
	});

	function handleBackdropKey(e: KeyboardEvent) {
		if (e.key === 'Escape') onClose();
	}

	function authenticityColor(score?: number | null): string {
		if (score == null) return 'text-neutral-500';
		if (score >= 80) return 'text-green-600 dark:text-green-400';
		if (score >= 50) return 'text-amber-600 dark:text-amber-400';
		return 'text-red-600 dark:text-red-400';
	}
</script>

<svelte:window onkeydown={handleBackdropKey} />

{#if deal}
	<!-- Backdrop -->
	<button
		type="button"
		onclick={onClose}
		aria-label="Close drawer"
		class="fixed inset-0 z-40 bg-black/40 backdrop-blur-sm animate-in fade-in duration-200"
	></button>

	<!-- Drawer panel -->
	<aside
		class="fixed right-0 top-0 bottom-0 w-full sm:max-w-md lg:max-w-lg z-50 bg-white dark:bg-neutral-900 border-l border-neutral-200 dark:border-neutral-700 shadow-2xl overflow-y-auto flex flex-col"
		aria-label="Deal insight drawer"
	>
		<!-- Header -->
		<header class="sticky top-0 z-10 bg-white/95 dark:bg-neutral-900/95 backdrop-blur border-b border-neutral-200 dark:border-neutral-700">
			<div class="flex items-start justify-between gap-3 p-5">
				<div class="flex items-center gap-3 min-w-0">
					{#if deal.primaryImageUrl}
						<img
							src={deal.primaryImageUrl}
							alt=""
							class="w-14 h-11 rounded object-cover bg-neutral-100 dark:bg-neutral-700 flex-shrink-0"
							loading="lazy"
						/>
					{:else}
						<div class="w-14 h-11 rounded bg-neutral-100 dark:bg-neutral-700 flex items-center justify-center flex-shrink-0">
							<Anchor class="w-5 h-5 text-neutral-400" />
						</div>
					{/if}
					<div class="min-w-0">
						<h2 class="text-base font-semibold text-neutral-900 dark:text-white truncate">
							{[deal.year, deal.make, deal.model].filter(Boolean).join(' ') || deal.title}
						</h2>
						<p class="text-xs text-neutral-500 dark:text-neutral-400 tabular-nums">
							{formatPriceCompact(deal.price)} · Deal score {Math.round(deal.dealScore)}
						</p>
					</div>
				</div>
				<button
					type="button"
					onclick={onClose}
					class="flex-shrink-0 p-1.5 rounded-md text-neutral-500 dark:text-neutral-400 hover:bg-neutral-100 dark:hover:bg-neutral-800 hover:text-neutral-900 dark:hover:text-white transition-colors"
					aria-label="Close"
				>
					<X class="w-5 h-5" />
				</button>
			</div>
		</header>

		<!-- Body -->
		<div class="flex-1 p-5 space-y-5">
			<!-- Summary + red flags (always at top when available) -->
			{#if summaryLoading}
				<div class="space-y-3 animate-pulse">
					<div class="h-4 w-3/4 bg-neutral-200 dark:bg-neutral-700 rounded"></div>
					<div class="h-4 w-full bg-neutral-200 dark:bg-neutral-700 rounded"></div>
					<div class="h-4 w-5/6 bg-neutral-200 dark:bg-neutral-700 rounded"></div>
				</div>
			{:else if summaryError}
				<div class="text-sm text-red-600 dark:text-red-400">{summaryError}</div>
			{:else if summary}
				{#if summary.textSummary}
					<section class="p-4 rounded-lg bg-gradient-to-br from-ocean-50 to-purple-50 dark:from-ocean-900/20 dark:to-purple-900/20 border border-ocean-200 dark:border-ocean-800/50">
						<div class="flex items-center gap-1.5 text-xs uppercase tracking-wide text-ocean-700 dark:text-ocean-300 font-semibold mb-2">
							<Sparkles class="w-3 h-3" /> AI-authored verdict
						</div>
						<p class="text-sm text-neutral-800 dark:text-neutral-200 leading-relaxed">
							{summary.textSummary}
						</p>
						{#if summary.overallScore != null}
							<div class="mt-2 text-xs text-ocean-700 dark:text-ocean-300">
								Overall: <span class="font-semibold tabular-nums">{Math.round(Number(summary.overallScore))}/100</span>
							</div>
						{/if}
					</section>
				{/if}

				{#if summary.keyInsights?.length}
					<section>
						<h3 class="text-xs uppercase tracking-wide text-neutral-500 dark:text-neutral-400 font-semibold mb-2">
							Key insights
						</h3>
						<ul class="space-y-1.5 text-sm text-neutral-700 dark:text-neutral-300">
							{#each summary.keyInsights as insight (insight)}
								<li class="flex gap-2">
									<Check class="w-3.5 h-3.5 mt-0.5 text-green-500 flex-shrink-0" />
									<span>{insight}</span>
								</li>
							{/each}
						</ul>
					</section>
				{/if}

				{#if summary.redFlags?.length}
					<section class="p-3 rounded-lg bg-red-50 dark:bg-red-900/20 border border-red-200 dark:border-red-800/50">
						<h3 class="text-xs uppercase tracking-wide text-red-700 dark:text-red-300 font-semibold mb-2">
							Red flags
						</h3>
						<ul class="space-y-1.5 text-sm text-red-900 dark:text-red-100">
							{#each summary.redFlags as flag (flag)}
								<li class="flex gap-2">
									<AlertTriangle class="w-3.5 h-3.5 mt-0.5 flex-shrink-0" />
									<span>{flag}</span>
								</li>
							{/each}
						</ul>
					</section>
				{/if}
			{/if}

			<!-- Component sections with per-section generate buttons -->
			<section class="space-y-3">
				<!-- Condition -->
				<div class="p-4 rounded-lg border border-neutral-200 dark:border-neutral-700">
					<div class="flex items-center justify-between mb-1.5">
						<div class="flex items-center gap-2">
							<Shield class="w-4 h-4 text-neutral-500" />
							<h3 class="text-sm font-semibold text-neutral-900 dark:text-white">Condition</h3>
						</div>
						{#if summary?.conditionScore != null}
							<span class="text-xs font-bold tabular-nums px-2 py-0.5 rounded bg-neutral-100 dark:bg-neutral-700">
								{Math.round(Number(summary.conditionScore))}
							</span>
						{/if}
					</div>
					{#if summary?.overallCondition}
						<p class="text-xs text-neutral-600 dark:text-neutral-400 capitalize">
							{summary.overallCondition}
						</p>
					{:else if !summary?.hasCondition}
						<button
							type="button"
							onclick={() => triggerGeneration('condition')}
							disabled={generating.condition}
							class="mt-1 inline-flex items-center gap-1.5 text-xs font-medium text-ocean-600 hover:text-ocean-700 dark:text-ocean-400 disabled:opacity-50"
						>
							{#if generating.condition}
								<Loader2 class="w-3 h-3 animate-spin" /> Queueing…
							{:else}
								<Sparkles class="w-3 h-3" /> Run condition analysis
							{/if}
						</button>
					{/if}
					{#if genMessage.condition}
						<p class="text-[11px] text-ocean-600 dark:text-ocean-400 mt-1">{genMessage.condition}</p>
					{/if}
				</div>

				<!-- Market prediction -->
				<div class="p-4 rounded-lg border border-neutral-200 dark:border-neutral-700">
					<div class="flex items-center justify-between mb-1.5">
						<div class="flex items-center gap-2">
							<TrendingUp class="w-4 h-4 text-neutral-500" />
							<h3 class="text-sm font-semibold text-neutral-900 dark:text-white">Market Prediction</h3>
						</div>
						{#if summary?.hasMarket}
							<Check class="w-4 h-4 text-green-500" />
						{/if}
					</div>
					{#if !summary?.hasMarket}
						<button
							type="button"
							onclick={() => triggerGeneration('market')}
							disabled={generating.market}
							class="mt-1 inline-flex items-center gap-1.5 text-xs font-medium text-ocean-600 hover:text-ocean-700 dark:text-ocean-400 disabled:opacity-50"
						>
							{#if generating.market}
								<Loader2 class="w-3 h-3 animate-spin" /> Queueing…
							{:else}
								<Sparkles class="w-3 h-3" /> Generate prediction
							{/if}
						</button>
					{:else}
						<p class="text-xs text-neutral-600 dark:text-neutral-400">
							Stored on this listing — open the boat detail page for the full report.
						</p>
					{/if}
					{#if genMessage.market}
						<p class="text-[11px] text-ocean-600 dark:text-ocean-400 mt-1">{genMessage.market}</p>
					{/if}
				</div>

				<!-- Negotiation strategy -->
				<div class="p-4 rounded-lg border border-neutral-200 dark:border-neutral-700">
					<div class="flex items-center justify-between mb-1.5">
						<div class="flex items-center gap-2">
							<Handshake class="w-4 h-4 text-neutral-500" />
							<h3 class="text-sm font-semibold text-neutral-900 dark:text-white">Negotiation Playbook</h3>
						</div>
						{#if summary?.hasNegotiation}
							<Check class="w-4 h-4 text-green-500" />
						{/if}
					</div>
					{#if !summary?.hasNegotiation}
						<button
							type="button"
							onclick={() => triggerGeneration('negotiation')}
							disabled={generating.negotiation}
							class="mt-1 inline-flex items-center gap-1.5 text-xs font-medium text-ocean-600 hover:text-ocean-700 dark:text-ocean-400 disabled:opacity-50"
						>
							{#if generating.negotiation}
								<Loader2 class="w-3 h-3 animate-spin" /> Queueing…
							{:else}
								<Sparkles class="w-3 h-3" /> Generate strategy
							{/if}
						</button>
					{:else}
						<p class="text-xs text-neutral-600 dark:text-neutral-400">
							Target price + opening + tactics stored. Full playbook on listing page.
						</p>
					{/if}
					{#if genMessage.negotiation}
						<p class="text-[11px] text-ocean-600 dark:text-ocean-400 mt-1">{genMessage.negotiation}</p>
					{/if}
				</div>

				<!-- Authenticity -->
				<div class="p-4 rounded-lg border border-neutral-200 dark:border-neutral-700">
					<div class="flex items-center justify-between mb-1.5">
						<div class="flex items-center gap-2">
							<Shield class="w-4 h-4 text-neutral-500" />
							<h3 class="text-sm font-semibold text-neutral-900 dark:text-white">Authenticity</h3>
						</div>
						{#if summary?.authenticityScore != null}
							<span class="text-xs font-bold tabular-nums px-2 py-0.5 rounded bg-neutral-100 dark:bg-neutral-700 {authenticityColor(summary.authenticityScore)}">
								{Math.round(Number(summary.authenticityScore))}
							</span>
						{/if}
					</div>
					{#if summary?.riskLevel}
						<p class="text-xs capitalize {authenticityColor(summary.authenticityScore)}">
							Risk: {summary.riskLevel}
						</p>
					{:else if !summary?.hasAuthenticity}
						<button
							type="button"
							onclick={() => triggerGeneration('authenticity')}
							disabled={generating.authenticity}
							class="mt-1 inline-flex items-center gap-1.5 text-xs font-medium text-ocean-600 hover:text-ocean-700 dark:text-ocean-400 disabled:opacity-50"
						>
							{#if generating.authenticity}
								<Loader2 class="w-3 h-3 animate-spin" /> Queueing…
							{:else}
								<Sparkles class="w-3 h-3" /> Verify authenticity
							{/if}
						</button>
					{/if}
					{#if genMessage.authenticity}
						<p class="text-[11px] text-ocean-600 dark:text-ocean-400 mt-1">{genMessage.authenticity}</p>
					{/if}
				</div>
			</section>

			<!-- Footer actions -->
			<div class="pt-3 border-t border-neutral-200 dark:border-neutral-700">
				<button
					type="button"
					onclick={() => goto(`/app/boat-listings/${deal.boatListingId}`)}
					class="w-full inline-flex items-center justify-center gap-2 px-4 py-2.5 text-sm font-medium rounded-md bg-ocean-600 hover:bg-ocean-700 text-white transition-colors"
				>
					<ExternalLink class="w-4 h-4" />
					View full listing
				</button>
			</div>
		</div>
	</aside>
{/if}
