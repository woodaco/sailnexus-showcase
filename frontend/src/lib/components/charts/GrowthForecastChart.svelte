<script lang="ts">
	import {
		Chart,
		LineController,
		CategoryScale,
		LinearScale,
		PointElement,
		LineElement,
		Title,
		Tooltip,
		Legend,
		Filler
	} from 'chart.js';
	import type { ScriptableContext } from 'chart.js';
	import { onMount, onDestroy } from 'svelte';
	import { animations } from '../../utils/animations';
	import { getChartThemeColors, getDatasetColor, setupThemeWatcher } from '$lib/utils/chartColors';
	import type { MonthlyForecastPoint } from '$lib/stores/analytics/types';

	interface Props {
		data?: MonthlyForecastPoint[];
		title?: string;
		height?: number;
	}

	let { data = [], title = 'Growth Forecast', height = 400 }: Props = $props();

	let canvas = $state<HTMLCanvasElement>();
	let chart: Chart;
	let containerElement: HTMLElement;
	let isDark = $state(false);
	let cleanupThemeWatch: (() => void) | undefined;
	let viewportWidth = $state(typeof window !== 'undefined' ? window.innerWidth : 1024);
	let isMobile = $derived(viewportWidth < 640);

	Chart.register(
		LineController,
		CategoryScale,
		LinearScale,
		PointElement,
		LineElement,
		Title,
		Tooltip,
		Legend,
		Filler
	);

	const chartData = $derived.by(() => {
		if (!data || data.length === 0) return { historical: [] as (number | null)[], projected: [] as (number | null)[], upper: [] as (number | null)[], lower: [] as (number | null)[], labels: [] as string[] };

		const labels = data.map((p) => p.month);
		const historical = data.map((p) => (p.isHistorical ? p.projectedValue : null));
		const projected = data.map((p) => (!p.isHistorical ? p.projectedValue : null));
		const upper = data.map((p) => (!p.isHistorical ? p.upperBound : null));
		const lower = data.map((p) => (!p.isHistorical ? p.lowerBound : null));

		// Bridge: last historical point connects to first projected point
		const lastHistIdx = data.findLastIndex((p) => p.isHistorical);
		if (lastHistIdx >= 0 && lastHistIdx < data.length - 1) {
			projected[lastHistIdx] = data[lastHistIdx].projectedValue;
		}

		return { historical, projected, upper, lower, labels };
	});

	function createChart() {
		const cd = chartData;
		if (!canvas || cd.labels.length === 0) return;

		if (chart) {
			chart.destroy();
		}

		const ctx = canvas.getContext('2d');
		if (!ctx) return;

		const colors = getChartThemeColors(isDark);
		const historicalColor = getDatasetColor(isDark, 0); // Sky blue
		const projectedColor = getDatasetColor(isDark, 5); // Violet

		chart = new Chart(ctx, {
			type: 'line',
			data: {
				labels: cd.labels,
				datasets: [
					{
						label: 'Historical',
						data: cd.historical,
						borderColor: historicalColor.border,
						backgroundColor: historicalColor.bgSubtle,
						borderWidth: 3,
						fill: false,
						tension: 0.3,
						pointBackgroundColor: historicalColor.border,
						pointBorderColor: colors.pointBorder,
						pointBorderWidth: 2,
						pointRadius: 4,
						pointHoverRadius: 7,
						spanGaps: false
					},
					{
						label: 'Projected',
						data: cd.projected,
						borderColor: projectedColor.border,
						backgroundColor: projectedColor.bgSubtle,
						borderWidth: 3,
						borderDash: [8, 4],
						fill: false,
						tension: 0.3,
						pointBackgroundColor: projectedColor.border,
						pointBorderColor: colors.pointBorder,
						pointBorderWidth: 2,
						pointRadius: 4,
						pointHoverRadius: 7,
						spanGaps: false
					},
					{
						label: 'Upper Bound',
						data: cd.upper,
						borderColor: isDark ? 'rgba(167, 139, 250, 0.4)' : 'rgba(139, 92, 246, 0.3)',
						backgroundColor: isDark ? 'rgba(167, 139, 250, 0.12)' : 'rgba(139, 92, 246, 0.08)',
						borderWidth: 1,
						borderDash: [4, 4],
						fill: '+1',
						tension: 0.3,
						pointRadius: 0,
						pointHoverRadius: 4,
						spanGaps: false
					},
					{
						label: 'Lower Bound',
						data: cd.lower,
						borderColor: isDark ? 'rgba(167, 139, 250, 0.4)' : 'rgba(139, 92, 246, 0.3)',
						backgroundColor: 'transparent',
						borderWidth: 1,
						borderDash: [4, 4],
						fill: false,
						tension: 0.3,
						pointRadius: 0,
						pointHoverRadius: 4,
						spanGaps: false
					}
				]
			},
			options: {
				responsive: true,
				maintainAspectRatio: false,
				plugins: {
					title: {
						display: true,
						text: title,
						font: { size: 18, weight: 'bold', family: 'Inter' },
						color: colors.text
					},
					legend: {
						position: isMobile ? 'bottom' : 'top',
						labels: {
							font: { family: 'Inter', size: 12 },
							color: colors.legendText,
							usePointStyle: true,
							pointStyle: 'circle',
							padding: isMobile ? 10 : 20,
							filter: (item) => item.text !== 'Upper Bound' && item.text !== 'Lower Bound'
						}
					},
					tooltip: {
						backgroundColor: colors.tooltipBg,
						titleColor: colors.tooltipText,
						bodyColor: colors.tooltipText,
						borderColor: projectedColor.border,
						borderWidth: 1,
						cornerRadius: 8,
						callbacks: {
							label: (context) => {
								const value = context.parsed.y;
								if (value === null) return '';
								const formatted = new Intl.NumberFormat('en-US', {
									style: 'currency',
									currency: 'USD',
									minimumFractionDigits: 0,
									maximumFractionDigits: 0
								}).format(value);
								return `${context.dataset.label}: ${formatted}`;
							}
						}
					}
				},
				scales: {
					x: {
						grid: { color: colors.grid },
						ticks: { font: { family: 'Inter', size: 11 }, color: colors.textMuted }
					},
					y: {
						beginAtZero: false,
						grid: { color: colors.grid },
						ticks: {
							callback: function (tickValue: number | string) {
								return new Intl.NumberFormat('en-US', {
									style: 'currency',
									currency: 'USD',
									minimumFractionDigits: 0,
									notation: 'compact'
								}).format(Number(tickValue));
							},
							font: { family: 'Inter', size: 11 },
							color: colors.textMuted
						}
					}
				},
				animation: {
					duration: 1500,
					easing: 'easeOutQuart'
				}
			}
		});
	}

	function handleResize() {
		const w = window.innerWidth;
		const wasMobile = isMobile;
		viewportWidth = w;
		if (chart && wasMobile !== (w < 640)) {
			createChart();
		}
	}

	onMount(() => {
		if (containerElement) {
			animations.scrollReveal(containerElement, { animation: 'slideUp' });
		}

		const result = setupThemeWatcher((dark) => {
			isDark = dark;
			if (chart) {
				createChart();
			}
		});
		isDark = result.isDark;
		cleanupThemeWatch = result.cleanup;
		viewportWidth = window.innerWidth;
		window.addEventListener('resize', handleResize, { passive: true });

		if (chartData.labels.length > 0) {
			setTimeout(createChart, 100);
		}
	});

	onDestroy(() => {
		if (chart) {
			chart.destroy();
		}
		cleanupThemeWatch?.();
		if (typeof window !== 'undefined') {
			window.removeEventListener('resize', handleResize);
		}
	});

	$effect(() => {
		if (chart && data) {
			createChart();
		}
	});
