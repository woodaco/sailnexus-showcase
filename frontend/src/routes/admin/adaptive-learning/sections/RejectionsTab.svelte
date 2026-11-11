<script lang="ts">
	import { RefreshCw, AlertTriangle, Lightbulb } from '@lucide/svelte';
	import { AdminSection, AdminEmpty, AdminStatCard, AdminBadge } from '$lib/components/admin/shell';

	export interface RejectionInsightsData {
		totalRejectionsProcessed: number;
		rejectionPatterns: Record<string, Record<string, number>>;
		domainAccuracyTrends: Record<string, number>;
		topFailureReasons: Array<{ category: string; count: number }>;
		recentAdaptations: Array<{
			domain: string;
			category: string;
			patternCount: number;
			problematicFields: string[];
			recommendation: string;
			timestamp: string;
		}>;
		learningMetrics: Record<string, number>;
	}

	interface Props {
		insights: RejectionInsightsData | null;
		loading: boolean;
		selectedDomain: string | null;
		onSelectDomain: (domain: string | null) => void;
		onRefresh: () => void;
	}

	const { insights, loading, selectedDomain, onSelectDomain, onRefresh }: Props = $props();

	function categoryLabel(category: string): string {
		const labels: Record<string, string> = {
			wrong_field_value: 'Wrong Field Value',
			wrong_element: 'Wrong Element Selected',
			missing_data: 'Missing Critical Data',
			duplicate_listing: 'Duplicate Listing',
			not_a_listing: 'Not a Boat Listing',
			parsing_error: 'Parsing Error',
			wrong_currency: 'Wrong Currency/Units',
			low_quality_data: 'Low Quality Data',
			unspecified: 'Unspecified'
		};
		return labels[category] || category;
	}

	function accuracyTone(accuracy: number): 'good' | 'warn' | 'bad' {
		if (accuracy >= 0.9) return 'good';
		if (accuracy >= 0.7) return 'warn';
		return 'bad';
	}

	function fmtPct(n: number): string {
		return `${(n * 100).toFixed(1)}%`;
	}
</script>

