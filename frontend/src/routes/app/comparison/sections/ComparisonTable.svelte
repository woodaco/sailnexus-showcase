<script lang="ts">
	import { fly } from 'svelte/transition';
	import * as Card from '$lib/components/ui/card';
	import GlossaryText from '$lib/components/atlas/GlossaryText.svelte';
	import { BarChart3, ChevronUp, ChevronDown, Check } from '@lucide/svelte';
	import type { BoatListing } from '$lib/types/boat';
	import {
		metricCategories,
		getMetricValue,
		isHighlighted,
		rowHasDiff,
	} from './metrics';

	interface Props {
		comparisonBoats: BoatListing[];
		expandedSections: Set<string>;
		onToggleSection: (section: string) => void;
	}

	const { comparisonBoats, expandedSections, onToggleSection }: Props = $props();
</script>

<div in:fly={{ y: 20, duration: 400, delay: 200 }}>
	<Card.Root class="mb-8 overflow-hidden" data-testid="comparison-table">
		<Card.Header class="bg-neutral-50 dark:bg-neutral-800/50 border-b border-neutral-200 dark:border-neutral-700">
			<Card.Title class="flex items-center gap-2">
				<BarChart3 class="w-5 h-5 text-indigo-600" />
				Detailed Specifications
			</Card.Title>
		</Card.Header>
		<Card.Content class="p-0">
			{#each metricCategories as category}
				{@const CategoryIcon = category.icon}
				<div class="border-b border-neutral-200 dark:border-neutral-700 last:border-0">
					<button type="button"
						class="w-full flex items-center justify-between p-4 hover:bg-neutral-50 dark:hover:bg-neutral-800/50 active:scale-[0.995] transition-all duration-200"
						data-testid="category-header"
						onclick={() => onToggleSection(category.id)}
					>
						<div class="flex items-center gap-3">
							<div class="w-10 h-10 rounded-lg bg-indigo-100 dark:bg-indigo-900/30 flex items-center justify-center">
								<CategoryIcon class="w-5 h-5 text-indigo-600 dark:text-indigo-400" />
							</div>
							<span class="font-semibold text-neutral-900 dark:text-white">{category.title}</span>
						</div>
						{#if expandedSections.has(category.id)}
							<ChevronUp class="w-5 h-5 text-neutral-400" />
						{:else}
							<ChevronDown class="w-5 h-5 text-neutral-400" />
						{/if}
					</button>

					{#if expandedSections.has(category.id)}
						<div class="border-t border-neutral-100 dark:border-neutral-800" transition:fly={{ y: -10, duration: 200 }}>
							<table class="w-full">
								<tbody>
									{#each category.metrics as metric}
										{@const hasDiff = rowHasDiff(comparisonBoats, metric.key)}
										<tr
											class="hover:bg-ocean-50/50 dark:hover:bg-ocean-950/30 transition-colors duration-200 {hasDiff ? 'bg-amber-50/40 dark:bg-amber-900/10 border-l-4 border-amber-300 dark:border-amber-600' : ''}"
											data-testid="comparison-spec-row"
											data-row-diff={hasDiff ? 'true' : undefined}
										>
											<td class="px-6 py-3 text-sm font-medium text-neutral-700 dark:text-neutral-300 w-48">
												{metric.label}
											</td>
											{#each comparisonBoats as boat}
												{@const highlighted = isHighlighted(comparisonBoats, boat, metric.key, metric.highlight)}
												<td
													class="px-4 py-3 text-center text-sm transition-colors {highlighted ? 'bg-green-50 dark:bg-green-900/20 text-green-700 dark:text-green-300 font-semibold' : hasDiff ? 'bg-amber-50/60 dark:bg-amber-900/15 text-neutral-900 dark:text-white' : 'text-neutral-900 dark:text-white'}"
													data-highlighted={highlighted ? 'true' : undefined}
													data-cell-diff={hasDiff ? 'true' : undefined}
												>
													{#if highlighted}
														<div class="flex items-center justify-center gap-1">
															<Check class="w-4 h-4" />
															<GlossaryText text={metric.format(getMetricValue(boat, metric.key) as number | undefined)} />
														</div>
													{:else}
														<GlossaryText text={metric.format(getMetricValue(boat, metric.key) as number | string | undefined)} />
													{/if}
												</td>
											{/each}
											{#if comparisonBoats.length < 3}
												<td class="px-4 py-3 text-center text-sm text-neutral-300 dark:text-neutral-600">
													-
												</td>
											{/if}
										</tr>
									{/each}
								</tbody>
							</table>
						</div>
					{/if}
				</div>
			{/each}
		</Card.Content>
	</Card.Root>
</div>
