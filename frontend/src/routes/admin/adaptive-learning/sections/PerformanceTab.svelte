<script lang="ts">
	import type { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import { AdminSection, AdminEmpty, AdminStatCard, AdminBadge } from '$lib/components/admin/shell';

	interface Props {
		store: typeof adaptiveLearningStore;
	}

	const { store }: Props = $props();

	const stats = $derived(store.systemStats);
	const rules = $derived(store.rulePerformances);
	const sortedRules = $derived(
		[...rules].sort((a, b) => (b.performanceScore ?? 0) - (a.performanceScore ?? 0))
	);

	function pctTone(n: number): 'good' | 'warn' | 'bad' | 'neutral' {
		if (n >= 0.8) return 'good';
		if (n >= 0.5) return 'warn';
		return 'bad';
	}

	function pctLabel(n: number): string {
		return `${(n * 100).toFixed(1)}%`;
	}
</script>

<div class="flex flex-col gap-6">
	<AdminSection
		title="Performance metrics"
		description="System-wide accuracy + per-rule throughput. Numbers come from the same store as the dashboard, so they update when you optimize a rule or run a scraper."
	>
		{#if stats}
			<div class="grid grid-cols-2 gap-3 md:grid-cols-4">
				<AdminStatCard label="System accuracy" value={pctLabel(stats.systemAccuracy)} tone={pctTone(stats.systemAccuracy)} />
				<AdminStatCard label="Performance score" value={pctLabel(stats.performanceScore)} tone={pctTone(stats.performanceScore)} />
				<AdminStatCard label="Learning efficiency" value={pctLabel(stats.learningEfficiency)} tone={pctTone(stats.learningEfficiency)} />
				<AdminStatCard label="Adaptation rate" value={pctLabel(stats.adaptationRate)} tone={pctTone(stats.adaptationRate)} />
				<AdminStatCard label="Knowledge growth" value={pctLabel(stats.knowledgeGrowth)} tone={pctTone(stats.knowledgeGrowth)} />
				<AdminStatCard label="Avg success rate" value={pctLabel(stats.averageSuccessRate)} tone={pctTone(stats.averageSuccessRate)} />
				<AdminStatCard
					label="Active rules"
					value={`${stats.activeRules.toLocaleString()} / ${stats.totalRules.toLocaleString()}`}
				/>
				<AdminStatCard
					label="Recent applications"
					value={(stats.recentApplications ?? 0).toLocaleString()}
					sub={`of ${(stats.totalApplications ?? 0).toLocaleString()} total`}
				/>
			</div>
		{:else}
			<AdminEmpty title="No system metrics yet" description="Run a scraper or trigger an optimization to populate." />
		{/if}
	</AdminSection>

	<AdminSection title="Per-rule performance" description="Sorted by performance score, descending.">
		{#if rules.length === 0}
			<AdminEmpty
				title="No per-rule data yet"
				description="Per-rule scores appear once Python's adaptive_learner publishes rule_applied envelopes."
			/>
		{:else}
			<div class="overflow-hidden rounded-md border border-cyan-400/10">
				<table class="w-full text-sm">
					<thead class="bg-slate-900/60 text-left text-[10px] uppercase tracking-wide text-cyan-300/70">
						<tr>
							<th class="px-3 py-2">Rule</th>
							<th class="px-3 py-2 text-right">Applications</th>
							<th class="px-3 py-2 text-right">Success rate</th>
							<th class="px-3 py-2 text-right">Confidence</th>
							<th class="px-3 py-2">Score</th>
							<th class="px-3 py-2">Last evaluated</th>
						</tr>
					</thead>
					<tbody>
						{#each sortedRules as rule (rule.ruleId)}
							<tr class="border-t border-cyan-400/5">
								<td class="px-3 py-1.5">
									<a class="text-cyan-300 hover:underline" href={`/admin/adaptive-learning/rules/${rule.ruleId}`}>
										{rule.ruleName}
									</a>
								</td>
								<td class="px-3 py-1.5 text-right font-mono text-cyan-50">{(rule.applicationCount ?? 0).toLocaleString()}</td>
								<td class="px-3 py-1.5 text-right font-mono text-cyan-50">{pctLabel(rule.successRate ?? 0)}</td>
								<td class="px-3 py-1.5 text-right font-mono text-cyan-50">{pctLabel(rule.averageConfidence ?? 0)}</td>
								<td class="px-3 py-1.5">
									{#if (rule.performanceScore ?? 0) > 0.8}
										<AdminBadge tone="success">{((rule.performanceScore ?? 0) * 100).toFixed(0)}</AdminBadge>
									{:else if (rule.performanceScore ?? 0) < 0.5}
										<AdminBadge tone="danger">{((rule.performanceScore ?? 0) * 100).toFixed(0)}</AdminBadge>
									{:else}
										<AdminBadge tone="warning">{((rule.performanceScore ?? 0) * 100).toFixed(0)}</AdminBadge>
									{/if}
								</td>
								<td class="px-3 py-1.5 font-mono text-[11px] text-cyan-300/70">
									{rule.lastEvaluation ? new Date(rule.lastEvaluation).toLocaleString() : '—'}
								</td>
							</tr>
						{/each}
					</tbody>
				</table>
			</div>
		{/if}
	</AdminSection>
</div>
