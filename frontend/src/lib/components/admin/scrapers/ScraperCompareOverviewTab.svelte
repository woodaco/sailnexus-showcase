<script lang="ts">
	import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import type { ScraperConfiguration, ScraperStatistics } from '$lib/stores/scraperStore.svelte';

	type ComparisonDataItem = {
		scraper: ScraperConfiguration;
		stats: ScraperStatistics | undefined;
		metrics: {
			successRate: number;
			reliability: number;
			efficiency: number;
			performanceScore: number;
			avgItemsPerRun: number;
			avgRunTime: number;
			errorRate: number;
			totalItems: number;
			totalRuns: number;
			uptime: number;
			lastActiveDate: Date | null;
		};
	};

	let {
		comparisonData,
		getStatusVariant
	}: {
		comparisonData: ComparisonDataItem[];
		getStatusVariant: (status: string) => 'default' | 'secondary' | 'destructive' | 'outline';
	} = $props();

	const topPerformer = $derived(
		comparisonData.length === 0
			? null
			: comparisonData.reduce(
					(best, current) =>
						current.metrics.performanceScore > best.metrics.performanceScore ? current : best,
					comparisonData[0]
				)
	);

	const mostEfficient = $derived(
		comparisonData.length === 0
			? null
			: comparisonData.reduce(
					(best, current) => (current.metrics.efficiency > best.metrics.efficiency ? current : best),
					comparisonData[0]
				)
	);

	const mostReliable = $derived(
		comparisonData.length === 0
			? null
			: comparisonData.reduce(
					(best, current) =>
						current.metrics.reliability > best.metrics.reliability ? current : best,
					comparisonData[0]
				)
	);

	const totalItems = $derived(
		comparisonData.reduce((sum, d) => sum + d.metrics.totalItems, 0)
	);
</script>

<div class="space-y-6">
	<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
		<!-- Top Performer -->
		<Card>
			<CardHeader class="pb-2">
				<CardTitle class="text-sm">Top Performer</CardTitle>
			</CardHeader>
			<CardContent>
				{#if topPerformer}
					<div class="space-y-2">
						<h4 class="font-medium truncate">{topPerformer.scraper.name}</h4>
						<div class="text-2xl font-bold text-green-600">
							{topPerformer.metrics.performanceScore}
						</div>
						<p class="text-xs text-muted-foreground">Performance Score</p>
					</div>
				{/if}
			</CardContent>
		</Card>

		<!-- Most Efficient -->
		<Card>
			<CardHeader class="pb-2">
				<CardTitle class="text-sm">Most Efficient</CardTitle>
			</CardHeader>
			<CardContent>
				{#if mostEfficient}
					<div class="space-y-2">
						<h4 class="font-medium truncate">{mostEfficient.scraper.name}</h4>
						<div class="text-2xl font-bold text-blue-600">{mostEfficient.metrics.efficiency}</div>
						<p class="text-xs text-muted-foreground">Items/Min</p>
					</div>
				{/if}
			</CardContent>
		</Card>

		<!-- Most Reliable -->
		<Card>
			<CardHeader class="pb-2">
				<CardTitle class="text-sm">Most Reliable</CardTitle>
			</CardHeader>
			<CardContent>
				{#if mostReliable}
					<div class="space-y-2">
						<h4 class="font-medium truncate">{mostReliable.scraper.name}</h4>
						<div class="text-2xl font-bold text-purple-600">{mostReliable.metrics.reliability}%</div>
						<p class="text-xs text-muted-foreground">Reliability</p>
					</div>
				{/if}
			</CardContent>
		</Card>

		<!-- Total Items -->
		<Card>
			<CardHeader class="pb-2">
				<CardTitle class="text-sm">Total Items</CardTitle>
			</CardHeader>
			<CardContent>
				<div class="space-y-2">
					<div class="text-2xl font-bold">{totalItems.toLocaleString()}</div>
					<p class="text-xs text-muted-foreground">All Selected Scrapers</p>
				</div>
			</CardContent>
		</Card>
	</div>

	<!-- Detailed Comparison Table -->
	<Card>
		<CardHeader>
			<CardTitle>Detailed Comparison</CardTitle>
			<CardDescription>All metrics at a glance</CardDescription>
		</CardHeader>
		<CardContent>
			<div class="overflow-x-auto">
				<table class="w-full text-sm">
					<thead>
						<tr class="border-b">
							<th class="text-left p-2">Scraper</th>
							<th class="text-center p-2">Status</th>
							<th class="text-center p-2">Performance</th>
							<th class="text-center p-2">Success Rate</th>
							<th class="text-center p-2">Efficiency</th>
							<th class="text-center p-2">Reliability</th>
							<th class="text-center p-2">Total Items</th>
							<th class="text-center p-2">Last Active</th>
						</tr>
					</thead>
					<tbody>
						{#each comparisonData as { scraper, metrics }}
							<tr class="border-b hover:bg-gray-50">
								<td class="p-2">
									<div>
										<div class="font-medium">{scraper.name}</div>
										<div class="text-xs text-muted-foreground">{scraper.dataType}</div>
									</div>
								</td>
								<td class="text-center p-2">
									<Badge variant={getStatusVariant(scraper.status || '')} class="text-xs">
										{scraper.status}
									</Badge>
								</td>
								<td class="text-center p-2 font-mono">{metrics.performanceScore}</td>
								<td class="text-center p-2 font-mono">{metrics.successRate}%</td>
								<td class="text-center p-2 font-mono">{metrics.efficiency}</td>
								<td class="text-center p-2 font-mono">{metrics.reliability}%</td>
								<td class="text-center p-2 font-mono">{metrics.totalItems.toLocaleString()}</td>
								<td class="text-center p-2">
									{metrics.lastActiveDate ? metrics.lastActiveDate.toLocaleDateString() : 'Never'}
								</td>
							</tr>
						{/each}
					</tbody>
				</table>
			</div>
		</CardContent>
	</Card>
</div>
