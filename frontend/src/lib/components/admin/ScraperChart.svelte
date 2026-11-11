<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount, onDestroy } from 'svelte';
	import { getDatasetColor, getChartThemeColors, setupThemeWatcher } from '$lib/utils/chartColors';
	import type { ScraperRun } from '$lib/stores/scraperStore.svelte';
	import type { Chart as ChartJS } from 'chart.js';

	let {
		runs = [],
		title = 'Performance Chart',
		height = '300px',
		type = 'line'
	} = $props<{
		runs: ScraperRun[];
		title?: string;
		height?: string;
		type?: 'line' | 'bar' | 'area';
	}>();

	let canvasElement: HTMLCanvasElement | undefined = $state();
	let chartInstance: ChartJS | null = null;
	let ChartClass: typeof ChartJS | null = null;
	let isDark = $state(false);
	let cleanupThemeWatch: (() => void) | undefined;

	onMount(async () => {
		const result = setupThemeWatcher((dark) => {
			isDark = dark;
			if (chartInstance && ChartClass) {
				chartInstance.destroy();
				createChart(ChartClass);
			}
		});
		isDark = result.isDark;
		cleanupThemeWatch = result.cleanup;

		// Dynamically import Chart.js to avoid SSR issues
		try {
			const { Chart, registerables } = await import('chart.js');
			Chart.register(...registerables);
			ChartClass = Chart;

			if (canvasElement) {
				createChart(Chart);
			}
		} catch (error) {
			logger.warn('Chart.js not available, displaying fallback');
		}
	});

	onDestroy(() => {
		cleanupThemeWatch?.();
		if (chartInstance) {
			chartInstance.destroy();
		}
	});

	function createChart(Chart: typeof ChartJS) {
		if (!canvasElement) return;
		const ctx = canvasElement.getContext('2d');
		if (!ctx) return;

		if (chartInstance) {
			chartInstance.destroy();
		}

		const chartData = prepareChartData();
		const theme = getChartThemeColors(isDark);

		chartInstance = new Chart(ctx, {
			type: type === 'area' ? 'line' : type,
			data: chartData,
			options: {
				responsive: true,
				maintainAspectRatio: false,
				plugins: {
					title: {
						display: false
					},
					legend: {
						display: true,
						position: 'top',
						labels: {
							color: theme.legendText,
						}
					},
					tooltip: {
						backgroundColor: theme.tooltipBg,
						titleColor: theme.tooltipText,
						bodyColor: theme.tooltipText,
						borderColor: theme.tooltipBorder,
						borderWidth: 1,
					}
				},
				scales: {
					x: {
						type: 'time',
						time: {
							parser: 'YYYY-MM-DDTHH:mm:ss',
							displayFormats: {
								hour: 'MMM DD HH:mm',
								day: 'MMM DD'
							}
						},
						title: {
							display: true,
							text: 'Time',
							color: theme.textSecondary,
						},
						ticks: {
							color: theme.textSecondary,
						},
						grid: {
							color: theme.grid,
						}
					},
					y: {
						beginAtZero: true,
						title: {
							display: true,
							text: 'Items',
							color: theme.textSecondary,
						},
						ticks: {
							color: theme.textSecondary,
						},
						grid: {
							color: theme.grid,
						}
					}
				},
				elements: {
					line: {
						fill: type === 'area'
					}
				}
			}
		});
	}

	function prepareChartData() {
		const sortedRuns = [...runs]
			.filter((run) => run.status === 'Completed')
			.sort((a, b) => new Date(a.startTime).getTime() - new Date(b.startTime).getTime())
			.slice(-20); // Last 20 runs

		const labels = sortedRuns.map((run) => run.startTime);

		const blueColor = getDatasetColor(isDark, 0);     // Sky blue - Items Found
		const emeraldColor = getDatasetColor(isDark, 1);   // Emerald - Items Processed
		const greenColor = getDatasetColor(isDark, 8);     // Green - Items Added
		const redColor = getDatasetColor(isDark, 4);       // Red - Errors

		return {
			labels,
			datasets: [
				{
					label: 'Items Found',
					data: sortedRuns.map((run) => run.itemsFound),
					borderColor: blueColor.border,
					backgroundColor: type === 'area' ? blueColor.bgSubtle : blueColor.border,
					tension: 0.1
				},
				{
					label: 'Items Processed',
					data: sortedRuns.map((run) => run.itemsProcessed),
					borderColor: emeraldColor.border,
					backgroundColor: type === 'area' ? emeraldColor.bgSubtle : emeraldColor.border,
					tension: 0.1
				},
				{
					label: 'Items Added',
					data: sortedRuns.map((run) => run.itemsAdded),
					borderColor: greenColor.border,
					backgroundColor: type === 'area' ? greenColor.bgSubtle : greenColor.border,
					tension: 0.1
				},
				{
					label: 'Errors',
					data: sortedRuns.map((run) => run.itemsErrored),
					borderColor: redColor.border,
					backgroundColor: type === 'area' ? redColor.bgSubtle : redColor.border,
					tension: 0.1
				}
			]
		};
	}

	// Reactive update when runs change
	$effect(() => {
		if (chartInstance && runs) {
			const newData = prepareChartData();
			chartInstance.data = newData;
			chartInstance.update();
		}
	});

	// Fallback data for when Chart.js is not available
	let fallbackData = $derived.by(() => {
		if (runs.length === 0) return [];

		return runs
			.filter((run: ScraperRun) => run.status === 'Completed')
			.slice(-10)
			.map((run: ScraperRun) => ({
				date: new Date(run.startTime).toLocaleDateString(),
				time: new Date(run.startTime).toLocaleTimeString(),
				itemsFound: run.itemsFound,
				itemsProcessed: run.itemsProcessed,
				itemsAdded: run.itemsAdded,
				itemsErrored: run.itemsErrored,
				duration: run.duration ? `${Math.round(typeof run.duration === 'object' ? (run.duration.totalMinutes || 0) : (typeof run.duration === 'number' ? run.duration / 60000 : 0))}m` : 'N/A'
			}));
	});
