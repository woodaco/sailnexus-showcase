<script lang="ts">
	import { fly } from 'svelte/transition';
	import * as Card from '$lib/components/ui/card';
	import * as Tooltip from '$lib/components/ui/tooltip';
	import { Layers, Info, RefreshCw, AlertTriangle } from '@lucide/svelte';
	import type { BoatListing } from '$lib/types/boat';
	import type { SemanticSimilarityResponse } from '$lib/services/apiService';

	interface Props {
		comparisonBoats: BoatListing[];
		semanticSimilarity: SemanticSimilarityResponse | null;
		isLoadingSimilarity: boolean;
		similarityError: string | null;
	}

	const {
		comparisonBoats,
		semanticSimilarity,
		isLoadingSimilarity,
		similarityError,
	}: Props = $props();
</script>

<div class="mb-8" in:fly={{ y: 20, duration: 400, delay: 150 }} data-testid="semantic-similarity-card">
	<Card.Root class="overflow-hidden border-purple-200 dark:border-purple-800">
		<Card.Header class="bg-gradient-to-r from-purple-50 to-violet-50 dark:from-purple-900/20 dark:to-violet-900/20 border-b border-purple-200 dark:border-purple-700">
			<Card.Title class="flex items-center gap-2">
				<Layers class="w-5 h-5 text-purple-600" />
				Style similarity
				<Tooltip.Root>
					<Tooltip.Trigger class="inline-flex items-center text-purple-500 hover:text-purple-700 dark:text-purple-400 dark:hover:text-purple-200 focus:outline-none focus:ring-2 focus:ring-purple-400 rounded-full" aria-label="About style similarity">
						<Info class="w-4 h-4" />
					</Tooltip.Trigger>
					<Tooltip.Content side="top" class="max-w-xs text-xs">
						Based on AI analysis of design, build quality, and use case.
					</Tooltip.Content>
				</Tooltip.Root>
			</Card.Title>
		</Card.Header>
		<Card.Content class="p-6">
			{#if isLoadingSimilarity}
				<div class="flex flex-col items-center justify-center py-8 gap-4" data-testid="similarity-loading" role="status" aria-live="polite">
					<div class="flex items-center justify-center gap-6 w-full max-w-xl mb-2">
						<div class="text-right flex-1 space-y-2">
							<div class="h-4 bg-purple-100 dark:bg-purple-900/30 rounded animate-pulse ml-auto w-3/4"></div>
							<div class="h-3 bg-purple-100 dark:bg-purple-900/30 rounded animate-pulse ml-auto w-1/3"></div>
						</div>
						<div class="flex-shrink-0 w-24 h-24 rounded-full bg-purple-100 dark:bg-purple-900/30 animate-pulse"></div>
						<div class="text-left flex-1 space-y-2">
							<div class="h-4 bg-purple-100 dark:bg-purple-900/30 rounded animate-pulse w-3/4"></div>
							<div class="h-3 bg-purple-100 dark:bg-purple-900/30 rounded animate-pulse w-1/3"></div>
						</div>
					</div>
					<div class="w-full max-w-md h-3 bg-purple-100 dark:bg-purple-900/30 rounded-full animate-pulse"></div>
					<div class="flex items-center gap-2">
						<RefreshCw class="w-4 h-4 text-purple-600 animate-spin" />
						<span class="text-sm text-neutral-600 dark:text-neutral-400">Computing similarity…</span>
					</div>
				</div>
			{:else if similarityError}
				<div class="flex items-center justify-center py-6 gap-3 text-neutral-500 dark:text-neutral-400" data-testid="similarity-error">
					<AlertTriangle class="w-5 h-5" />
					<span class="text-sm">Similarity analysis unavailable: {similarityError}</span>
				</div>
			{:else if semanticSimilarity}
				<div class="flex flex-col items-center" data-testid="similarity-result">
					<div class="flex items-center justify-center gap-6 w-full max-w-xl mb-4">
						<div class="text-right flex-1">
							<p class="font-semibold text-neutral-900 dark:text-white text-sm truncate">
								{comparisonBoats[0].make} {comparisonBoats[0].model}
							</p>
							<p class="text-xs text-neutral-500">{comparisonBoats[0].year}</p>
						</div>
						<div class="flex-shrink-0 w-24 h-24 rounded-full bg-gradient-to-br from-purple-100 to-violet-100 dark:from-purple-900/40 dark:to-violet-900/40 border-4 border-purple-300 dark:border-purple-700 flex items-center justify-center" data-testid="similarity-score">
							<div class="text-center">
								<span class="text-2xl font-bold text-purple-700 dark:text-purple-300">
									{Math.round((semanticSimilarity.similarityScore ?? 0) * 100)}%
								</span>
							</div>
						</div>
						<div class="text-left flex-1">
							<p class="font-semibold text-neutral-900 dark:text-white text-sm truncate">
								{comparisonBoats[1].make} {comparisonBoats[1].model}
							</p>
							<p class="text-xs text-neutral-500">{comparisonBoats[1].year}</p>
						</div>
					</div>

					<div class="w-full max-w-md mb-3">
						<div class="w-full bg-purple-100 dark:bg-purple-900/30 rounded-full h-3" role="progressbar" aria-valuenow={Math.round((semanticSimilarity.similarityScore ?? 0) * 100)} aria-valuemin={0} aria-valuemax={100} aria-label="Semantic similarity score">
							<div
								class="bg-gradient-to-r from-purple-500 to-violet-500 h-3 rounded-full transition-all duration-700"
								style="width: {Math.min((semanticSimilarity.similarityScore ?? 0) * 100, 100)}%"
							></div>
						</div>
					</div>

					{#if semanticSimilarity.interpretation}
						<p class="text-sm text-purple-700 dark:text-purple-300 text-center max-w-lg" data-testid="similarity-interpretation">
							{semanticSimilarity.interpretation}
						</p>
					{/if}
				</div>
			{/if}
		</Card.Content>
	</Card.Root>
</div>
