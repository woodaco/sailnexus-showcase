<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Users, Crown, Zap, Target, Lightbulb, ArrowUpRight, CheckCircle } from '@lucide/svelte';
	import { semanticStore } from '$lib/stores/semanticStore.svelte';
	import { formatPrice, formatPercent, getPositionBadgeVariant } from './marketHelpers';

	const ca = $derived(semanticStore.competitiveAnalysis);
</script>

{#if ca}
	<Card>
		<CardHeader>
			<CardTitle class="flex items-center justify-between">
				<div class="flex items-center gap-2">
					<Users class="h-5 w-5 text-orange-600" />
					Competitive Analysis
				</div>
				<div class="flex items-center gap-2">
					<Badge variant={ca.competitiveIntensity === 'high' ? 'destructive' : ca.competitiveIntensity === 'medium' ? 'secondary' : 'default'}>
						{ca.competitiveIntensity || 'N/A'} intensity
					</Badge>
				</div>
			</CardTitle>
		</CardHeader>
		<CardContent class="space-y-6">
			{#if ca.marketOverview}
				<p class="text-sm text-muted-foreground">{ca.marketOverview}</p>
			{/if}

			{#if ca.competitors && ca.competitors.length > 0}
				<div class="space-y-3">
					<h4 class="font-semibold flex items-center gap-2">
						<Crown class="h-4 w-4 text-yellow-500" />
						Market Leaders
					</h4>
					<div class="overflow-x-auto">
						<table class="w-full text-sm">
							<thead>
								<tr class="border-b">
									<th class="text-left py-2 px-3 font-medium">Manufacturer</th>
									<th class="text-right py-2 px-3 font-medium">Market Share</th>
									<th class="text-right py-2 px-3 font-medium">Avg Price</th>
									<th class="text-right py-2 px-3 font-medium">Listings</th>
									<th class="text-left py-2 px-3 font-medium">Position</th>
									<th class="text-left py-2 px-3 font-medium">Strengths</th>
								</tr>
							</thead>
							<tbody>
								{#each ca.competitors.slice(0, 10) as competitor, i}
									<tr class="border-b hover:bg-muted/50 transition-colors">
										<td class="py-2 px-3 font-medium">
											{#if i === 0}
												<Crown class="h-3.5 w-3.5 text-yellow-500 inline mr-1" />
											{/if}
											{competitor.name}
										</td>
										<td class="text-right py-2 px-3">{formatPercent(competitor.marketShare)}</td>
										<td class="text-right py-2 px-3">{formatPrice(competitor.averagePrice)}</td>
										<td class="text-right py-2 px-3">{competitor.listingCount}</td>
										<td class="py-2 px-3">
											<Badge variant={getPositionBadgeVariant(competitor.pricingStrategy)} class="text-xs">
												{competitor.pricingStrategy || 'N/A'}
											</Badge>
										</td>
										<td class="py-2 px-3">
											{#if competitor.strengths && competitor.strengths.length > 0}
												<span class="text-xs text-muted-foreground">{competitor.strengths.slice(0, 2).join(', ')}</span>
											{/if}
										</td>
									</tr>
								{/each}
							</tbody>
						</table>
					</div>
				</div>
			{/if}

			<div class="grid grid-cols-1 md:grid-cols-2 gap-4">
				{#if ca.marketGaps && ca.marketGaps.length > 0}
					<div class="space-y-2">
						<h4 class="font-semibold flex items-center gap-2">
							<Zap class="h-4 w-4 text-blue-500" />
							Market Gaps
						</h4>
						{#each ca.marketGaps as gap}
							<div class="flex items-start gap-2 p-2 bg-blue-50 dark:bg-blue-950/30 rounded-lg border border-blue-200 dark:border-blue-800">
								<Target class="h-4 w-4 text-blue-600 mt-0.5 flex-shrink-0" />
								<p class="text-sm">{gap}</p>
							</div>
						{/each}
					</div>
				{/if}

				{#if ca.strategicRecommendations && ca.strategicRecommendations.length > 0}
					<div class="space-y-2">
						<h4 class="font-semibold flex items-center gap-2">
							<Lightbulb class="h-4 w-4 text-yellow-500" />
							Strategic Recommendations
						</h4>
						{#each ca.strategicRecommendations as rec}
							<div class="flex items-start gap-2 p-2 bg-yellow-50 dark:bg-yellow-950/30 rounded-lg border border-yellow-200 dark:border-yellow-800">
								<ArrowUpRight class="h-4 w-4 text-yellow-600 mt-0.5 flex-shrink-0" />
								<p class="text-sm">{rec}</p>
							</div>
						{/each}
					</div>
				{/if}
			</div>

			{#if ca.keyFindings && ca.keyFindings.length > 0}
				<div class="space-y-2">
					<h4 class="font-semibold flex items-center gap-2">
						<CheckCircle class="h-4 w-4 text-green-500" />
						Key Findings
					</h4>
					<div class="grid grid-cols-1 md:grid-cols-2 gap-2">
						{#each ca.keyFindings as finding}
							<div class="flex items-start gap-2 p-2 bg-green-50 dark:bg-green-950/30 rounded-lg border border-green-200 dark:border-green-800">
								<CheckCircle class="h-4 w-4 text-green-600 mt-0.5 flex-shrink-0" />
								<p class="text-sm">{finding}</p>
							</div>
						{/each}
					</div>
				</div>
			{/if}
		</CardContent>
	</Card>
{/if}
