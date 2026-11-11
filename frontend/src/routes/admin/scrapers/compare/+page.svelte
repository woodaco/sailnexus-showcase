<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { colorToTailwindText } from '$lib/utils/scoring/colors';
	import { onMount } from 'svelte';
	import { AdminPage, AdminLoading, AdminError } from '$lib/components/admin/shell';
	import { goto } from '$app/navigation';
	import { scraperStore, type ScraperConfiguration, type ScraperStatistics } from '$lib/stores/scraperStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import type { DurationDto } from '$lib/types/scraper';
	
	// Shadcn components
	import { Button } from '$lib/components/ui/button';
	import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as Select from '$lib/components/ui/select';
	import { Tabs, TabsContent, TabsList, TabsTrigger } from '$lib/components/ui/tabs';
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import { Progress } from '$lib/components/ui/progress';
	import { Checkbox } from '$lib/components/ui/checkbox';
	
	// Icons
	import { ArrowLeft, BarChart3, Activity, Clock, XCircle, AlertTriangle, Eye, Download } from '@lucide/svelte';
	
	// Custom components
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
	import ScraperCompareOverviewTab from '$lib/components/admin/scrapers/ScraperCompareOverviewTab.svelte';

	// Type definitions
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

	// Helper function to extract numeric run time from various formats
	function getRunTimeMinutes(stats: ScraperStatistics | undefined): number {
		if (!stats) return 0;

		// Prefer averageRunTimeSeconds (direct number in seconds)
		if (typeof stats.averageRunTimeSeconds === 'number') {
			return stats.averageRunTimeSeconds / 60;
		}

		// Handle averageRunTime which can be number or DurationDto
		const runTime = stats.averageRunTime;
		if (runTime === undefined || runTime === null) return 0;

		if (typeof runTime === 'number') {
			return runTime; // Already in minutes
		}

		// DurationDto - try to get total minutes
		const dto = runTime as DurationDto;
		if (typeof dto.totalMinutes === 'number') return dto.totalMinutes;
		if (typeof dto.totalSeconds === 'number') return dto.totalSeconds / 60;

		// Calculate from components
		const hours = dto.hours ?? 0;
		const minutes = dto.minutes ?? 0;
		const seconds = dto.seconds ?? 0;
		return (hours * 60) + minutes + (seconds / 60);
	}

	let user = $derived(authStore.user);
	let scrapers = $derived(scraperStore.scrapers);
	let safeScrapers = $derived.by(() => {
		const data = scrapers;
		return Array.isArray(data) ? data : [];
	});
	let loading = $derived(scraperStore.loading);
	let error = $derived(scraperStore.error);
	
	let selectedScrapers = $state<Set<number>>(new Set());
	let comparisonPeriod = $state('7');
	let activeTab = $state('performance');
	let statistics = $state<Record<number, ScraperStatistics>>({});
	let isLoadingStats = $state(false);

	// Comparison data
	let comparisonData = $derived.by((): ComparisonDataItem[] => {
		const safe = safeScrapers;
		const selected = safe.filter((s: ScraperConfiguration) => selectedScrapers.has(s.id));
		return selected.map(scraper => {
			const stats = statistics[scraper.id];
			return {
				scraper,
				stats,
				metrics: calculateMetrics(scraper, stats)
			};
		});
	});

	onMount(async () => {
		// Wait for authStore hydration — E2E tests land here before the store
		// finishes loading the user from storage.
		const maxWait = 50;
		for (let i = 0; i < maxWait; i++) {
			if (authStore.isReady) break;
			await new Promise(r => setTimeout(r, 100));
		}

		if (!user?.roles?.includes('Admin') && !user?.roles?.includes('SuperAdmin')) {
			goto('/admin/scrapers');
			return;
		}

		await scraperStore.loadScrapers();
	});

	function calculateMetrics(scraper: ScraperConfiguration, stats?: ScraperStatistics) {
		const successRate = scraper.successfulRuns + scraper.failedRuns > 0
			? (scraper.successfulRuns / (scraper.successfulRuns + scraper.failedRuns)) * 100
			: 0;

		const avgItemsPerRun = stats?.totalRuns && stats.totalRuns > 0 ? (stats.totalItemsScraped / stats.totalRuns) : 0;
		const avgRunTime = getRunTimeMinutes(stats);
		const errorRate = stats?.totalRuns && stats.totalRuns > 0 ? ((stats.failedRuns / stats.totalRuns) * 100) : 0;
		const reliability = 100 - errorRate;

		// Calculate efficiency score (items per minute)
		const efficiency = avgRunTime > 0 ? (avgItemsPerRun / avgRunTime) : 0;

		// Overall performance score
		const performanceScore = (successRate * 0.4) + (reliability * 0.3) + (Math.min(efficiency / 10, 10) * 3);

		return {
			successRate: Math.round(successRate),
			reliability: Math.round(reliability),
			efficiency: Math.round(efficiency),
			performanceScore: Math.round(performanceScore),
			avgItemsPerRun,
			avgRunTime,
			errorRate,
			totalItems: scraper.totalItemsScraped,
			totalRuns: scraper.successfulRuns + scraper.failedRuns,
			uptime: calculateUptime(scraper),
			lastActiveDate: scraper.lastRun ? new Date(scraper.lastRun) : null
		};
	}

	function calculateUptime(scraper: ScraperConfiguration): number {
		if (!scraper.lastRun) return 0;

		const now = new Date();
		const lastRunDate = new Date(scraper.lastRun);
		const daysSinceLastRun = Math.floor((now.getTime() - lastRunDate.getTime()) / (1000 * 60 * 60 * 24));

		// Simple uptime calculation based on success rate and recency
		const recencyScore = Math.max(0, 100 - (daysSinceLastRun * 10));
		const successRate = scraper.successfulRuns + scraper.failedRuns > 0
			? (scraper.successfulRuns / (scraper.successfulRuns + scraper.failedRuns)) * 100
			: 0;

		return Math.round((recencyScore + successRate) / 2);
	}

	function toggleScraperSelection(scraperId: number) {
		const newSelected = new Set(selectedScrapers);
		if (newSelected.has(scraperId)) {
			newSelected.delete(scraperId);
		} else {
			newSelected.add(scraperId);
		}
		selectedScrapers = newSelected;
	}

	async function loadStatistics() {
		if (selectedScrapers.size === 0) return;
		
		isLoadingStats = true;
		try {
			const days = parseInt(comparisonPeriod);
			for (const scraperId of selectedScrapers) {
				const stats = await scraperStore.loadScraperStatistics(scraperId, days);
				if (stats) {
					statistics[scraperId] = stats;
				}
			}
		} catch (err) {
			logger.error('Failed to load statistics:', err);
		} finally {
			isLoadingStats = false;
		}
	}

	function getComparisonRank(value: number, allValues: number[], higher_is_better = true): number {
		if (allValues.length === 0) return 0;

		const sorted = [...allValues].sort((a, b) => higher_is_better ? b - a : a - b);
		const rank = sorted.indexOf(value) + 1;
		return rank;
	}

	// Rank-to-color mapping for the comparison table.  Uses the shared
	// scoring/colors util so this stays in lock-step with the Model Lab
	// bar charts and batch heatmap.
	function getMetricColor(rank: number, total: number): string {
		if (total <= 0) return colorToTailwindText('yellow');
		const percentage = rank / total;
		if (percentage <= 0.33) return colorToTailwindText('green');
		if (percentage <= 0.66) return colorToTailwindText('yellow');
		return colorToTailwindText('red');
	}

	function getStatusIcon(status: string) {
		switch (status.toLowerCase()) {
			case 'running': return Activity;
			case 'idle': return Clock;
			case 'error': return XCircle;
			default: return Clock;
		}
	}

	function getStatusVariant(status: string): 'default' | 'secondary' | 'destructive' | 'outline' {
		switch (status.toLowerCase()) {
			case 'running': return 'default';
			case 'idle': return 'secondary';
			case 'error': return 'destructive';
			default: return 'outline';
		}
	}

	function exportComparison() {
		const exportData = {
			comparisonDate: new Date().toISOString(),
			period: `${comparisonPeriod} days`,
			scrapers: comparisonData.map(({ scraper, metrics }: ComparisonDataItem) => ({
				id: scraper.id,
				name: scraper.name,
				type: scraper.dataType,
				status: scraper.status,
				metrics
			}))
		};
		
		const blob = new Blob([JSON.stringify(exportData, null, 2)], { type: 'application/json' });
		const url = URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = `scraper-comparison-${new Date().toISOString().split('T')[0]}.json`;
		document.body.appendChild(a);
		a.click();
		document.body.removeChild(a);
		URL.revokeObjectURL(url);
	}

	// Auto-load statistics when selection changes
	$effect(() => {
		if (selectedScrapers.size > 0) {
			loadStatistics();
		}
	});
