<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Separator } from '$lib/components/ui/separator';
	import { Progress } from '$lib/components/ui/progress';
	import { Globe, Zap, BarChart3, CheckCircle, XCircle, Clock } from '@lucide/svelte';
	import type { ScraperConfiguration, ScraperRun } from '$lib/stores/scraperStore.svelte';

	type RealtimeData = {
		cpuUsage: number;
		memoryUsage: number;
		requestsPerMinute: number;
		activeConnections: number;
		lastResponseTime: number;
	};

	let {
		scraper,
		runs,
		realtimeData,
		formatDuration
	}: {
		scraper: ScraperConfiguration | null;
		runs: ScraperRun[];
		realtimeData: RealtimeData;
		formatDuration: (
			duration: { totalSeconds?: number; totalMinutes?: number } | number | string | null | undefined
		) => string;
	} = $props();
</script>

<div class="space-y-6" data-testid="scraper-overview-tab-inner">
	<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
		<!-- Scraper Information -->
		<Card>
			<CardHeader>
				<CardTitle class="flex items-center space-x-2">
					<Globe class="h-5 w-5" />
					<span>Scraper Information</span>
				</CardTitle>
			</CardHeader>
			<CardContent class="space-y-4">
				<div class="grid grid-cols-2 gap-4">
					<div>
						<span class="text-sm font-medium text-muted-foreground">Type</span>
						<p class="text-sm">{scraper?.dataType || 'Crawl4AI'}</p>
					</div>
					<div>
						<span class="text-sm font-medium text-muted-foreground">Active</span>
						<p class="text-sm">{scraper?.isActive ? 'Yes' : 'No'}</p>
					</div>
					<div>
						<span class="text-sm font-medium text-muted-foreground">Last Run</span>
						<p class="text-sm">
							{runs?.length && runs[0]?.startTime
								? new Date(runs[0].startTime).toLocaleString()
								: scraper?.lastRun
									? new Date(scraper.lastRun).toLocaleString()
									: 'Never'}
						</p>
					</div>
					<div>
						<span class="text-sm font-medium text-muted-foreground">Next Run</span>
						<p class="text-sm">
							{scraper?.nextRun ? new Date(scraper.nextRun).toLocaleString() : 'Not scheduled'}
						</p>
					</div>
				</div>

				<Separator />

				<div>
					<span class="text-sm font-medium text-muted-foreground">Target URL</span>
					<p class="text-sm break-all">{scraper?.targetUrl}</p>
				</div>

				{#if scraper?.scheduleCron}
					<div>
						<span class="text-sm font-medium text-muted-foreground">Cron Schedule</span>
						<p class="text-sm font-mono bg-muted px-2 py-1 rounded">{scraper.scheduleCron}</p>
					</div>
				{/if}

				<div>
					<span class="text-sm font-medium text-muted-foreground">Interval</span>
					<p class="text-sm">{scraper?.intervalMinutes} minutes</p>
				</div>
			</CardContent>
		</Card>

		<!-- Real-time Metrics -->
		<Card>
			<CardHeader>
				<CardTitle class="flex items-center space-x-2">
					<Zap class="h-5 w-5" />
					<span>Live Metrics</span>
				</CardTitle>
			</CardHeader>
			<CardContent class="space-y-4">
				<div class="space-y-3">
					<div>
						<div class="flex justify-between text-sm">
							<span>CPU Usage</span>
							<span>{Math.round(realtimeData.cpuUsage)}%</span>
						</div>
						<Progress value={realtimeData.cpuUsage} class="h-2" />
					</div>

					<div>
						<div class="flex justify-between text-sm">
							<span>Memory Usage</span>
							<span>{Math.round(realtimeData.memoryUsage)}%</span>
						</div>
						<Progress value={realtimeData.memoryUsage} class="h-2" />
					</div>
				</div>

				<Separator />

				<div class="grid grid-cols-2 gap-4 text-sm">
					<div>
						<span class="text-muted-foreground">Active Connections</span>
						<p class="font-medium">{realtimeData.activeConnections}</p>
					</div>
					<div>
						<span class="text-muted-foreground">Avg Response</span>
						<p class="font-medium">{realtimeData.lastResponseTime}ms</p>
					</div>
				</div>
			</CardContent>
		</Card>
	</div>

	<!-- Recent Runs -->
	{#if runs?.length}
		<Card>
			<CardHeader>
				<CardTitle class="flex items-center space-x-2">
					<BarChart3 class="h-5 w-5" />
					<span>Recent Activity</span>
				</CardTitle>
			</CardHeader>
			<CardContent>
				<div class="space-y-4">
					{#each runs.slice(0, 5) as run}
						<div class="flex items-center justify-between p-3 border rounded-lg">
							<div class="flex items-center space-x-3">
								{#if run.status === 'Completed'}
									<CheckCircle class="h-5 w-5 text-green-500" />
								{:else if run.status === 'Failed'}
									<XCircle class="h-5 w-5 text-red-500" />
								{:else}
									<Clock class="h-5 w-5 text-blue-500" />
								{/if}
								<div>
									<p class="text-sm font-medium">
										{new Date(run.startTime).toLocaleString()}
									</p>
									<p class="text-xs text-muted-foreground">
										{run.itemsProcessed} items processed
									</p>
								</div>
							</div>
							<div class="text-right">
								<Badge variant={run.status === 'Completed' ? 'default' : 'destructive'}>
									{run.status}
								</Badge>
								{#if run.duration}
									<p class="text-xs text-muted-foreground mt-1">
										{formatDuration(run.duration)}
									</p>
								{/if}
							</div>
						</div>
					{/each}
				</div>
			</CardContent>
		</Card>
	{/if}
</div>
