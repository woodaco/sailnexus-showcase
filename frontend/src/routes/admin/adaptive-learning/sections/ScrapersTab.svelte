<script lang="ts">
	import { RefreshCw, Zap } from '@lucide/svelte';
	import type { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import { AdminSection, AdminEmpty, AdminBadge } from '$lib/components/admin/shell';
	import OptimizationProgressIndicator from '$lib/components/admin/adaptive-learning/OptimizationProgressIndicator.svelte';

	interface Props {
		store: typeof adaptiveLearningStore;
		onRefresh: () => void;
		onOptimize: (scraperId: number) => void;
	}

	const { store, onRefresh, onOptimize }: Props = $props();

	const profiles = $derived(store.scraperProfiles);

	function maturityTone(maturity: string): 'success' | 'info' | 'warning' | 'danger' | 'neutral' {
		switch (maturity) {
			case 'expert':
				return 'success';
			case 'advanced':
				return 'info';
			case 'intermediate':
				return 'warning';
			case 'beginner':
				return 'danger';
			default:
				return 'neutral';
		}
	}
</script>

<AdminSection
	title="Scraper learning profiles"
	description="Per-scraper rule counts, performance, and the optimizer's identified strengths / improvement areas."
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

	{#if profiles.length === 0}
		<AdminEmpty
			title="No scraper profiles yet"
			description="Profiles populate once at least one rule_applied envelope arrives for the scraper."
		/>
	{:else}
		<div class="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
			{#each profiles as profile (profile.scraperId)}
				<div
					data-testid="scraper-card"
					data-scraper-id={profile.scraperId}
					class="flex flex-col gap-3 rounded-md border border-cyan-400/15 bg-slate-900/40 p-4"
				>
					<div class="flex items-start justify-between gap-2">
						<h4 class="text-sm font-semibold text-cyan-100">{profile.scraperName}</h4>
						<AdminBadge tone={maturityTone(profile.learningMaturity)} uppercase>
							{profile.learningMaturity}
						</AdminBadge>
					</div>

					<div class="flex items-center justify-between text-xs text-cyan-300/80">
						<span>Rules: <span class="font-mono text-cyan-100">{profile.activeRules}</span> / {profile.totalRules}</span>
						<span>Performance: <span class="font-mono text-cyan-100">{(profile.averagePerformance * 100).toFixed(1)}%</span></span>
					</div>

					{#if profile.strengths.length > 0}
						<div>
							<h5 class="text-[10px] font-semibold uppercase tracking-wide text-emerald-300/80">Strengths</h5>
							<ul class="mt-1 list-disc pl-4 text-xs text-cyan-200/90">
								{#each profile.strengths as strength}
									<li>{strength}</li>
								{/each}
							</ul>
						</div>
					{/if}

					{#if profile.improvementAreas.length > 0}
						<div>
							<h5 class="text-[10px] font-semibold uppercase tracking-wide text-amber-300/80">Improvement areas</h5>
							<ul class="mt-1 list-disc pl-4 text-xs text-cyan-200/90">
								{#each profile.improvementAreas as area}
									<li>{area}</li>
								{/each}
							</ul>
						</div>
					{/if}

					<div class="mt-1 flex items-center gap-2">
						<button
							type="button"
							class="inline-flex items-center gap-1.5 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-2 py-1 text-xs font-medium text-cyan-100 hover:bg-cyan-400/20"
							data-testid="scraper-optimize"
							onclick={() => onOptimize(profile.scraperId)}
						>
							<Zap class="h-3 w-3" />
							Optimize
						</button>
						<OptimizationProgressIndicator scraperId={profile.scraperId} />
					</div>
				</div>
			{/each}
		</div>
		<div class="mt-3 text-xs text-muted-foreground">
			Showing {profiles.length} of {store.scraperProfilesTotalCount} scraper profiles
		</div>
	{/if}
</AdminSection>
