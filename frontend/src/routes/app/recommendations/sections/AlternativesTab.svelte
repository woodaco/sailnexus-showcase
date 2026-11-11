<script lang="ts">
	import { goto } from '$app/navigation';
	import { formatPrice } from '$lib/types/boat';
	import * as Card from '$lib/components/ui/card';
	import * as Button from '$lib/components/ui/button';
	import { Lightbulb, BarChart3, Eye } from '@lucide/svelte';
	import type { RecommendationResult } from '$lib/types/recommendations';

	interface Props {
		recommendationResult: RecommendationResult | null;
	}

	const { recommendationResult }: Props = $props();
</script>

<div class="space-y-6">
	<Card.Root class="border-ocean-200/60 dark:border-ocean-900/60 bg-ocean-50/40 dark:bg-ocean-950/30">
		<Card.Content class="p-4 sm:p-5 flex items-start gap-3">
			<Lightbulb class="w-5 h-5 mt-0.5 flex-shrink-0 text-ocean-600 dark:text-ocean-300" />
			<div class="space-y-1">
				<p class="text-sm font-semibold">Alternative directions worth a look</p>
				<p class="text-sm text-muted-foreground">
					Each card below groups boats that don't match your primary
					recommendation exactly but are close on the dimensions you
					care about — same use-case, similar budget band, or
					comparable cruising range. They're a way to widen the
					search without losing the criteria that matter.
				</p>
			</div>
		</Card.Content>
	</Card.Root>

	{#if (recommendationResult?.alternatives?.length ?? 0) > 0}
		<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
			{#each recommendationResult?.alternatives ?? [] as alternative}
				<Card.Root class="hover:-translate-y-1 hover:shadow-xl active:translate-y-0 transition-all duration-300">
					<Card.Header>
						<Card.Title
							class="text-lg"
							title="The shared trait that links these alternatives — e.g. 'cruisers under 35ft' or 'bluewater capable'."
						>
							{alternative.title ?? alternative.description}
						</Card.Title>
					</Card.Header>
					<Card.Content class="space-y-3">
						<p class="text-sm text-muted-foreground">{alternative.description}</p>

						<div class="flex items-center justify-between">
							<div title="Mean asking price across the boats in this alternative group.">
								<div class="font-semibold">{formatPrice(alternative.avgPrice)}</div>
								<div class="text-sm text-muted-foreground">Average price</div>
							</div>
							<div
								class="text-right"
								title="How many active listings currently match this alternative direction."
							>
								<div class="font-semibold">{alternative.count}</div>
								<div class="text-sm text-muted-foreground">Options</div>
							</div>
						</div>

						<Button.Root
							variant="outline"
							class="w-full active:scale-[0.97] transition-transform duration-150"
							title="Open the boat-listings view filtered to just these alternatives."
							onclick={() => goto(`/app/comparison?ids=${alternative.boatIds.join(',')}`)}
						>
							<Eye class="w-4 h-4 mr-2" />
							View Options
						</Button.Root>
					</Card.Content>
				</Card.Root>
			{/each}
		</div>
	{:else}
		<Card.Root class="border-dashed">
			<Card.Content class="p-12 text-center">
				<BarChart3 class="w-16 h-16 text-muted-foreground mx-auto mb-4" />
				<h3 class="text-xl font-semibold mb-2">No Alternatives Available</h3>
				<p class="text-muted-foreground">
					Alternative options will appear here based on your recommendations.
				</p>
			</Card.Content>
		</Card.Root>
	{/if}
</div>
