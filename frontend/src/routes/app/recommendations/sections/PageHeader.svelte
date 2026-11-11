<script lang="ts">
	import { cn } from '$lib/utils';
	import * as Card from '$lib/components/ui/card';
	import * as Button from '$lib/components/ui/button';
	import * as Tooltip from '$lib/components/ui/tooltip';
	import * as Progress from '$lib/components/ui/progress';
	import PersonalizationOnboarding from '$lib/components/recommendations/PersonalizationOnboarding.svelte';
	import PersonalizationDetailsModal from '$lib/components/recommendations/PersonalizationDetailsModal.svelte';
	import { Brain, Filter, RefreshCw, Target, Info, HelpCircle } from '@lucide/svelte';
	import type { RecommendationResult } from '$lib/types/recommendations';

	interface Props {
		connectionStatus: 'connected' | 'connecting' | 'disconnected';
		isLoading: boolean;
		realTimeUpdates: boolean;
		recommendationsCount: number;
		lastUpdateTime: Date;
		recommendationResult: RecommendationResult | null;
		favoritesCount: number;
		showPersonalizationDetails: boolean;
		onToggleFilters: () => void;
		onRefresh: () => void;
		onSetPersonalizationDetails: (open: boolean) => void;
	}

	let {
		connectionStatus,
		isLoading,
		realTimeUpdates = $bindable(),
		recommendationsCount,
		lastUpdateTime,
		recommendationResult,
		favoritesCount,
		showPersonalizationDetails,
		onToggleFilters,
		onRefresh,
		onSetPersonalizationDetails,
	}: Props = $props();

	function getPersonalizationColor(score: number) {
		if (score >= 80) return 'text-green-600 dark:text-green-400';
		if (score >= 60) return 'text-yellow-600 dark:text-yellow-400';
		return 'text-orange-600 dark:text-orange-400';
	}

	function getPersonalizationLabel(score: number) {
		if (score >= 80) return 'Highly Personalized';
		if (score >= 60) return 'Moderately Personalized';
		return 'Basic Personalization';
	}
</script>

