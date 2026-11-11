<script lang="ts">
	import { RefreshCw, Sparkles, X } from '@lucide/svelte';
	import type { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import { AdminSection, AdminEmpty, AdminBadge } from '$lib/components/admin/shell';
	import CreateRuleFromInsightModal from '$lib/components/admin/adaptive-learning/CreateRuleFromInsightModal.svelte';
	import RecommendationDismissalModal from '$lib/components/admin/adaptive-learning/RecommendationDismissalModal.svelte';

	interface Props {
		store: typeof adaptiveLearningStore;
		onRefresh: () => void;
	}

	const { store, onRefresh }: Props = $props();

	let activeInsight = $state<(typeof store.insights)[number] | null>(null);
	let locallyHidden = $state<Set<string>>(new Set());
	let dismissModalOpen = $state(false);
	let pendingDismissId = $state<string | null>(null);
	let pendingDismissTitle = $state('');

	function openDismiss(id: string, title: string) {
		pendingDismissId = id;
		pendingDismissTitle = title;
		dismissModalOpen = true;
	}

	async function confirmDismiss(reason: string, category: string) {
		if (!pendingDismissId) return;
		const id = pendingDismissId;
		await store.dismissInsightWithReason(id, reason, category);
		locallyHidden = new Set([...locallyHidden, id]);
		dismissModalOpen = false;
		pendingDismissId = null;
	}

	const grouped = $derived.by(() => {
		const buckets = new Map<string, typeof store.insights>();
		for (const insight of store.insights) {
			if (locallyHidden.has(insight.id)) continue;
			const key = insight.category || 'general';
			const list = buckets.get(key) ?? [];
			list.push(insight);
			buckets.set(key, list);
		}
		return Array.from(buckets.entries()).sort((a, b) => a[0].localeCompare(b[0]));
	});

	function typeTone(t: string): 'danger' | 'success' | 'warning' | 'info' {
		switch (t) {
			case 'risk':
				return 'danger';
			case 'opportunity':
				return 'success';
			case 'anomaly':
				return 'warning';
			default:
				return 'info';
		}
	}
</script>

<AdminSection
	title="Learning insights"
	description="Cross-rule patterns, anomalies, opportunities, and risks detected by the optimizer's analysis of recent applications."
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20"
			onclick={onRefresh}
		>
			<RefreshCw class="h-4 w-4" />
			Refresh
		</button>
	{/snippet}

	{#if store.loading}
		<p class="py-6 text-center text-cyan-300/60">Loading insights…</p>
	{:else if store.insightsError}
		<div role="alert" class="rounded-md border border-red-400/30 bg-red-950/30 p-4 text-sm text-red-200">
			<p class="font-semibold">Couldn't load insights</p>
			<p class="mt-1 text-red-200/80">{store.insightsError}</p>
			<button
				class="mt-3 rounded border border-red-400/40 px-3 py-1 text-xs text-red-100 hover:bg-red-900/40"
				onclick={() => store.generateLearningInsights()}
			>Retry</button>
		</div>
	{:else if store.insights.length === 0}
		<AdminEmpty
			title="No insights generated yet"
			description="Insights appear once enough rule applications accumulate for pattern detection."
		/>
	{:else}
		<div class="flex flex-col gap-6">
			{#each grouped as [category, items] (category)}
				<div>
					<h4 class="mb-2 text-xs font-semibold uppercase tracking-wide text-cyan-300/80">
						{category}
					</h4>
					<div class="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
						{#each items as insight (insight.id)}
							<div
								data-testid="insight-card"
								class="flex flex-col gap-3 rounded-md border border-cyan-400/15 bg-slate-900/40 p-4"
							>
								<div class="flex items-start justify-between gap-2">
									<h5 class="text-sm font-semibold text-cyan-100">{insight.title}</h5>
									<AdminBadge tone={typeTone(insight.type)} uppercase>
										{insight.type}
									</AdminBadge>
								</div>

								<p class="text-xs leading-relaxed text-cyan-200/80">{insight.description}</p>

								<div class="flex items-center gap-2 text-[11px] text-cyan-300/70">
									<span class="min-w-[60px]">Confidence</span>
									<div class="h-1.5 flex-1 overflow-hidden rounded-full bg-slate-800">
										<div
											class="h-full bg-gradient-to-r from-indigo-400 to-purple-500"
											style="width: {(insight.confidence * 100).toFixed(0)}%"
										></div>
									</div>
									<span class="font-mono text-cyan-100">{(insight.confidence * 100).toFixed(0)}%</span>
								</div>

								<div class="flex items-center gap-2 text-[11px] text-cyan-300/70">
									<span class="min-w-[60px]">Impact</span>
									<span class="font-mono text-cyan-100">{insight.impact}</span>
								</div>

								{#if insight.recommendations && insight.recommendations.length > 0}
									<div>
										<p class="text-[10px] font-semibold uppercase tracking-wide text-cyan-300/80">
											Recommended actions
										</p>
										<ul class="mt-1 list-disc pl-4 text-xs text-cyan-200/80">
											{#each insight.recommendations as rec}
												<li>{rec}</li>
											{/each}
										</ul>
									</div>
								{/if}

								{#if insight.tags && insight.tags.length > 0}
									<div class="flex flex-wrap gap-1">
										{#each insight.tags as tag}
											<AdminBadge tone="purple" size="xs">{tag}</AdminBadge>
										{/each}
									</div>
								{/if}

								<div class="mt-1 flex flex-wrap gap-2">
									<button
										type="button"
										class="inline-flex items-center gap-1.5 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-2 py-1 text-xs font-medium text-cyan-100 hover:bg-cyan-400/20"
										data-testid="insight-create-rule"
										aria-label="Create rule from this insight"
										onclick={() => (activeInsight = insight)}
									>
										<Sparkles class="h-3 w-3" />
										Create rule
									</button>
									<button
										type="button"
										class="inline-flex items-center gap-1.5 rounded-md border border-slate-400/20 px-2 py-1 text-xs text-cyan-300/80 hover:bg-slate-400/10"
										onclick={() => openDismiss(insight.id, insight.title)}
									>
										<X class="h-3 w-3" />
										Dismiss
									</button>
								</div>
							</div>
						{/each}
					</div>
				</div>
			{/each}
		</div>
	{/if}
</AdminSection>

{#if activeInsight}
	<CreateRuleFromInsightModal
		insight={{
			id: activeInsight.id,
			title: activeInsight.title,
			description: activeInsight.description,
			category: activeInsight.category,
			type: activeInsight.type,
			confidence: activeInsight.confidence
		}}
		onClose={() => (activeInsight = null)}
		onCreated={onRefresh}
	/>
{/if}

<RecommendationDismissalModal
	open={dismissModalOpen}
	target={`insight "${pendingDismissTitle}"`}
	kindLabel="insight"
	onConfirm={confirmDismiss}
	onCancel={() => { dismissModalOpen = false; pendingDismissId = null; }}
/>
