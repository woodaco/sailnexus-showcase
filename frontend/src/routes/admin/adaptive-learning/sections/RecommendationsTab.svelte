<script lang="ts">
	import { RefreshCw, Sparkles, Check, X } from '@lucide/svelte';
	import type { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { AdminSection, AdminEmpty, AdminBadge, AdminStatCard } from '$lib/components/admin/shell';
	import RecommendationDismissalModal from '$lib/components/admin/adaptive-learning/RecommendationDismissalModal.svelte';

	interface Props {
		store: typeof adaptiveLearningStore;
		onGenerate: () => void;
		onRefresh: () => void;
	}

	const { store, onGenerate, onRefresh }: Props = $props();

	let locallyHidden = $state<Set<string>>(new Set());
	let acceptingId = $state<string | null>(null);

	let dismissModalOpen = $state(false);
	let pendingDismissId = $state<string | null>(null);
	let pendingDismissTitle = $state('');

	const visibleRecommendations = $derived(
		store.recommendations.filter((r) => !locallyHidden.has(r.id))
	);

	async function accept(id: string) {
		const card = store.recommendations.find((r) => r.id === id);
		try {
			acceptingId = id;
			const res = await apiService.post(
				`/api/SemanticIntelligence/learning/recommendations/${encodeURIComponent(id)}/accept`,
				{
					notes: 'Accepted from Recommendations tab',
					metricKey: (card as { metricKey?: string } | undefined)?.metricKey ?? null,
					scraperId: card?.scraperIds?.[0] ?? null,
					domain: null
				}
			);
			if (!res.success) throw new Error(res.error || 'Accept failed');
			locallyHidden = new Set([...locallyHidden, id]);
			notifications.add({
				type: 'success',
				title: 'Recommendation accepted',
				message: 'A rule_proposed envelope was published; check the Rules tab in a moment.',
				duration: 4000
			});
		} catch (err) {
			notifications.add({
				type: 'error',
				title: 'Accept failed',
				message: err instanceof Error ? err.message : String(err),
				duration: 5000
			});
		} finally {
			acceptingId = null;
		}
	}

	function openDismiss(id: string) {
		const card = store.recommendations.find((r) => r.id === id);
		pendingDismissId = id;
		pendingDismissTitle = card?.title ?? id;
		dismissModalOpen = true;
	}

	async function confirmDismiss(reason: string, category: string) {
		if (!pendingDismissId) return;
		const id = pendingDismissId;
		await store.dismissRecommendationWithReason(id, reason, category);
		locallyHidden = new Set([...locallyHidden, id]);
		dismissModalOpen = false;
		pendingDismissId = null;
	}

	function priorityTone(p: string): 'danger' | 'warning' | 'info' | 'success' {
		switch (p) {
			case 'critical':
				return 'danger';
			case 'high':
				return 'warning';
			case 'medium':
				return 'info';
			default:
				return 'success';
		}
	}
</script>

<AdminSection
	title="Learning recommendations"
	description="Optimizer-proposed rule changes derived from recent feedback patterns. Each card includes expected improvement, effort, and the concrete steps to apply."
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
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-indigo-400/30 bg-indigo-400/10 px-3 py-1.5 text-sm font-medium text-indigo-100 hover:bg-indigo-400/20"
			onclick={onGenerate}
		>
			<Sparkles class="h-4 w-4" />
			Generate fresh
		</button>
	{/snippet}

	{#if store.loading}
		<p class="py-6 text-center text-cyan-300/60">Loading recommendations…</p>
	{:else if store.recommendationsError}
		<div role="alert" class="rounded-md border border-red-400/30 bg-red-950/30 p-4 text-sm text-red-200">
			<p class="font-semibold">Couldn't load recommendations</p>
			<p class="mt-1 text-red-200/80">{store.recommendationsError}</p>
			<button
				class="mt-3 rounded border border-red-400/40 px-3 py-1 text-xs text-red-100 hover:bg-red-900/40"
				onclick={() => store.generateLearningRecommendations()}
			>Retry</button>
		</div>
	{:else if visibleRecommendations.length === 0}
		<AdminEmpty
			title={store.recommendations.length === 0 ? 'No recommendations yet' : 'All recommendations handled'}
			description="Recommendations populate as the optimizer observes per-rule application outcomes. Trigger an optimization from the Scrapers tab or click 'Generate fresh'."
		/>
	{:else}
		<div class="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
			{#each visibleRecommendations as rec (rec.id)}
				<div
					data-testid="recommendation-card"
					data-recommendation-id={rec.id}
					class="flex flex-col gap-3 rounded-md border border-cyan-400/15 bg-slate-900/40 p-4"
				>
					<div class="flex items-start justify-between gap-2">
						<div class="min-w-0 flex-1">
							<h5 class="text-sm font-semibold text-cyan-100">{rec.title}</h5>
							<span class="mt-0.5 text-[10px] uppercase tracking-wide text-cyan-300/60">{rec.type}</span>
						</div>
						<AdminBadge tone={priorityTone(rec.priority)} uppercase>{rec.priority}</AdminBadge>
					</div>

					<p class="text-xs leading-relaxed text-cyan-200/80">{rec.description}</p>

					<div class="grid grid-cols-2 gap-2">
						<AdminStatCard
							label="Expected lift"
							value={`${(rec.expectedImprovement * 100).toFixed(1)}%`}
							tone="good"
						/>
						<AdminStatCard
							label="Confidence"
							value={`${(rec.confidence * 100).toFixed(0)}%`}
						/>
						<AdminStatCard label="Effort" value={rec.effort} tone="neutral" />
						<AdminStatCard label="Timeline" value={rec.timeline} tone="neutral" />
					</div>

					{#if rec.steps && rec.steps.length > 0}
						<details class="text-xs">
							<summary class="cursor-pointer text-cyan-300/80 hover:text-cyan-100">
								Steps ({rec.steps.length})
							</summary>
							<ol class="mt-1 list-decimal pl-4 text-cyan-200/80">
								{#each rec.steps as step}
									<li>{step}</li>
								{/each}
							</ol>
						</details>
					{/if}

					{#if rec.metrics && rec.metrics.length > 0}
						<div class="flex flex-wrap gap-1">
							{#each rec.metrics as tag}
								<AdminBadge tone="purple" size="xs">{tag}</AdminBadge>
							{/each}
						</div>
					{/if}

					<div class="mt-1 flex flex-wrap gap-2">
						<button
							type="button"
							class="inline-flex items-center gap-1.5 rounded-md border border-emerald-400/30 bg-emerald-400/10 px-2 py-1 text-xs font-medium text-emerald-100 hover:bg-emerald-400/20 disabled:opacity-40"
							disabled={acceptingId === rec.id}
							data-testid="recommendation-accept"
							onclick={() => accept(rec.id)}
						>
							<Check class="h-3 w-3" />
							{acceptingId === rec.id ? 'Accepting…' : 'Accept'}
						</button>
						<button
							type="button"
							class="inline-flex items-center gap-1.5 rounded-md border border-slate-400/20 px-2 py-1 text-xs text-cyan-300/80 hover:bg-slate-400/10"
							onclick={() => openDismiss(rec.id)}
						>
							<X class="h-3 w-3" />
							Dismiss
						</button>
					</div>
				</div>
			{/each}
		</div>
	{/if}
</AdminSection>

<RecommendationDismissalModal
	open={dismissModalOpen}
	target={`recommendation "${pendingDismissTitle}"`}
	kindLabel="recommendation"
	onConfirm={confirmDismiss}
	onCancel={() => { dismissModalOpen = false; pendingDismissId = null; }}
/>