<div class="mb-8">
	<div class="flex items-center justify-between">
		<div>
			<div class="flex items-center gap-3 mb-2">
				<div class="p-3 bg-gradient-to-br from-purple-500 to-indigo-600 rounded-xl shadow-lg">
					<Brain class="w-8 h-8 text-white" />
				</div>
				<div>
					<h1 class="text-3xl font-bold bg-gradient-to-r from-purple-600 to-indigo-600 bg-clip-text text-transparent">
						AI Recommendations
					</h1>
					<p class="text-muted-foreground">
						Personalized sailboat recommendations powered by advanced AI analysis
					</p>
				</div>
			</div>
		</div>

		<div class="flex items-center gap-3">
			<div class="flex items-center gap-2">
				<div class={cn(
					"w-2 h-2 rounded-full",
					connectionStatus === 'connected' ? 'bg-green-500' :
						connectionStatus === 'connecting' ? 'bg-yellow-500 animate-pulse' :
							'bg-red-500'
				)}></div>
				<span class="text-xs text-muted-foreground capitalize">{connectionStatus}</span>
			</div>

			<Button.Root data-testid="recommendations-filters-trigger" variant="outline" class="active:scale-[0.97] transition-transform duration-150" onclick={onToggleFilters}>
				<Filter class="w-4 h-4 mr-2" />
				Filters
			</Button.Root>

			<Button.Root data-testid="recommendations-refresh" class="active:scale-[0.95] active:rotate-180 transition-all duration-300" onclick={onRefresh} disabled={isLoading}>
				<RefreshCw class={cn("w-4 h-4 mr-2", isLoading && "animate-spin")} />
				Refresh
			</Button.Root>

			<div class="flex items-center gap-2">
				<input
					type="checkbox"
					id="realtime"
					bind:checked={realTimeUpdates}
					class="rounded"
				/>
				<label for="realtime" class="text-sm text-muted-foreground">Live Updates</label>
			</div>
		</div>
	</div>

	{#if recommendationsCount > 0}
		<div class="text-right text-xs text-muted-foreground mt-2">
			Last updated: {lastUpdateTime.toLocaleTimeString()}
		</div>
	{/if}

	{#if recommendationResult?.personalizationScore && (recommendationResult.personalizationScore.score ?? 0) < 15 && recommendationsCount === 0}
		<!-- Only surface the "Personalization just getting started" empty-state coaching panel
			 when we have no real recommendations to show. Previously this rendered alongside
			 nine recommendation cards, making the page look uncertain about its own output. -->
		<PersonalizationOnboarding
			{favoritesCount}
			dataPoints={recommendationResult.personalizationScore.dataPoints}
		/>
	{:else if recommendationResult?.personalizationScore}
		<Card.Root data-testid="recommendations-personalization-score" class="mt-4 bg-gradient-to-r from-purple-50 to-indigo-50 dark:from-purple-950/30 dark:to-indigo-950/30 border-purple-200 dark:border-purple-800">
			<Card.Content class="p-4">
				<div class="flex items-center justify-between">
					<div class="flex items-center gap-3">
						<Target class="w-5 h-5 text-purple-600 dark:text-purple-400" />
						<div>
							<div class="flex items-center gap-1.5">
								<h3 class="font-semibold text-purple-700 dark:text-purple-300">
									Personalization Quality
								</h3>
								<Tooltip.Provider delayDuration={150}>
									<Tooltip.Root>
										<Tooltip.Trigger
											class="inline-flex items-center text-purple-500/70 hover:text-purple-700 dark:text-purple-400/70 dark:hover:text-purple-200 transition-colors"
											aria-label="About personalization quality"
											data-testid="personalization-quality-tooltip-trigger"
										>
											<Info class="w-3.5 h-3.5" />
										</Tooltip.Trigger>
										<Tooltip.Content
											class="max-w-xs rounded-md border border-neutral-200 dark:border-neutral-700 bg-white dark:bg-neutral-900 text-neutral-700 dark:text-neutral-200 shadow-lg p-3 text-xs z-50"
											side="top"
											sideOffset={6}
										>
											Calculated from your favorites, searches, and viewed
											boats. Improves as you use the app.
										</Tooltip.Content>
									</Tooltip.Root>
								</Tooltip.Provider>
							</div>
							{#if recommendationResult.personalizationScore?.dataPoints}
								<p class="text-sm text-purple-600 dark:text-purple-400">
									Based on {recommendationResult.personalizationScore.dataPoints} data points
								</p>
							{/if}
						</div>
					</div>

					{#if recommendationResult.personalizationScore?.score !== undefined}
						<div class="text-right">
							<div class={cn("text-2xl font-bold", getPersonalizationColor(recommendationResult.personalizationScore.score))}>
								{recommendationResult.personalizationScore.score.toFixed(0)}%
							</div>
							<div class="text-sm text-muted-foreground">
								{getPersonalizationLabel(recommendationResult.personalizationScore.score)}
							</div>
							<button
								type="button"
								class="mt-1 inline-flex items-center gap-1 text-xs text-purple-600 hover:text-purple-800 dark:text-purple-400 dark:hover:text-purple-200 underline-offset-2 hover:underline"
								onclick={() => onSetPersonalizationDetails(true)}
								data-testid="personalization-how-it-works"
							>
								<HelpCircle class="w-3 h-3" />
								How it works
							</button>
						</div>
					{/if}
				</div>

				{#if recommendationResult.personalizationScore?.score !== undefined}
					<div class="mt-3">
						<Progress.Root value={recommendationResult.personalizationScore.score} class="h-2 bg-gradient-to-r from-purple-500 to-indigo-500" />
					</div>
					<p class="mt-2 text-xs text-muted-foreground">
						Calculated from your favorites, searches, and viewed boats —
						<button
							type="button"
							class="underline underline-offset-2 hover:text-purple-700 dark:hover:text-purple-300"
							onclick={() => onSetPersonalizationDetails(true)}
							data-testid="personalization-how-it-works-caption"
						>
							how it works
						</button>
					</p>
				{/if}
			</Card.Content>
		</Card.Root>
	{/if}

	<PersonalizationDetailsModal
		open={showPersonalizationDetails}
		onOpenChange={onSetPersonalizationDetails}
		score={recommendationResult?.personalizationScore}
		{favoritesCount}
	/>
</div>