<AdminSection
	title="Rejection feedback insights"
	description="Analysis of extraction rejections to improve future scraping accuracy. Pulled from AdaptiveLearningRuleApplications + recent AdaptiveLearningRules."
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={onRefresh}
			disabled={loading}
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	{#if loading && !insights}
		<p class="py-6 text-center text-cyan-300/60">Loading rejection insights…</p>
	{:else if !insights}
		<AdminEmpty
			title="Click refresh to load"
			description="Rejection insights come from the recent rule-applications window."
		/>
	{:else}
		<div class="grid grid-cols-2 gap-3 md:grid-cols-4">
			<AdminStatCard
				label="Total rejections"
				value={insights.totalRejectionsProcessed.toLocaleString()}
				icon={AlertTriangle}
			/>
			<AdminStatCard
				label="Domains affected"
				value={Object.keys(insights.rejectionPatterns).length.toLocaleString()}
			/>
			<AdminStatCard
				label="Applications (30d)"
				value={(insights.learningMetrics.applications_30d ?? 0).toLocaleString()}
			/>
			<AdminStatCard
				label="Learning events"
				value={insights.recentAdaptations.length.toLocaleString()}
			/>
		</div>
	{/if}
</AdminSection>

{#if insights && insights.topFailureReasons.length > 0}
	<AdminSection title="Top rejection categories">
		<div class="flex flex-col gap-2">
			{#each insights.topFailureReasons as reason (reason.category)}
				<div class="flex items-center gap-3">
					<div class="min-w-[180px] text-sm text-cyan-200">{categoryLabel(reason.category)}</div>
					<div class="h-2 flex-1 overflow-hidden rounded-full bg-slate-800">
						<div
							class="h-full bg-gradient-to-r from-red-400 to-amber-400"
							style="width: {(reason.count / insights.topFailureReasons[0].count) * 100}%"
						></div>
					</div>
					<div class="min-w-[60px] text-right font-mono text-sm text-cyan-100">{reason.count.toLocaleString()}</div>
				</div>
			{/each}
		</div>
	</AdminSection>
{/if}

{#if insights && Object.keys(insights.rejectionPatterns).length > 0}
	<AdminSection title="Rejections by domain" description="Click a row to expand the per-category breakdown.">
		<div class="flex flex-col gap-1">
			{#each Object.entries(insights.rejectionPatterns) as [domain, categories] (domain)}
				{@const total = Object.values(categories).reduce((a, b) => a + b, 0)}
				<div class="overflow-hidden rounded-md border border-cyan-400/10 bg-slate-900/40">
					<button
						type="button"
						class="flex w-full items-center justify-between px-3 py-2 text-left hover:bg-slate-900/60"
						onclick={() => onSelectDomain(selectedDomain === domain ? null : domain)}
					>
						<span class="font-mono text-sm text-cyan-100">{domain}</span>
						<span class="text-xs text-cyan-300/70">{total.toLocaleString()} rejections</span>
						<span class="ml-2 text-cyan-300/40">{selectedDomain === domain ? '▼' : '▶'}</span>
					</button>
					{#if selectedDomain === domain}
						<div class="border-t border-cyan-400/10 px-3 py-2">
							<ul class="flex flex-col gap-1 text-xs">
								{#each Object.entries(categories) as [category, count]}
									<li class="flex items-center justify-between text-cyan-200/90">
										<span>{categoryLabel(category)}</span>
										<span class="font-mono text-cyan-100">{count.toLocaleString()}</span>
									</li>
								{/each}
							</ul>
						</div>
					{/if}
				</div>
			{/each}
		</div>
	</AdminSection>
{/if}

{#if insights && Object.keys(insights.domainAccuracyTrends).length > 0}
	<AdminSection title="Domain accuracy trends">
		<div class="grid gap-2 md:grid-cols-2 lg:grid-cols-3">
			{#each Object.entries(insights.domainAccuracyTrends).sort((a, b) => a[1] - b[1]) as [domain, accuracy] (domain)}
				<div class="rounded-md border border-cyan-400/10 bg-slate-900/40 p-3">
					<div class="flex items-center justify-between gap-2">
						<span class="font-mono text-xs text-cyan-200">{domain}</span>
						<AdminBadge tone={accuracyTone(accuracy) === 'good' ? 'success' : accuracyTone(accuracy) === 'warn' ? 'warning' : 'danger'}>
							{fmtPct(accuracy)}
						</AdminBadge>
					</div>
					<div class="mt-2 h-1.5 overflow-hidden rounded-full bg-slate-800">
						<div
							class="h-full"
							class:bg-emerald-400={accuracyTone(accuracy) === 'good'}
							class:bg-amber-400={accuracyTone(accuracy) === 'warn'}
							class:bg-red-400={accuracyTone(accuracy) === 'bad'}
							style="width: {accuracy * 100}%"
						></div>
					</div>
				</div>
			{/each}
		</div>
	</AdminSection>
{/if}

{#if insights && Object.keys(insights.learningMetrics).length > 0}
	<AdminSection title="Learning system performance">
		<div class="grid grid-cols-2 gap-3 md:grid-cols-4">
			<AdminStatCard
				label="Applications (30d)"
				value={(insights.learningMetrics.applications_30d ?? 0).toLocaleString()}
			/>
			<AdminStatCard
				label="Success rate"
				value={`${((insights.learningMetrics.success_rate ?? 0) * 100).toFixed(1)}%`}
			/>
			<AdminStatCard
				label="Failure rate"
				value={`${((insights.learningMetrics.failure_rate ?? 0) * 100).toFixed(1)}%`}
			/>
			<AdminStatCard
				label="Skip rate"
				value={`${((insights.learningMetrics.skip_rate ?? 0) * 100).toFixed(1)}%`}
			/>
		</div>
	</AdminSection>
{/if}

{#if insights && insights.recentAdaptations.length > 0}
	<AdminSection title="Recent learning events">
		<ul class="flex flex-col gap-2">
			{#each insights.recentAdaptations.slice(0, 10) as adaptation (adaptation.timestamp + adaptation.domain)}
				<li class="rounded-md border border-cyan-400/10 bg-slate-900/40 p-3">
					<div class="flex items-center justify-between gap-2">
						<span class="font-mono text-sm text-cyan-100">{adaptation.domain}</span>
						<AdminBadge tone="warning" uppercase>{categoryLabel(adaptation.category)}</AdminBadge>
					</div>
					<div class="mt-1 flex items-center gap-3 text-[11px] text-cyan-300/70">
						<span>{adaptation.patternCount.toLocaleString()} patterns</span>
						<span>{adaptation.timestamp ? new Date(adaptation.timestamp).toLocaleString() : ''}</span>
					</div>
					{#if adaptation.problematicFields.length > 0}
						<div class="mt-2 flex flex-wrap items-center gap-1.5">
							<span class="text-[10px] uppercase tracking-wide text-cyan-300/70">Fields:</span>
							{#each adaptation.problematicFields as field}
								<span class="rounded bg-red-500/20 px-1.5 py-0.5 font-mono text-[10px] text-red-200">
									{field}
								</span>
							{/each}
						</div>
					{/if}
					{#if adaptation.recommendation}
						<div class="mt-2 flex items-start gap-2 rounded-md border-l-2 border-emerald-400/40 bg-emerald-500/10 p-2">
							<Lightbulb class="mt-0.5 h-3 w-3 flex-shrink-0 text-emerald-300" />
							<span class="text-xs text-emerald-100">{adaptation.recommendation}</span>
						</div>
					{/if}
				</li>
			{/each}
		</ul>
	</AdminSection>
{/if}
