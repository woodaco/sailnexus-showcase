<script lang="ts">
	import { goto } from '$app/navigation';
	import { cn } from '$lib/utils';
	import { formatPrice } from '$lib/types/boat';
	import * as Card from '$lib/components/ui/card';
	import * as Button from '$lib/components/ui/button';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import RecommendationCard from '$lib/components/recommendations/RecommendationCard.svelte';
	import { AlertTriangle, Target, Settings, Star, TrendingUp, DollarSign, Heart, GitCompare, RefreshCw } from '@lucide/svelte';
	import type { BoatRecommendationDto } from '$lib/types/recommendations';
	import type { LocationScoreDto } from '$lib/types/locationIntelligence';

	interface Props {
		isLoading: boolean;
		error: string | null;
		recommendations: BoatRecommendationDto[];
		viewMode: 'grid' | 'list';
		selectedRecommendations: Set<number>;
		favoriteRecommendations: Set<number>;
		locationScoresByBoatId: Record<number, LocationScoreDto>;
		onLoad: () => void;
		onSetViewMode: (mode: 'grid' | 'list') => void;
		onView: (rec: BoatRecommendationDto) => Promise<void> | void;
		onFavorite: (rec: BoatRecommendationDto) => Promise<void> | void;
		onCompare: (rec: BoatRecommendationDto) => Promise<void> | void;
	}

	const {
		isLoading,
		error,
		recommendations,
		viewMode,
		selectedRecommendations,
		favoriteRecommendations,
		locationScoresByBoatId,
		onLoad,
		onSetViewMode,
		onView,
		onFavorite,
		onCompare,
	}: Props = $props();
</script>

<div class="space-y-6">
	{#if isLoading}
		<div class="flex items-center justify-center py-12">
			<LoadingSpinner size="lg" testId="loading-spinner-recommendations" />
			<span class="ml-3 text-lg">Generating personalized recommendations...</span>
		</div>
	{:else if error}
		<Card.Root data-testid="recommendations-error-state" class="border-red-200 dark:border-red-800">
			<Card.Content class="p-6 text-center">
				<AlertTriangle class="w-12 h-12 text-red-500 mx-auto mb-4" />
				<h3 class="text-lg font-semibold text-red-700 dark:text-red-300 mb-2">
					Error Loading Recommendations
				</h3>
				<p class="text-red-600 dark:text-red-400 mb-4">{error}</p>
				<Button.Root onclick={onLoad}>
					<RefreshCw class="w-4 h-4 mr-2" />
					Try Again
				</Button.Root>
			</Card.Content>
		</Card.Root>
	{:else if recommendations.length === 0}
		<Card.Root data-testid="recommendations-empty-state" class="border-dashed">
			<Card.Content class="p-12 text-center">
				<Target class="w-16 h-16 text-muted-foreground mx-auto mb-4" />
				<h3 class="text-xl font-semibold mb-2">No Recommendations Available</h3>
				<p class="text-muted-foreground mb-6">
					We need more information about your preferences to generate personalized recommendations.
				</p>
				<Button.Root onclick={() => goto('/app/preferences')}>
					<Settings class="w-4 h-4 mr-2" />
					Update Preferences
				</Button.Root>
			</Card.Content>
		</Card.Root>
	{:else}
		<div class="grid grid-cols-1 md:grid-cols-4 gap-4 mb-6">
			<Card.Root data-testid="recommendations-count" class="hover:-translate-y-1 hover:shadow-xl transition-all duration-300">
				<Card.Content class="p-4 text-center">
					<Star class="w-8 h-8 text-yellow-500 mx-auto mb-2" />
					<div class="text-2xl font-bold">{recommendations.length}</div>
					<div class="text-sm text-muted-foreground">Recommendations</div>
				</Card.Content>
			</Card.Root>

			<Card.Root data-testid="recommendations-avg-score" class="hover:-translate-y-1 hover:shadow-xl transition-all duration-300">
				<Card.Content class="p-4 text-center">
					<TrendingUp class="w-8 h-8 text-green-500 mx-auto mb-2" />
					<div class="text-2xl font-bold">
						{(recommendations.reduce((sum, r) => sum + r.recommendationScore, 0) / recommendations.length).toFixed(0)}
					</div>
					<div class="text-sm text-muted-foreground">Avg Match Score</div>
				</Card.Content>
			</Card.Root>

			<Card.Root data-testid="recommendations-avg-price" class="hover:-translate-y-1 hover:shadow-xl transition-all duration-300">
				<Card.Content class="p-4 text-center">
					<DollarSign class="w-8 h-8 text-blue-500 mx-auto mb-2" />
					<div class="text-2xl font-bold">
						{formatPrice(recommendations.reduce((sum, r) => sum + r.price, 0) / recommendations.length)}
					</div>
					<div class="text-sm text-muted-foreground">Avg Price</div>
				</Card.Content>
			</Card.Root>

			<Card.Root class="hover:-translate-y-1 hover:shadow-xl transition-all duration-300">
				<Card.Content class="p-4 text-center">
					<Heart class="w-8 h-8 text-coral-500 mx-auto mb-2" />
					<div class="text-2xl font-bold">{favoriteRecommendations.size}</div>
					<div class="text-sm text-muted-foreground">Favorites</div>
				</Card.Content>
			</Card.Root>
		</div>

		<div class="flex items-center justify-between mb-6">
			<div class="flex items-center gap-2">
				<span class="text-sm font-medium">View:</span>
				<Button.Root
					data-testid="recommendations-view-grid"
					variant={viewMode === 'grid' ? 'default' : 'outline'}
					size="sm"
					class="active:scale-[0.95] transition-transform duration-150"
					onclick={() => onSetViewMode('grid')}
				>
					Grid
				</Button.Root>
				<Button.Root
					data-testid="recommendations-view-list"
					variant={viewMode === 'list' ? 'default' : 'outline'}
					size="sm"
					class="active:scale-[0.95] transition-transform duration-150"
					onclick={() => onSetViewMode('list')}
				>
					List
				</Button.Root>
			</div>

			{#if selectedRecommendations.size > 0}
				<Button.Root onclick={() => goto(`/app/comparison?ids=${Array.from(selectedRecommendations).join(',')}`)}>
					<GitCompare class="w-4 h-4 mr-2" />
					Compare ({selectedRecommendations.size})
				</Button.Root>
			{/if}
		</div>

		<div data-testid="recommendations-grid" class={cn(
			"grid gap-6",
			viewMode === 'grid' ? "grid-cols-1 md:grid-cols-2 lg:grid-cols-3" : "grid-cols-1"
		)}>
			{#each recommendations as recommendation (recommendation.boatId)}
				<div data-testid="recommendation-card">
					<RecommendationCard
						{recommendation}
						onDetail={() => onView(recommendation)}
						onFavorite={() => onFavorite(recommendation)}
						onCompare={() => onCompare(recommendation)}
						isSelected={selectedRecommendations.has(recommendation.boatId)}
						isFavorite={favoriteRecommendations.has(recommendation.boatId)}
						showFullAnalysis={true}
						viewMode={viewMode === 'grid' ? 'detailed' : 'compact'}
						locationScore={locationScoresByBoatId[recommendation.boatId]}
					/>
				</div>
			{/each}
		</div>
	{/if}
</div>
