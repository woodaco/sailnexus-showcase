<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Layers, ChevronRight, TrendingUp, DollarSign } from '@lucide/svelte';
	import type { SemanticClusterDto } from '$lib/types/semanticIntelligence';

	interface Props {
		clusters: SemanticClusterDto[];
		selectedCluster?: SemanticClusterDto | null;
		loading?: boolean;
		onSelectCluster?: (cluster: SemanticClusterDto) => void;
	}

	let { clusters, selectedCluster = null, loading = false, onSelectCluster }: Props = $props();

	const formatPrice = (value: number | undefined) => {
		if (!value) return 'N/A';
		return new Intl.NumberFormat('en-US', {
			style: 'currency',
			currency: 'USD',
			maximumFractionDigits: 0
		}).format(value);
	};

	const getCoherenceColor = (score: number) => {
		if (score >= 0.8) return 'text-green-600';
		if (score >= 0.6) return 'text-yellow-600';
		return 'text-red-600';
	};
</script>

{#if loading}
	<Card>
		<CardHeader>
			<CardTitle class="flex items-center gap-2">
				<Layers class="h-5 w-5" />
				Semantic Clusters
			</CardTitle>
		</CardHeader>
		<CardContent>
			<div class="flex items-center justify-center h-48">
				<div class="animate-spin rounded-full h-8 w-8 border-b-2 border-primary"></div>
			</div>
		</CardContent>
	</Card>
{:else if clusters.length > 0}
	<Card>
		<CardHeader>
			<CardTitle class="flex items-center justify-between">
				<div class="flex items-center gap-2">
					<Layers class="h-5 w-5 text-purple-600" />
					Semantic Clusters
				</div>
				<Badge variant="secondary">{clusters.length} clusters</Badge>
			</CardTitle>
		</CardHeader>
		<CardContent class="space-y-3">
			{#each clusters as cluster}
				<button type="button"
					class="w-full p-4 rounded-lg border transition-all text-left hover:border-primary/50 hover:bg-muted/50 {selectedCluster?.id === cluster.id ? 'border-primary bg-primary/5' : 'border-border'}"
					onclick={() => onSelectCluster?.(cluster)}
				>
					<div class="flex items-start justify-between">
						<div class="flex-1">
							<div class="flex items-center gap-2 mb-1">
								<h4 class="font-medium">{cluster.label}</h4>
								{#if cluster.marketCategory}
									<Badge variant="outline" class="text-xs">{cluster.marketCategory}</Badge>
								{/if}
							</div>
							{#if cluster.description}
								<p class="text-sm text-muted-foreground line-clamp-2">{cluster.description}</p>
							{/if}
							<div class="flex flex-wrap gap-1 mt-2">
								{#each cluster.keyThemes.slice(0, 3) as theme}
									<Badge variant="secondary" class="text-xs">{theme}</Badge>
								{/each}
								{#if cluster.keyThemes.length > 3}
									<Badge variant="secondary" class="text-xs">+{cluster.keyThemes.length - 3}</Badge>
								{/if}
							</div>
						</div>
						<div class="flex items-center gap-4 ml-4">
							<div class="text-right">
								<div class="flex items-center gap-1 text-sm text-muted-foreground">
									<TrendingUp class="h-3 w-3" />
									<span class={getCoherenceColor(cluster.coherenceScore ?? 0)}>
										{((cluster.coherenceScore ?? 0) * 100).toFixed(0)}%
									</span>
								</div>
								<span class="text-xs text-muted-foreground">Coherence</span>
							</div>
							<div class="text-right">
								<div class="text-sm font-medium">{cluster.size}</div>
								<span class="text-xs text-muted-foreground">Items</span>
							</div>
							{#if cluster.averagePriceFrom || cluster.averagePriceTo}
								<div class="text-right">
									<div class="flex items-center gap-1 text-sm">
										<DollarSign class="h-3 w-3 text-green-600" />
										<span class="font-medium">
											{formatPrice(cluster.averagePriceFrom)} - {formatPrice(cluster.averagePriceTo)}
										</span>
									</div>
									<span class="text-xs text-muted-foreground">Price Range</span>
								</div>
							{/if}
							<ChevronRight class="h-5 w-5 text-muted-foreground" />
						</div>
					</div>
				</button>
			{/each}
		</CardContent>
	</Card>
{:else}
	<Card>
		<CardHeader>
			<CardTitle class="flex items-center gap-2">
				<Layers class="h-5 w-5" />
				Semantic Clusters
			</CardTitle>
		</CardHeader>
		<CardContent>
			<p class="text-center text-muted-foreground py-8">
				No clusters available
			</p>
		</CardContent>
	</Card>
{/if}