</script>

<svelte:head>
	<title>Scraper Comparison — SailNexus</title>
</svelte:head>

{#if loading}
	<AdminLoading label="Loading scrapers…" />
{:else if error}
	<AdminError message={error} />
{:else}
<AdminPage
	title="Scraper comparison"
	description="Compare performance metrics across scrapers"
	breadcrumbs={[{ label: 'Scrapers', href: '/admin/scrapers' }, { label: 'Compare' }]}
>
	{#snippet actions()}
		<Select.Root value={comparisonPeriod} onValueChange={(value: string) => comparisonPeriod = value} type="single">
			<Select.Trigger class="w-28">
				<span>{comparisonPeriod} days</span>
			</Select.Trigger>
			<Select.Content>
				<Select.Item value="1">1 day</Select.Item>
				<Select.Item value="7">7 days</Select.Item>
				<Select.Item value="30">30 days</Select.Item>
				<Select.Item value="90">90 days</Select.Item>
			</Select.Content>
		</Select.Root>
		{#if selectedScrapers.size > 0}
			<Button variant="outline" size="sm" onclick={exportComparison}>
				<Download class="h-4 w-4 sm:mr-2" />
				<span class="hidden sm:inline">Export</span>
			</Button>
		{/if}
	{/snippet}

	<div class="space-y-6">

		<!-- Scraper Selection -->
		<Card>
			<CardHeader>
				<CardTitle>Select Scrapers to Compare</CardTitle>
				<CardDescription>Choose up to 10 scrapers for detailed comparison</CardDescription>
			</CardHeader>
			<CardContent>
				<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
					{#each safeScrapers as scraper (scraper.id)}
						<div class="flex items-center space-x-3 p-3 border rounded-lg hover:bg-gray-50">
							<Checkbox
								checked={selectedScrapers.has(scraper.id)}
								onCheckedChange={() => toggleScraperSelection(scraper.id)}
								disabled={!selectedScrapers.has(scraper.id) && selectedScrapers.size >= 10}
							/>

							<div class="flex-1 min-w-0">
								<div class="flex items-center space-x-2">
									<h4 class="font-medium truncate">{scraper.name}</h4>
									<Badge variant={getStatusVariant(scraper.status || '')}>
										{@const StatusIcon = getStatusIcon(scraper.status || '')}
										<StatusIcon class="h-3 w-3 mr-1" />
										{scraper.status}
									</Badge>
								</div>
								<p class="text-sm text-muted-foreground">{scraper.dataType}</p>
							</div>
						</div>
					{/each}
				</div>
				
				{#if selectedScrapers.size === 0}
					<div class="text-center py-8 text-muted-foreground">
						<BarChart3 class="h-12 w-12 mx-auto mb-4 opacity-50" />
						<p>Select scrapers above to start comparing</p>
					</div>
				{/if}
			</CardContent>
		</Card>

		<!-- Comparison Results -->
		{#if selectedScrapers.size > 0}
			<Tabs bind:value={activeTab} class="space-y-4">
				<TabsList class="grid w-full grid-cols-4">
					<TabsTrigger value="performance">Performance</TabsTrigger>
					<TabsTrigger value="efficiency">Efficiency</TabsTrigger>
					<TabsTrigger value="reliability">Reliability</TabsTrigger>
					<TabsTrigger value="overview">Overview</TabsTrigger>
				</TabsList>

				<!-- Performance Tab -->
				<TabsContent value="performance" class="space-y-6">
					{#if isLoadingStats}
						<div class="flex items-center justify-center h-32">
							<LoadingSpinner size="lg" />
							<span class="ml-2">Loading performance data...</span>
						</div>
					{:else}
						<Card>
							<CardHeader>
								<CardTitle>Performance Metrics</CardTitle>
								<CardDescription>Success rates and performance scores</CardDescription>
							</CardHeader>
							<CardContent>
								<div class="space-y-4">
									{#each comparisonData as { scraper, metrics }}
										{@const performanceRank = getComparisonRank(metrics.performanceScore, comparisonData.map((d: ComparisonDataItem) => d.metrics.performanceScore))}
										{@const successRank = getComparisonRank(metrics.successRate, comparisonData.map((d: ComparisonDataItem) => d.metrics.successRate))}
										
										<div class="flex items-center justify-between p-4 border rounded-lg">
											<div class="flex items-center space-x-4">
												<div>
													<h4 class="font-medium">{scraper.name}</h4>
													<p class="text-sm text-muted-foreground">{scraper.dataType}</p>
												</div>
											</div>

											<div class="grid grid-cols-3 gap-8 text-center">
												<div>
													<div class="text-2xl font-bold {getMetricColor(performanceRank, comparisonData.length)}">
														{metrics.performanceScore}
													</div>
													<div class="text-xs text-muted-foreground">Performance Score</div>
													<div class="text-xs text-muted-foreground">#{performanceRank}</div>
												</div>
												<div>
													<div class="text-2xl font-bold {getMetricColor(successRank, comparisonData.length)}">
														{metrics.successRate}%
													</div>
													<div class="text-xs text-muted-foreground">Success Rate</div>
													<div class="text-xs text-muted-foreground">#{successRank}</div>
												</div>
												<div class="flex flex-col items-center space-y-1">
													<Progress value={metrics.performanceScore} class="w-16 h-2" />
													<div class="text-xs text-muted-foreground">Overall</div>
												</div>
											</div>

											<Button variant="ghost" size="sm" onclick={() => goto(`/admin/scrapers/${scraper.id}`)}>
												<Eye class="h-4 w-4" />
											</Button>
										</div>
									{/each}
								</div>
							</CardContent>
						</Card>
					{/if}
				</TabsContent>

				<!-- Efficiency Tab -->
				<TabsContent value="efficiency" class="space-y-6">
					{#if isLoadingStats}
						<div class="flex items-center justify-center h-32">
							<LoadingSpinner size="lg" />
							<span class="ml-2">Loading efficiency data...</span>
						</div>
					{:else}
						<Card>
							<CardHeader>
								<CardTitle>Efficiency Metrics</CardTitle>
								<CardDescription>Items processed and runtime efficiency</CardDescription>
							</CardHeader>
							<CardContent>
								<div class="space-y-4">
									{#each comparisonData as { scraper, metrics }}
										{@const efficiencyRank = getComparisonRank(metrics.efficiency, comparisonData.map((d: ComparisonDataItem) => d.metrics.efficiency))}
										{@const itemsRank = getComparisonRank(metrics.avgItemsPerRun, comparisonData.map((d: ComparisonDataItem) => d.metrics.avgItemsPerRun))}

										<div class="flex items-center justify-between p-4 border rounded-lg">
											<div class="flex items-center space-x-4">
												<div>
													<h4 class="font-medium">{scraper.name}</h4>
													<p class="text-sm text-muted-foreground">{scraper.dataType}</p>
												</div>
											</div>

											<div class="grid grid-cols-4 gap-6 text-center">
												<div>
													<div class="text-lg font-bold {getMetricColor(efficiencyRank, comparisonData.length)}">
														{metrics.efficiency}
													</div>
													<div class="text-xs text-muted-foreground">Items/Min</div>
													<div class="text-xs text-muted-foreground">#{efficiencyRank}</div>
												</div>
												<div>
													<div class="text-lg font-bold {getMetricColor(itemsRank, comparisonData.length)}">
														{metrics.avgItemsPerRun.toFixed(1)}
													</div>
													<div class="text-xs text-muted-foreground">Avg Items/Run</div>
													<div class="text-xs text-muted-foreground">#{itemsRank}</div>
												</div>
												<div>
													<div class="text-lg font-bold">
														{metrics.avgRunTime.toFixed(1)}m
													</div>
													<div class="text-xs text-muted-foreground">Avg Runtime</div>
												</div>
												<div>
													<div class="text-lg font-bold">
														{metrics.totalItems.toLocaleString()}
													</div>
													<div class="text-xs text-muted-foreground">Total Items</div>
												</div>
											</div>

											<Button variant="ghost" size="sm" onclick={() => goto(`/admin/scrapers/${scraper.id}`)}>
												<Eye class="h-4 w-4" />
											</Button>
										</div>
									{/each}
								</div>
							</CardContent>
						</Card>
					{/if}
				</TabsContent>

				<!-- Reliability Tab -->
				<TabsContent value="reliability" class="space-y-6">
					{#if isLoadingStats}
						<div class="flex items-center justify-center h-32">
							<LoadingSpinner size="lg" />
							<span class="ml-2">Loading reliability data...</span>
						</div>
					{:else}
						<Card>
							<CardHeader>
								<CardTitle>Reliability Metrics</CardTitle>
								<CardDescription>Error rates and uptime statistics</CardDescription>
							</CardHeader>
							<CardContent>
								<div class="space-y-4">
									{#each comparisonData as { scraper, metrics }}
										{@const reliabilityRank = getComparisonRank(metrics.reliability, comparisonData.map((d: ComparisonDataItem) => d.metrics.reliability))}
										{@const uptimeRank = getComparisonRank(metrics.uptime, comparisonData.map((d: ComparisonDataItem) => d.metrics.uptime))}

										<div class="flex items-center justify-between p-4 border rounded-lg">
											<div class="flex items-center space-x-4">
												<div>
													<h4 class="font-medium">{scraper.name}</h4>
													<p class="text-sm text-muted-foreground">{scraper.dataType}</p>
												</div>
											</div>

											<div class="grid grid-cols-4 gap-6 text-center">
												<div>
													<div class="text-lg font-bold {getMetricColor(reliabilityRank, comparisonData.length)}">
														{metrics.reliability}%
													</div>
													<div class="text-xs text-muted-foreground">Reliability</div>
													<div class="text-xs text-muted-foreground">#{reliabilityRank}</div>
												</div>
												<div>
													<div class="text-lg font-bold {getMetricColor(uptimeRank, comparisonData.length)}">
														{metrics.uptime}%
													</div>
													<div class="text-xs text-muted-foreground">Uptime</div>
													<div class="text-xs text-muted-foreground">#{uptimeRank}</div>
												</div>
												<div>
													<div class="text-lg font-bold text-red-600">
														{metrics.errorRate.toFixed(1)}%
													</div>
													<div class="text-xs text-muted-foreground">Error Rate</div>
												</div>
												<div>
													<div class="text-lg font-bold">
														{metrics.totalRuns}
													</div>
													<div class="text-xs text-muted-foreground">Total Runs</div>
												</div>
											</div>

											<Button variant="ghost" size="sm" onclick={() => goto(`/admin/scrapers/${scraper.id}`)}>
												<Eye class="h-4 w-4" />
											</Button>
										</div>
									{/each}
								</div>
							</CardContent>
						</Card>
					{/if}
				</TabsContent>

				<!-- Overview Tab -->
				<TabsContent value="overview" class="space-y-6">
					<ScraperCompareOverviewTab {comparisonData} {getStatusVariant} />
				</TabsContent>
			</Tabs>
		{/if}
	</div>
</AdminPage>
{/if}