</script>

<div
	bind:this={containerElement}
	class="bg-card rounded-xl shadow-lg p-6 transform-gpu border border-border"
	style="opacity: 0;"
>
	<div class="flex items-center justify-between mb-6">
		<div>
			<h3 class="text-lg font-semibold text-foreground">{title}</h3>
			<p class="text-sm text-muted-foreground">
				Historical data and projected market values with confidence intervals
			</p>
		</div>
	</div>

	<div class="relative" style="height: {height}px;">
		{#if chartData.labels.length > 0}
			<canvas bind:this={canvas}></canvas>
		{:else}
			<div
				class="flex items-center justify-center h-full bg-muted rounded-lg"
			>
				<div class="text-center text-muted-foreground">
					<div class="text-lg font-medium">No forecast data available</div>
					<div class="text-sm mt-1">Growth projections will appear once enough historical data exists</div>
				</div>
			</div>
		{/if}
	</div>

	{#if chartData.labels.length > 0}
		{@const cd = chartData}
		{@const historicalPoints = data.filter((p) => p.isHistorical)}
		{@const projectedPoints = data.filter((p) => !p.isHistorical)}
		<div class="grid grid-cols-3 gap-4 mt-6 pt-6 border-t border-border">
			<div class="text-center">
				<div class="text-2xl font-bold text-sky-600 dark:text-sky-400">
					{historicalPoints.length}
				</div>
				<div class="text-sm text-muted-foreground">Historical Months</div>
			</div>
			<div class="text-center">
				<div class="text-2xl font-bold text-purple-600 dark:text-purple-400">
					{projectedPoints.length}
				</div>
				<div class="text-sm text-muted-foreground">Projected Months</div>
			</div>
			<div class="text-center">
				<div class="text-2xl font-bold text-green-600 dark:text-green-400">
					{#if projectedPoints.length > 0}
						${Math.round(projectedPoints[projectedPoints.length - 1].projectedValue / 1000)}K
					{:else}
						--
					{/if}
				</div>
				<div class="text-sm text-muted-foreground">End Projection</div>
			</div>
		</div>
	{/if}
</div>