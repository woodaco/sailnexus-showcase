<script lang="ts">
	import * as Card from '$lib/components/ui/card';
	import { BarChart3, Lightbulb, CheckCircle, AlertTriangle } from '@lucide/svelte';
	import type { RecommendationResult } from '$lib/types/recommendations';

	interface Props {
		recommendationResult: RecommendationResult | null;
	}

	const { recommendationResult }: Props = $props();
</script>

<div class="space-y-6">
	{#if recommendationResult?.marketContext?.headline}
		<Card.Root>
			<Card.Header>
				<Card.Title class="flex items-center gap-2">
					<BarChart3 class="w-5 h-5" />
					{recommendationResult.marketContext.headline}
				</Card.Title>
			</Card.Header>
			{#if recommendationResult.marketContext.summary}
				<Card.Content>
					<p class="text-sm leading-relaxed">{recommendationResult.marketContext.summary}</p>
				</Card.Content>
			{/if}
		</Card.Root>
	{/if}

	{#if recommendationResult?.insights}
		<Card.Root>
			<Card.Header>
				<Card.Title class="flex items-center gap-2">
					<Lightbulb class="w-5 h-5" />
					Recommendation Summary
				</Card.Title>
			</Card.Header>
			<Card.Content class="space-y-3">
				{#if recommendationResult.insights.summary}
					<p class="text-sm leading-relaxed">{recommendationResult.insights.summary}</p>
				{/if}
				{#if (recommendationResult.insights.keyFindings?.length ?? 0) > 0}
					<ul class="space-y-2">
						{#each recommendationResult.insights.keyFindings as finding}
							<li class="flex items-start gap-2 text-sm">
								<CheckCircle class="w-4 h-4 text-primary mt-0.5 flex-shrink-0" />
								{finding}
							</li>
						{/each}
					</ul>
				{/if}
			</Card.Content>
		</Card.Root>
	{/if}

	{#if recommendationResult?.marketContext}
		{@const mc = recommendationResult.marketContext}
		<div class="grid grid-cols-1 lg:grid-cols-3 gap-6">
			{#if (mc.insights?.length ?? 0) > 0}
				<Card.Root>
					<Card.Header>
						<Card.Title class="flex items-center gap-2">
							<BarChart3 class="w-5 h-5" />
							Market Insights
						</Card.Title>
					</Card.Header>
					<Card.Content>
						<ul class="space-y-2">
							{#each mc.insights as insight}
								<li class="flex items-start gap-2 text-sm">
									<BarChart3 class="w-4 h-4 text-primary mt-0.5 flex-shrink-0" />
									{insight}
								</li>
							{/each}
						</ul>
					</Card.Content>
				</Card.Root>
			{/if}

			{#if (mc.buyingTips?.length ?? 0) > 0}
				<Card.Root>
					<Card.Header>
						<Card.Title class="flex items-center gap-2">
							<CheckCircle class="w-5 h-5 text-green-500" />
							Buying Tips
						</Card.Title>
					</Card.Header>
					<Card.Content>
						<ul class="space-y-2">
							{#each mc.buyingTips as tip}
								<li class="flex items-start gap-2 text-sm">
									<CheckCircle class="w-4 h-4 text-green-500 mt-0.5 flex-shrink-0" />
									{tip}
								</li>
							{/each}
						</ul>
					</Card.Content>
				</Card.Root>
			{/if}

			{#if (mc.redFlags?.length ?? 0) > 0}
				<Card.Root>
					<Card.Header>
						<Card.Title class="flex items-center gap-2">
							<AlertTriangle class="w-5 h-5 text-orange-500" />
							Red Flags
						</Card.Title>
					</Card.Header>
					<Card.Content>
						<ul class="space-y-2">
							{#each mc.redFlags as flag}
								<li class="flex items-start gap-2 text-sm">
									<AlertTriangle class="w-4 h-4 text-orange-500 mt-0.5 flex-shrink-0" />
									{flag}
								</li>
							{/each}
						</ul>
					</Card.Content>
				</Card.Root>
			{/if}
		</div>

		{#if mc.status === 'InsufficientData'}
			<Card.Root class="border-dashed">
				<Card.Content class="p-8 text-center">
					<Lightbulb class="w-10 h-10 text-muted-foreground mx-auto mb-3" />
					<p class="text-sm text-muted-foreground">
						Not enough active listings match these filters to produce a market analysis. Try broadening your price, length, or location filters.
					</p>
				</Card.Content>
			</Card.Root>
		{:else if mc.status === 'StatsOnlyNarrativeUnavailable'}
			<div class="text-xs text-muted-foreground italic">
				AI narrative unavailable — showing statistics only.
			</div>
		{/if}

		{#if (mc.sources?.length ?? 0) > 0}
			<div class="text-xs text-muted-foreground">
				Based on:
				{#each mc.sources as source, i}
					<span>
						{#if source.url}
							<a class="underline hover:text-primary" href={source.url} target="_blank" rel="noopener noreferrer">{source.tool}</a>
						{:else}
							{source.tool}
						{/if}{i < mc.sources.length - 1 ? ', ' : ''}
					</span>
				{/each}
			</div>
		{/if}
	{:else}
		<Card.Root class="border-dashed">
			<Card.Content class="p-12 text-center">
				<Lightbulb class="w-16 h-16 text-muted-foreground mx-auto mb-4" />
				<h3 class="text-xl font-semibold mb-2">No Insights Available</h3>
				<p class="text-muted-foreground">
					Load recommendations to see market insights and analysis.
				</p>
			</Card.Content>
		</Card.Root>
	{/if}
</div>
