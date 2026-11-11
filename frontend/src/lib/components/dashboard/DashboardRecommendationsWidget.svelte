<script lang="ts">
	import { Star, MapPin, Anchor, ArrowRight, Zap } from '@lucide/svelte';
	import CollapsibleWidget from './CollapsibleWidget.svelte';
	import { fly } from 'svelte/transition';
	import type { RecommendationDto } from '$lib/types/dashboard';

	let {
		recommendations,
		formatPrice
	}: {
		recommendations: RecommendationDto[];
		formatPrice: (price: number) => string;
	} = $props();
</script>

<CollapsibleWidget
	widgetId="recommendations"
	testId="recommendations-widget"
	accentGradient="from-sunset-400 via-coral-400 to-sunset-400"
	minHeight=""
>
	{#snippet headerContent()}
		<div class="flex items-center justify-between w-full">
			<h3 class="text-xl font-bold text-neutral-900 dark:text-white flex items-center gap-3" data-testid="recommendations-title">
				<div class="w-8 h-8 rounded-lg bg-gradient-to-br from-sunset-100 to-sunset-200
					dark:from-sunset-900 dark:to-sunset-800 flex items-center justify-center">
					<Star class="w-4 h-4 text-sunset-600 dark:text-sunset-400" />
				</div>
				Recommended for You
			</h3>
			{#if recommendations.length > 0}
				<a href="/app/analytics" class="text-sm font-medium text-ocean-600 hover:text-ocean-700
					flex items-center gap-1 group/link mr-2 hover:translate-x-1 transition-transform duration-200">
					View All
					<ArrowRight class="w-4 h-4 group-hover/link:translate-x-1 transition-transform duration-200" />
				</a>
			{/if}
		</div>
	{/snippet}

	{#snippet children()}
		<div class="p-6">
			{#if recommendations.length > 0}
				<div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-6">
					{#each (recommendations || []).slice(0, 3) as rec, index}
						{@const recTitle = rec.title || [rec.year, rec.make, rec.model].filter(Boolean).join(' ') || 'Boat Listing'}
						{@const recLocation = rec.location || [rec.city, rec.state].filter(Boolean).join(', ')}
						{@const recScore = rec.recommendationScore || 0}
						{@const recReason = rec.recommendationReasons?.[0] || rec.recommendationReason || ''}
						{@const specs = [rec.lengthOverall ? `${rec.lengthOverall}ft` : '', rec.hullMaterial, rec.rigType].filter(Boolean)}
						<a href="/app/boat-listings/{rec.boatId}"
							class="group/rec relative flex flex-col overflow-hidden
								bg-card dark:bg-neutral-800/50
								rounded-2xl border border-border/60 dark:border-neutral-700/50
								shadow-sm hover:shadow-ocean-lg
								hover:border-sunset-300 dark:hover:border-sunset-600
								hover:scale-[1.02] hover:-translate-y-1
								active:translate-y-0 active:shadow-md
								transition-all duration-500 ease-out"
							data-testid="recommendation-card"
							in:fly={{ y: 20, duration: 400, delay: index * 100 }}>

							<!-- Image -->
							<div class="relative h-44 overflow-hidden bg-neutral-100 dark:bg-neutral-800">
								{#if rec.mainImageUrl}
									<img src={rec.mainImageUrl} alt={recTitle}
										class="w-full h-full object-cover group-hover/rec:scale-110 transition-transform duration-700" />
								{:else}
									<div class="w-full h-full bg-gradient-to-br from-sunset-100 to-coral-100
										dark:from-sunset-900 dark:to-coral-900 flex items-center justify-center">
										<Anchor class="w-12 h-12 text-sunset-400" />
									</div>
								{/if}

								{#if recScore > 0}
									<div class="absolute top-3 right-3 flex items-center gap-1 px-2.5 py-1 rounded-full
										bg-black/60 backdrop-blur-sm text-white text-xs font-semibold">
										<Zap class="w-3 h-3 text-sunset-400" />
										{recScore}% match
									</div>
								{/if}

								{#if rec.condition}
									<div class="absolute top-3 left-3 px-2.5 py-1 rounded-full
										bg-black/60 backdrop-blur-sm text-white text-xs font-medium">
										{rec.condition}
									</div>
								{/if}
							</div>

							<!-- Content -->
							<div class="flex-1 p-4">
								<h4 class="font-semibold text-neutral-900 dark:text-white
									group-hover/rec:text-sunset-600 dark:group-hover/rec:text-sunset-400
									transition-colors duration-300 line-clamp-1">
									{recTitle}
								</h4>
								{#if recLocation}
									<p class="text-sm text-neutral-500 mt-1 flex items-center gap-1.5">
										<MapPin class="w-3.5 h-3.5 flex-shrink-0" />
										<span class="line-clamp-1">{recLocation}</span>
									</p>
								{/if}

								{#if specs.length > 0}
									<div class="flex flex-wrap gap-1.5 mt-2">
										{#each specs as spec}
											<span class="px-2 py-0.5 text-xs font-medium rounded-full
												bg-neutral-100 dark:bg-neutral-700/50 text-neutral-600 dark:text-neutral-300">
												{spec}
											</span>
										{/each}
									</div>
								{/if}

								{#if rec.price > 0}
									<p class="text-lg font-bold text-ocean-600 mt-2">{formatPrice(rec.price)}</p>
								{/if}
								{#if recReason}
									<p class="text-xs text-neutral-500 dark:text-neutral-400 mt-2 line-clamp-2 leading-relaxed">
										{recReason}
									</p>
								{/if}
							</div>
						</a>
					{/each}
				</div>
			{:else}
				<div class="group/empty3 relative flex flex-col items-center justify-center min-h-[200px] p-8
					bg-gradient-to-br from-sunset-100 via-sunset-50 to-coral-100
					dark:from-neutral-900 dark:via-neutral-900/90 dark:to-neutral-900/80
					rounded-2xl overflow-hidden">
					<div class="absolute -top-20 -right-20 w-48 h-48
						bg-gradient-to-br from-sunset-200/30 to-transparent dark:from-sunset-800/10 rounded-full blur-3xl pointer-events-none"></div>
					<div class="absolute -bottom-20 -left-20 w-48 h-48
						bg-gradient-to-br from-coral-200/30 to-transparent dark:from-coral-800/10 rounded-full blur-3xl pointer-events-none"></div>

					<div class="relative mb-4">
						<div class="w-16 h-16 rounded-2xl bg-gradient-to-br from-sunset-400 to-coral-500
							flex items-center justify-center shadow-lg
							group-hover/empty3:scale-110 group-hover/empty3:rotate-3 group-hover/empty3:shadow-2xl transition-all duration-300">
							<Star class="w-8 h-8 text-white group-hover/empty3:drop-shadow-lg transition-all duration-300" />
						</div>
					</div>

					<h4 class="text-lg font-bold text-neutral-800 dark:text-neutral-100 mb-2 relative z-10">
						No recommendations yet
					</h4>
					<p class="text-sm text-neutral-600 dark:text-neutral-400 max-w-xs text-center leading-relaxed relative z-10">
						Browse and favorite boats to get personalized recommendations based on your preferences
					</p>
				</div>
			{/if}
		</div>
	{/snippet}
</CollapsibleWidget>
