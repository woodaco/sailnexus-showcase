<script lang="ts">
	import { onMount } from 'svelte';
	import { formatPrice } from '$lib/utils/boat';
	import * as Card from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Button } from '$lib/components/ui/button';
	import * as Collapsible from '$lib/components/ui/collapsible';
	import { semanticStore } from '$lib/stores/semanticStore.svelte';
	import type { SemanticClusterDto } from '$lib/types/semanticIntelligence';
	import {
		Layers,
		ChevronDown,
		ChevronRight,
		DollarSign,
		BarChart3,
		Ship,
		TrendingUp,
		RefreshCw,
		Loader2
	} from '@lucide/svelte';

	interface Props {
		clusters?: SemanticClusterDto[];
		loading?: boolean;
		onRefresh?: () => void;
		maxDisplay?: number;
	}

	let { clusters = [], loading = false, onRefresh, maxDisplay = 10 }: Props = $props();

	let expandedClusterId = $state<number | null>(null);
	let showAll = $state(false);

	// Displayed clusters based on showAll toggle
	let displayedClusters = $derived(
		showAll ? clusters : clusters.slice(0, maxDisplay)
	);

	// Calculate aggregate statistics
	let stats = $derived.by(() => {
		if (clusters.length === 0) return null;

		const totalItems = clusters.reduce((sum, c) => sum + c.size, 0);
		const avgCoherence = clusters.reduce((sum, c) => sum + (c.coherenceScore ?? 0), 0) / clusters.length;
		const avgSize = totalItems / clusters.length;

		// Find price ranges across all clusters
		const allPricesFrom = clusters.filter(c => c.averagePriceFrom).map(c => c.averagePriceFrom!);
		const allPricesTo = clusters.filter(c => c.averagePriceTo).map(c => c.averagePriceTo!);
		const minPrice = allPricesFrom.length > 0 ? Math.min(...allPricesFrom) : 0;
		const maxPrice = allPricesTo.length > 0 ? Math.max(...allPricesTo) : 0;

		return {
			clusterCount: clusters.length,
			totalItems,
			avgCoherence,
			avgSize,
			minPrice,
			maxPrice
		};
	});

	function toggleCluster(id: number) {
		expandedClusterId = expandedClusterId === id ? null : id;
	}

	function getCoherenceColor(score: number): string {
		if (score >= 0.8) return 'text-green-600 bg-green-100';
		if (score >= 0.6) return 'text-amber-600 bg-amber-100';
		return 'text-red-600 bg-red-100';
	}

	function getCoherenceLabel(score: number): string {
		if (score >= 0.8) return 'Excellent';
		if (score >= 0.6) return 'Good';
		if (score >= 0.4) return 'Fair';
		return 'Poor';
	}
</script>