</script>

<div class="w-full">
	<div class="flex items-center justify-between mb-4">
		<h3 class="text-lg font-semibold text-foreground">{title}</h3>
		<div class="text-sm text-muted-foreground">
			{runs.length} total runs
		</div>
	</div>

	<div class="relative" style="height: {height};">
		<canvas
			bind:this={canvasElement}
			class="w-full h-full"
		></canvas>

		<!-- Fallback table when Chart.js is not available -->
		{#if !canvasElement}
			<div class="border rounded-lg bg-background w-full h-full overflow-auto">
				{#if fallbackData.length === 0}
					<div class="flex items-center justify-center h-full text-muted-foreground">
						<div class="text-center">
							<div class="text-4xl mb-2">📊</div>
							<p>No completed runs to display</p>
						</div>
					</div>
				{:else}
					<div class="h-full overflow-auto">
						<table class="w-full text-sm">
							<thead class="sticky top-0 bg-background border-b">
								<tr>
									<th class="text-left p-2 text-foreground">Date</th>
									<th class="text-left p-2 text-foreground">Time</th>
									<th class="text-right p-2 text-foreground">Found</th>
									<th class="text-right p-2 text-foreground">Processed</th>
									<th class="text-right p-2 text-foreground">Added</th>
									<th class="text-right p-2 text-foreground">Errors</th>
									<th class="text-right p-2 text-foreground">Duration</th>
								</tr>
							</thead>
							<tbody>
								{#each fallbackData as row}
									<tr class="border-b hover:bg-muted/50">
										<td class="p-2 text-foreground">{row.date}</td>
										<td class="p-2 text-foreground">{row.time}</td>
										<td class="p-2 text-right text-foreground">{row.itemsFound.toLocaleString()}</td>
										<td class="p-2 text-right text-foreground">{row.itemsProcessed.toLocaleString()}</td>
										<td class="p-2 text-right text-green-600 dark:text-green-400">{row.itemsAdded.toLocaleString()}</td>
										<td class="p-2 text-right text-red-600 dark:text-red-400">{row.itemsErrored.toLocaleString()}</td>
										<td class="p-2 text-right text-foreground">{row.duration}</td>
									</tr>
								{/each}
							</tbody>
						</table>
					</div>
				{/if}
			</div>
		{/if}
	</div>
</div>
