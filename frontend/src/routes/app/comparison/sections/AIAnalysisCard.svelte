<script lang="ts">
	import { fly } from 'svelte/transition';
	import * as Card from '$lib/components/ui/card';
	import * as Button from '$lib/components/ui/button';
	import { formatPrice } from '$lib/utils/boat';
	import { Star, RefreshCw, Award, ArrowRight, Sailboat, Info, Lock, AlertTriangle, Check } from '@lucide/svelte';
	import type { BoatListing } from '$lib/types/boat';
	import type { BoatListingComparisonAnalysis } from '$lib/services/apiService';

	interface Props {
		comparisonBoats: BoatListing[];
		comparisonAnalysis: BoatListingComparisonAnalysis | null;
		analysisError: string | null;
		isLoadingAnalysis: boolean;
		isPro: boolean;
		onRefresh: () => void;
		onLoad: () => void;
	}

	const {
		comparisonBoats,
		comparisonAnalysis,
		analysisError,
		isLoadingAnalysis,
		isPro,
		onRefresh,
		onLoad,
	}: Props = $props();
</script>

<div in:fly={{ y: 20, duration: 400, delay: 300 }}>
	<Card.Root>
		<Card.Header class="bg-gradient-to-r from-indigo-50 to-purple-50 dark:from-indigo-900/20 dark:to-purple-900/20 border-b border-neutral-200 dark:border-neutral-700">
			<div class="flex items-center justify-between">
				<Card.Title class="flex items-center gap-2">
					<Star class="w-5 h-5 text-indigo-600" />
					AI Comparison Analysis
				</Card.Title>
				{#if isPro && !isLoadingAnalysis && comparisonAnalysis}
					<Button.Root variant="ghost" size="sm" onclick={onRefresh}>
						<RefreshCw class="w-4 h-4 mr-2" />
						Refresh
					</Button.Root>
				{/if}
			</div>
		</Card.Header>
		<Card.Content class="p-6">
			{#if !isPro}
				<div class="flex flex-col items-center justify-center py-12 text-center">
					<div class="w-16 h-16 rounded-full bg-indigo-100 dark:bg-indigo-900/30 flex items-center justify-center mb-4">
						<Lock class="w-8 h-8 text-indigo-600" />
					</div>
					<h3 class="font-bold text-lg text-neutral-900 dark:text-white mb-2">AI analysis is a Pro feature</h3>
					<p class="text-neutral-600 dark:text-neutral-400 mb-4 max-w-md">
						Upgrade to Pro to get an expert, AI-authored side-by-side breakdown of these boats — value, capability,
						condition, and a recommended pick.
					</p>
					<Button.Root href="/pricing" variant="default">
						Upgrade to Pro
					</Button.Root>
				</div>
			{:else if isLoadingAnalysis}
				<div class="flex flex-col items-center justify-center py-12">
					<div class="w-16 h-16 rounded-full bg-indigo-100 dark:bg-indigo-900/30 flex items-center justify-center mb-4">
						<RefreshCw class="w-8 h-8 text-indigo-600 animate-spin" />
					</div>
					<p class="text-neutral-600 dark:text-neutral-400">Analyzing boats with AI...</p>
				</div>
			{:else if analysisError}
				<div class="flex flex-col items-center justify-center py-12 text-center">
					<div class="w-16 h-16 rounded-full bg-amber-100 dark:bg-amber-900/30 flex items-center justify-center mb-4">
						<AlertTriangle class="w-8 h-8 text-amber-600" />
					</div>
					<p class="text-neutral-700 dark:text-neutral-300 mb-1 font-medium">Couldn't generate the analysis</p>
					<p class="text-sm text-neutral-500 dark:text-neutral-400 mb-4 max-w-md">{analysisError}</p>
					<Button.Root onclick={onRefresh} variant="default">
						<RefreshCw class="w-4 h-4 mr-2" />
						Try again
					</Button.Root>
				</div>
			{:else if comparisonAnalysis}
				<div class="space-y-6">
					<div class="prose dark:prose-invert max-w-none">
						<div class="text-neutral-700 dark:text-neutral-300 leading-relaxed whitespace-pre-line">
							{comparisonAnalysis.analysis}
						</div>
					</div>

					{#if comparisonAnalysis.keyDifferentiators.length > 0}
						<div class="p-5 bg-neutral-50 dark:bg-neutral-800/50 rounded-xl border border-neutral-200 dark:border-neutral-700">
							<h3 class="font-semibold text-neutral-900 dark:text-white mb-3">Key differences</h3>
							<ul class="space-y-2">
								{#each comparisonAnalysis.keyDifferentiators as point}
									<li class="flex items-start gap-2 text-neutral-700 dark:text-neutral-300">
										<Check class="w-4 h-4 text-indigo-500 mt-1 shrink-0" />
										<span>{point}</span>
									</li>
								{/each}
							</ul>
						</div>
					{/if}

					{#if comparisonAnalysis.recommendedChoice}
						<div class="p-6 bg-gradient-to-r from-green-50 to-emerald-50 dark:from-green-900/20 dark:to-emerald-900/20 border border-green-200 dark:border-green-800 rounded-xl">
							<div class="flex items-center gap-3 mb-3">
								<div class="w-10 h-10 rounded-full bg-green-500 flex items-center justify-center">
									<Award class="w-5 h-5 text-white" />
								</div>
								<h3 class="font-bold text-lg text-green-800 dark:text-green-200">Recommended Choice</h3>
							</div>
							<p class="text-green-700 dark:text-green-300">{comparisonAnalysis.recommendedChoice}</p>
						</div>
					{/if}

					<div class="p-6 bg-gradient-to-r from-indigo-50 to-purple-50 dark:from-indigo-900/20 dark:to-purple-900/20 rounded-xl">
						<h3 class="font-bold text-lg text-indigo-800 dark:text-indigo-200 mb-4">Next Steps</h3>
						<div class="grid grid-cols-1 md:grid-cols-{Math.min(comparisonBoats.length, 3)} gap-4">
							{#each comparisonBoats as boat}
								<a
									href="/app/boat-listings/{boat.id}"
									class="flex items-center justify-between p-4 bg-white dark:bg-neutral-800 rounded-xl border hover:shadow-lg transition-all duration-300 group {comparisonAnalysis.recommendedListingId === boat.id ? 'border-green-400 dark:border-green-600 ring-1 ring-green-400/40' : 'border-indigo-200 dark:border-indigo-800 hover:border-indigo-300 dark:hover:border-indigo-700'}"
								>
									<div class="flex items-center gap-3">
										{#if boat.mainImageUrl}
											<img src={boat.mainImageUrl} alt="" class="w-12 h-12 rounded-lg object-cover" />
										{:else}
											<div class="w-12 h-12 rounded-lg bg-neutral-200 dark:bg-neutral-700 flex items-center justify-center">
												<Sailboat class="w-6 h-6 text-neutral-400" />
											</div>
										{/if}
										<div>
											<div class="flex items-center gap-2">
												<p class="font-medium text-neutral-900 dark:text-white">{boat.make} {boat.model}</p>
												{#if comparisonAnalysis.recommendedListingId === boat.id}
													<span class="text-[10px] font-semibold uppercase tracking-wide px-1.5 py-0.5 rounded bg-green-500 text-white">Top pick</span>
												{/if}
											</div>
											<p class="text-sm text-neutral-500">{formatPrice(boat.price)}</p>
										</div>
									</div>
									<ArrowRight class="w-5 h-5 text-indigo-600 dark:text-indigo-400 group-hover:translate-x-1 transition-transform" />
								</a>
							{/each}
						</div>
					</div>

					<div class="flex items-center justify-between text-sm text-neutral-500 dark:text-neutral-400 pt-4 border-t border-neutral-200 dark:border-neutral-700">
						<span>Analysis generated on {new Date(comparisonAnalysis.generatedAt).toLocaleString()}</span>
						<Button.Root variant="ghost" size="sm" onclick={onRefresh}>
							<RefreshCw class="w-4 h-4 mr-2" />
							Regenerate
						</Button.Root>
					</div>
				</div>
			{:else}
				<div class="flex flex-col items-center justify-center py-12 text-center">
					<Info class="w-12 h-12 text-neutral-400 mb-4" />
					<p class="text-neutral-600 dark:text-neutral-400 mb-4">Generate an AI-powered breakdown of these boats.</p>
					<Button.Root onclick={onLoad} variant="default">
						Generate Analysis
					</Button.Root>
				</div>
			{/if}
		</Card.Content>
	</Card.Root>
</div>
