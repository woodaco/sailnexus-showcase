<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { PieChart, TrendingUp, TrendingDown, Minus, AlertTriangle, CheckCircle2 } from '@lucide/svelte';
	import type { MarketSegmentDto } from '$lib/types/semanticIntelligence';

	interface Props {
		segment: MarketSegmentDto;
		compact?: boolean;
	}

	let { segment, compact = false }: Props = $props();

	const formatPrice = (value: number | undefined) => {
		if (!value) return 'N/A';
		return new Intl.NumberFormat('en-US', {
			style: 'currency',
			currency: 'USD',
			maximumFractionDigits: 0
		}).format(value);
	};

	const formatPercent = (value: number | undefined) => {
		if (value === undefined) return 'N/A';
		const sign = value >= 0 ? '+' : '';
		return `${sign}${value.toFixed(1)}%`;
	};

	const getGrowthColor = (rate: number | undefined) => {
		if (rate === undefined) return 'text-gray-500';
		if (rate > 0) return 'text-green-600';
		if (rate < 0) return 'text-red-600';
		return 'text-gray-500';
	};

	const getDemandBadgeVariant = (level: string | undefined): 'default' | 'secondary' | 'destructive' | 'outline' => {
		switch (level?.toLowerCase()) {
			case 'high':
				return 'default';
			case 'medium':
			case 'moderate':
				return 'secondary';
			case 'low':
				return 'outline';
			default:
				return 'secondary';
		}
	};

	const getCompetitiveBadgeVariant = (intensity: string | undefined): 'default' | 'secondary' | 'destructive' | 'outline' => {
		switch (intensity?.toLowerCase()) {
			case 'high':
				return 'destructive';
			case 'medium':
			case 'moderate':
				return 'secondary';
			case 'low':
				return 'default';
			default:
				return 'secondary';
		}
	};
</script>

<Card class="hover:shadow-lg hover:-translate-y-1 hover:scale-[1.01] active:translate-y-0 active:scale-[0.98] transition-all duration-300 {compact ? 'h-full' : ''}">
	<CardHeader class={compact ? 'pb-2' : ''}>
		<CardTitle class="flex items-center justify-between">
			<div class="group flex items-center gap-2">
				<PieChart class="h-5 w-5 text-blue-600 group-hover:scale-110 transition-transform duration-300" />
				<span class={compact ? 'text-base' : 'text-lg'}>{segment.segmentName}</span>
			</div>
			<div class="flex items-center gap-2">
				{#if segment.demandLevel}
					<Badge variant={getDemandBadgeVariant(segment.demandLevel)}>
						{segment.demandLevel} Demand
					</Badge>
				{/if}
			</div>
		</CardTitle>
	</CardHeader>
	<CardContent class="space-y-4">
		{#if segment.description && !compact}
			<p class="text-sm text-muted-foreground">{segment.description}</p>
		{/if}

		<!-- Key Metrics -->
		<div class="grid grid-cols-2 gap-4">
			<div class="p-3 bg-muted rounded-lg">
				<p class="text-xs text-muted-foreground">Market Size</p>
				<p class="text-lg font-bold">{(segment.marketSize ?? 0).toLocaleString()}</p>
				<p class="text-xs text-muted-foreground">
					{(segment.marketSharePercentage ?? 0).toFixed(1)}% share
				</p>
			</div>
			<div class="p-3 bg-muted rounded-lg">
				<p class="text-xs text-muted-foreground">Avg Price</p>
				<p class="text-lg font-bold">{formatPrice(segment.averagePrice)}</p>
				{#if segment.priceRangeMin && segment.priceRangeMax}
					<p class="text-xs text-muted-foreground">
						{formatPrice(segment.priceRangeMin)} - {formatPrice(segment.priceRangeMax)}
					</p>
				{/if}
			</div>
		</div>

		<!-- Growth & Competition -->
		<div class="flex items-center justify-between p-3 bg-muted/50 rounded-lg">
			<div class="flex items-center gap-2">
				{#if segment.growthRate !== undefined}
					{#if segment.growthRate > 0}
						<TrendingUp class="h-4 w-4 text-green-600" />
					{:else if segment.growthRate < 0}
						<TrendingDown class="h-4 w-4 text-red-600" />
					{:else}
						<Minus class="h-4 w-4 text-gray-500" />
					{/if}
				{/if}
				<span class="text-sm {getGrowthColor(segment.growthRate)}">
					{formatPercent(segment.growthRate)} Growth
				</span>
			</div>
			{#if segment.competitiveIntensity}
				<Badge variant={getCompetitiveBadgeVariant(segment.competitiveIntensity)}>
					{segment.competitiveIntensity} Competition
				</Badge>
			{/if}
		</div>

		{#if !compact}
			<!-- Key Characteristics -->
			{#if segment.keyCharacteristics && segment.keyCharacteristics.length > 0}
				<div class="space-y-2">
					<p class="text-sm font-medium">Key Characteristics</p>
					<div class="flex flex-wrap gap-1">
						{#each segment.keyCharacteristics.slice(0, 5) as char}
							<Badge variant="outline" class="text-xs">{char}</Badge>
						{/each}
					</div>
				</div>
			{/if}

			<!-- Opportunities -->
			{#if segment.opportunities && segment.opportunities.length > 0}
				<div class="space-y-2">
					<p class="text-sm font-medium flex items-center gap-2 text-green-600">
						<CheckCircle2 class="h-4 w-4" />
						Opportunities
					</p>
					<ul class="space-y-1">
						{#each segment.opportunities.slice(0, 3) as opp}
							<li class="text-sm text-muted-foreground flex items-start gap-2">
								<span class="text-green-600">+</span>
								{opp}
							</li>
						{/each}
					</ul>
				</div>
			{/if}

			<!-- Risks -->
			{#if segment.risks && segment.risks.length > 0}
				<div class="space-y-2">
					<p class="text-sm font-medium flex items-center gap-2 text-red-600">
						<AlertTriangle class="h-4 w-4" />
						Risks
					</p>
					<ul class="space-y-1">
						{#each segment.risks.slice(0, 3) as risk}
							<li class="text-sm text-muted-foreground flex items-start gap-2">
								<span class="text-red-600">-</span>
								{risk}
							</li>
						{/each}
					</ul>
				</div>
			{/if}
		{/if}
	</CardContent>
</Card>