<Card.Root>
	<Card.Header class="pb-3">
		<div class="flex items-center justify-between">
			<Card.Title class="text-lg flex items-center gap-2">
				<Layers class="w-5 h-5 text-purple-600" />
				Cluster Explorer
				{#if clusters.length > 0}
					<Badge variant="secondary">{clusters.length} clusters</Badge>
				{/if}
			</Card.Title>
			{#if onRefresh}
				<Button variant="ghost" size="sm" onclick={onRefresh} disabled={loading}>
					{#if loading}
						<Loader2 class="w-4 h-4 animate-spin" />
					{:else}
						<RefreshCw class="w-4 h-4" />
					{/if}
				</Button>
			{/if}
		</div>
	</Card.Header>
	<Card.Content>
		{#if loading && clusters.length === 0}
			<div class="flex items-center justify-center py-12">
				<Loader2 class="w-8 h-8 animate-spin text-purple-600" />
			</div>
		{:else if clusters.length === 0}
			<div class="text-center py-8 text-muted-foreground">
				<Layers class="w-12 h-12 mx-auto mb-3 opacity-50" />
				<p class="font-medium">No clusters yet</p>
				<p class="text-sm mt-1">Run semantic analysis to generate clusters</p>
			</div>
		{:else}
			<!-- Quality Metrics Summary -->
			{#if stats}
				<div class="grid grid-cols-2 md:grid-cols-4 gap-3 mb-4">
					<div class="p-3 rounded-lg bg-purple-50 border border-purple-200">
						<div class="flex items-center gap-2 text-purple-700">
							<Layers class="w-4 h-4" />
							<span class="text-xs font-medium">Clusters</span>
						</div>
						<div class="text-xl font-bold text-purple-900">{stats!.clusterCount}</div>
					</div>

					<div class="p-3 rounded-lg bg-blue-50 border border-blue-200">
						<div class="flex items-center gap-2 text-blue-700">
							<Ship class="w-4 h-4" />
							<span class="text-xs font-medium">Total Items</span>
						</div>
						<div class="text-xl font-bold text-blue-900">{stats!.totalItems}</div>
					</div>

					<div class="p-3 rounded-lg bg-green-50 border border-green-200">
						<div class="flex items-center gap-2 text-green-700">
							<BarChart3 class="w-4 h-4" />
							<span class="text-xs font-medium">Avg Coherence</span>
						</div>
						<div class="text-xl font-bold text-green-900">{(stats!.avgCoherence * 100).toFixed(0)}%</div>
					</div>

					<div class="p-3 rounded-lg bg-amber-50 border border-amber-200">
						<div class="flex items-center gap-2 text-amber-700">
							<DollarSign class="w-4 h-4" />
							<span class="text-xs font-medium">Price Range</span>
						</div>
						<div class="text-sm font-bold text-amber-900">
							{formatPrice(stats!.minPrice)} - {formatPrice(stats!.maxPrice)}
						</div>
					</div>
				</div>
			{/if}

			<!-- Cluster List -->
			<div class="space-y-2">
				{#each displayedClusters as cluster}
					<div class="border rounded-lg overflow-hidden">
						<!-- Cluster Header -->
						<button type="button"
							class="w-full p-3 flex items-center justify-between hover:bg-muted/50 transition-colors text-left"
							onclick={() => toggleCluster(cluster.id)}
						>
							<div class="flex items-center gap-3 min-w-0 flex-1">
								{#if expandedClusterId === cluster.id}
									<ChevronDown class="w-4 h-4 text-muted-foreground flex-shrink-0" />
								{:else}
									<ChevronRight class="w-4 h-4 text-muted-foreground flex-shrink-0" />
								{/if}

								<div class="min-w-0 flex-1">
									<div class="flex items-center gap-2 flex-wrap">
										<span class="font-medium truncate">{cluster.label}</span>
										{#if cluster.marketCategory}
											<Badge variant="outline" class="text-xs">{cluster.marketCategory}</Badge>
										{/if}
									</div>
									{#if cluster.keyThemes && cluster.keyThemes.length > 0}
										<div class="flex gap-1 mt-1 flex-wrap">
											{#each cluster.keyThemes.slice(0, 3) as theme}
												<Badge variant="secondary" class="text-xs">{theme}</Badge>
											{/each}
											{#if cluster.keyThemes.length > 3}
												<Badge variant="secondary" class="text-xs">+{cluster.keyThemes.length - 3}</Badge>
											{/if}
										</div>
									{/if}
								</div>
							</div>

							<div class="flex items-center gap-4 flex-shrink-0 ml-4">
								<!-- Coherence Score -->
								<div class="text-center">
									<div class="flex items-center gap-1">
										<TrendingUp class="w-3 h-3" />
										<span class="text-sm font-medium {getCoherenceColor(cluster.coherenceScore ?? 0).split(' ')[0]}">
											{((cluster.coherenceScore ?? 0) * 100).toFixed(0)}%
										</span>
									</div>
									<span class="text-xs text-muted-foreground">Coherence</span>
								</div>

								<!-- Size -->
								<div class="text-center">
									<div class="text-sm font-medium">{cluster.size}</div>
									<span class="text-xs text-muted-foreground">Items</span>
								</div>

								<!-- Price Range -->
								{#if cluster.averagePriceFrom || cluster.averagePriceTo}
									<div class="text-right hidden md:block">
										<div class="flex items-center gap-1 text-sm">
											<DollarSign class="w-3 h-3 text-green-600" />
											<span class="font-medium">
												{formatPrice(cluster.averagePriceFrom)} - {formatPrice(cluster.averagePriceTo)}
											</span>
										</div>
										<span class="text-xs text-muted-foreground">Price Range</span>
									</div>
								{/if}
							</div>
						</button>

						<!-- Expanded Details -->
						{#if expandedClusterId === cluster.id}
							<div class="px-4 pb-4 pt-2 border-t bg-muted/30">
								<!-- Description -->
								{#if cluster.description}
									<p class="text-sm text-muted-foreground mb-3">{cluster.description}</p>
								{/if}

								<!-- Quality Details -->
								<div class="grid grid-cols-2 md:grid-cols-4 gap-3 mb-3">
									<div class="p-2 rounded bg-background border">
										<div class="text-xs text-muted-foreground">Coherence Score</div>
										<div class="font-medium">{((cluster.coherenceScore ?? 0) * 100).toFixed(1)}%</div>
										<Badge variant="outline" class="text-xs mt-1 {getCoherenceColor(cluster.coherenceScore ?? 0)}">
											{getCoherenceLabel(cluster.coherenceScore ?? 0)}
										</Badge>
									</div>

									<div class="p-2 rounded bg-background border">
										<div class="text-xs text-muted-foreground">Cluster Size</div>
										<div class="font-medium">{cluster.size} boats</div>
									</div>

									{#if cluster.averagePriceFrom && cluster.averagePriceTo}
										<div class="p-2 rounded bg-background border">
											<div class="text-xs text-muted-foreground">Avg Price From</div>
											<div class="font-medium">{formatPrice(cluster.averagePriceFrom)}</div>
										</div>

										<div class="p-2 rounded bg-background border">
											<div class="text-xs text-muted-foreground">Avg Price To</div>
											<div class="font-medium">{formatPrice(cluster.averagePriceTo)}</div>
										</div>
									{/if}
								</div>

								<!-- Key Themes -->
								{#if cluster.keyThemes && cluster.keyThemes.length > 0}
									<div class="mb-3">
										<div class="text-xs font-medium text-muted-foreground mb-2">Key Themes</div>
										<div class="flex gap-1 flex-wrap">
											{#each cluster.keyThemes as theme}
												<Badge variant="secondary">{theme}</Badge>
											{/each}
										</div>
									</div>
								{/if}

								<!-- Market Category -->
								{#if cluster.marketCategory}
									<div>
										<div class="text-xs font-medium text-muted-foreground mb-1">Market Category</div>
										<Badge>{cluster.marketCategory}</Badge>
									</div>
								{/if}
							</div>
						{/if}
					</div>
				{/each}
			</div>

			<!-- Show More/Less -->
			{#if clusters.length > maxDisplay}
				<div class="mt-4 text-center">
					<Button
						variant="outline"
						size="sm"
						onclick={() => showAll = !showAll}
					>
						{#if showAll}
							Show Less
						{:else}
							Show All {clusters.length} Clusters
						{/if}
					</Button>
				</div>
			{/if}
		{/if}
	</Card.Content>
</Card.Root>
