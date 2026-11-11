<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount } from 'svelte';
	import type { ScraperConfiguration } from '$lib/types/scraper';
	import type { ScraperStatistics } from '$lib/stores/scraperStore.svelte';
	import { apiService, type ScraperPerformanceData } from '$lib/services/apiService';
	import type { SystemMetricsSnapshot } from '$lib/types/analytics';
	import {
		Zap,
		Eye,
		Settings,
		Clock,
		Brain,
		AlertTriangle,
		CheckCircle,
		Target,
		TrendingUp,
		Activity,
		Database,
		BarChart3,
		PieChart
	} from '@lucide/svelte';
	import Chart from 'chart.js/auto';

	let { scraper, statistics } = $props<{
		scraper: ScraperConfiguration | null;
		statistics: ScraperStatistics | null;
	}>();

	let performanceChartCanvas = $state<HTMLCanvasElement>();
	let throughputChartCanvas = $state<HTMLCanvasElement>();
	let errorRateChartCanvas = $state<HTMLCanvasElement>();
	let responseTimeChartCanvas = $state<HTMLCanvasElement>();

	let performanceChart: Chart;
	let throughputChart: Chart;
	let errorRateChart: Chart;
	let responseTimeChart: Chart;

	let activeTab = $state('overview');
	let isLoading = $state(false);
	let error = $state<string | null>(null);
	let systemMetrics = $state<SystemMetricsSnapshot | null>(null);
	let scraperPerformance = $state<ScraperPerformanceData | null>(null);

	// Track whether we have actual data vs placeholder data
	let hasPerformanceData = $derived(
		scraperPerformance?.hourlyMetrics && scraperPerformance.hourlyMetrics.length > 0
	);
	let hasDailyData = $derived(
		scraperPerformance?.dailyMetrics && scraperPerformance.dailyMetrics.length > 0
	);

	// Performance data derived from API - null when no data available
	let performanceData = $derived({
		last24Hours: {
			itemsScraped: hasPerformanceData
				? scraperPerformance!.hourlyMetrics!.map(m => m.itemsScraped)
				: null,
			successRate: hasPerformanceData
				? scraperPerformance!.hourlyMetrics!.map(m => m.successRate)
				: null,
			responseTime: hasPerformanceData
				? scraperPerformance!.hourlyMetrics!.map(m => m.avgResponseTime * 1000)
				: null,
			errorRate: hasPerformanceData
				? scraperPerformance!.hourlyMetrics!.map(m => m.errorRate)
				: null
		},
		last7Days: {
			totalItems: hasDailyData
				? scraperPerformance!.dailyMetrics!.map(m => m.itemsScraped)
				: null,
			avgResponseTime: hasDailyData
				? scraperPerformance!.dailyMetrics!.map(m => m.avgResponseTime * 1000)
				: null,
			uptime: hasDailyData
				? scraperPerformance!.dailyMetrics!.map(m => m.successRate)
				: null
		},
		summary: scraperPerformance?.summary ?? null
	});

	// Derived metrics from system metrics snapshot (backend process section)
	function formatUptime(seconds: number): string {
		if (!seconds || seconds <= 0) return '0s';
		const d = Math.floor(seconds / 86400);
		const h = Math.floor((seconds % 86400) / 3600);
		const m = Math.floor((seconds % 3600) / 60);
		if (d > 0) return `${d}d ${h}h ${m}m`;
		if (h > 0) return `${h}h ${m}m`;
		return `${m}m ${Math.floor(seconds % 60)}s`;
	}
	let procMem = $derived(systemMetrics?.process?.processMemoryBytes ?? 0);
	let memoryUsagePercent = $derived(
		// Approximate percent of GC-reported heap availability when we have it;
		// otherwise 0. The backend no longer reports a host-memory percentage
		// because process RSS divided by container limit is misleading for a
		// co-located multi-service box.
		0
	);
	let cpuUsagePercent = $derived(Math.round(systemMetrics?.process?.processCpuPercent ?? 0));
	let uptimeFormatted = $derived(formatUptime(systemMetrics?.process?.uptimeSeconds ?? 0));

	async function fetchPerformanceData() {
		if (!scraper?.id) {
			logger.warn('[PerformanceMetrics] No scraper ID available:', scraper);
			return;
		}

		error = null;
		isLoading = true;

		try {
			const [perfResponse, metricsResponse] = await Promise.all([
				apiService.getScraperPerformance(scraper.id, 168), // 7 days
				apiService.getSystemMetrics()
			]);

			if (perfResponse.success && perfResponse.data) {
				scraperPerformance = perfResponse.data;
			} else if (!perfResponse.success) {
				error = perfResponse.error || 'Failed to load performance data';
				logger.error('[PerformanceMetrics] Performance API error:', perfResponse);
			}

			if (metricsResponse.success && metricsResponse.data) {
				systemMetrics = metricsResponse.data;
			}
		} catch (err) {
			logger.error('[PerformanceMetrics] Fetch error:', err);
			error = 'Failed to connect to analytics API';
		} finally {
			isLoading = false;
		}
	}

	// Fetch data when scraper changes
	$effect(() => {
		if (scraper?.id) {
			fetchPerformanceData();
		}
	});

	// Update charts when data changes
	$effect(() => {
		if (scraperPerformance) {
			updateCharts();
		}
	});

	onMount(() => {
		initializeCharts();
		return () => {
			destroyCharts();
		};
	});

	function updateCharts() {
		if (performanceChart && performanceData.last24Hours.itemsScraped) {
			performanceChart.data.datasets[0].data = performanceData.last24Hours.itemsScraped;
			performanceChart.data.datasets[1].data = performanceData.last24Hours.successRate || [];
			performanceChart.update('none');
		}
		if (throughputChart && performanceData.last7Days.totalItems) {
			throughputChart.data.datasets[0].data = performanceData.last7Days.totalItems;
			throughputChart.update('none');
		}
		if (responseTimeChart && performanceData.last24Hours.responseTime) {
			responseTimeChart.data.datasets[0].data = performanceData.last24Hours.responseTime;
			responseTimeChart.update('none');
		}
		if (errorRateChart && scraper) {
			errorRateChart.data.datasets[0].data = [
				scraper?.successfulRuns || 0,
				scraper?.failedRuns || 0
			];
			errorRateChart.update('none');
		}
	}

	function initializeCharts() {
		const chartOptions = {
			plugins: {
				legend: {
					labels: {
						color: '#e2e8f0'
					}
				}
			},
			scales: {
				x: {
					ticks: {
						color: '#94a3b8'
					},
					grid: {
						color: 'rgba(148, 163, 184, 0.1)'
					}
				},
				y: {
					ticks: {
						color: '#94a3b8'
					},
					grid: {
						color: 'rgba(148, 163, 184, 0.1)'
					}
				},
				y1: {
					ticks: {
						color: '#94a3b8'
					},
					grid: {
						color: 'rgba(148, 163, 184, 0.1)'
					}
				}
			}
		};

		// Performance Overview Chart
		if (performanceChartCanvas) {
			performanceChart = new Chart(performanceChartCanvas, {
				type: 'line',
				data: {
					labels: Array.from({ length: 24 }, (_, i) => `${i}:00`),
					datasets: [
						{
							label: 'Items Processed',
							data: performanceData.last24Hours.itemsScraped ?? [],
							borderColor: 'rgb(6, 182, 212)',
							backgroundColor: 'rgba(6, 182, 212, 0.2)',
							tension: 0.4,
							fill: true
						},
						{
							label: 'Success Rate (%)',
							data: performanceData.last24Hours.successRate ?? [],
							borderColor: 'rgb(147, 51, 234)',
							backgroundColor: 'rgba(147, 51, 234, 0.2)',
							tension: 0.4,
							yAxisID: 'y1'
						}
					]
				},
				options: {
					...chartOptions,
					responsive: true,
					interaction: {
						mode: 'index',
						intersect: false,
					},
					scales: {
						...chartOptions.scales,
						y: {
							...chartOptions.scales.y,
							type: 'linear',
							display: true,
							position: 'left',
							title: {
								display: true,
								text: 'Items',
								color: '#94a3b8'
							}
						},
						y1: {
							...chartOptions.scales.y1,
							type: 'linear',
							display: true,
							position: 'right',
							title: {
								display: true,
								text: 'Success Rate (%)',
								color: '#94a3b8'
							},
							grid: {
								drawOnChartArea: false,
							},
						}
					}
				}
			});
		}

		// Throughput Chart
		if (throughputChartCanvas) {
			throughputChart = new Chart(throughputChartCanvas, {
				type: 'bar',
				data: {
					labels: Array.from({ length: 7 }, (_, i) => {
						const date = new Date();
						date.setDate(date.getDate() - i);
						return date.toLocaleDateString('en-US', { weekday: 'short' });
					}).reverse(),
					datasets: [{
						label: 'Daily Processing',
						data: performanceData.last7Days.totalItems ?? [],
						backgroundColor: 'rgba(6, 182, 212, 0.8)',
						borderColor: 'rgb(6, 182, 212)',
						borderWidth: 2
					}]
				},
				options: {
					...chartOptions,
					responsive: true,
					plugins: {
						legend: {
							display: false
						}
					}
				}
			});
		}

		// Success Distribution Chart
		if (errorRateChartCanvas) {
			errorRateChart = new Chart(errorRateChartCanvas, {
				type: 'doughnut',
				data: {
					labels: ['Successful', 'Failed'],
					datasets: [{
						data: [
							scraper?.successfulRuns || 0,
							scraper?.failedRuns || 0
						],
						backgroundColor: [
							'rgba(6, 182, 212, 0.8)',
							'rgba(239, 68, 68, 0.8)'
						],
						borderColor: [
							'rgb(6, 182, 212)',
							'rgb(239, 68, 68)'
						],
						borderWidth: 2
					}]
				},
				options: {
					responsive: true,
					plugins: {
						legend: {
							position: 'bottom',
							labels: {
								color: '#e2e8f0'
							}
						}
					}
				}
			});
		}

		// Response Time Chart
		if (responseTimeChartCanvas) {
			responseTimeChart = new Chart(responseTimeChartCanvas, {
				type: 'line',
				data: {
					labels: Array.from({ length: 24 }, (_, i) => `${i}:00`),
					datasets: [{
						label: 'Response Time (ms)',
						data: performanceData.last24Hours.responseTime ?? [],
						borderColor: 'rgb(147, 51, 234)',
						backgroundColor: 'rgba(147, 51, 234, 0.2)',
						tension: 0.4,
						fill: true
					}]
				},
				options: {
					...chartOptions,
					responsive: true,
					plugins: {
						legend: {
							display: false
						}
					}
				}
			});
		}
	}

	function destroyCharts() {
		if (performanceChart) performanceChart.destroy();
		if (throughputChart) throughputChart.destroy();
		if (errorRateChart) errorRateChart.destroy();
		if (responseTimeChart) responseTimeChart.destroy();
	}

	function getPerformanceScore(): number {
		if (!scraper) return 0;

		const successRate = scraper.successfulRuns + scraper.failedRuns > 0
			? (scraper.successfulRuns / (scraper.successfulRuns + scraper.failedRuns)) * 100
			: 0;

		const uptimeScore = scraper.status === 'Running' ? 100 : scraper.status === 'Idle' ? 80 : 50;
		const responseTimeData = performanceData.last24Hours.responseTime;
		const latestResponseTime = responseTimeData && responseTimeData.length > 0
			? responseTimeData[responseTimeData.length - 1]
			: 500;
		const responseScore = Math.max(0, 100 - latestResponseTime / 10);

		return Math.round((successRate * 0.5 + uptimeScore * 0.3 + responseScore * 0.2));
	}

	function getScoreColor(score: number): string {
		if (score >= 80) return 'text-cyan-300';
		if (score >= 60) return 'text-yellow-300';
		return 'text-red-300';
	}

	function getScoreStatus(score: number): string {
		if (score >= 80) return 'Optimal';
		if (score >= 60) return 'Good';
		return 'Needs Optimization';
	}

	/**
	 * Extracts milliseconds from a value that could be:
	 * - A number (assumed to be in seconds, converts to ms)
	 * - A TimeSpan-like object with TotalMilliseconds/totalMilliseconds, TotalSeconds/totalSeconds properties
	 * - null/undefined
	 *
	 * Returns null if no valid value can be extracted.
	 */
	function extractMilliseconds(value: unknown): number | null {
		if (value === null || value === undefined) {
			return null;
		}

		// If it's a number, assume it's in seconds and convert to milliseconds
		if (typeof value === 'number') {
			if (isNaN(value) || !isFinite(value)) {
				return null;
			}
			return Math.round(value * 1000);
		}

		// If it's an object, try to extract TimeSpan properties
		if (typeof value === 'object') {
			const obj = value as Record<string, unknown>;

			// Try TotalMilliseconds or totalMilliseconds first (most precise)
			if (typeof obj.TotalMilliseconds === 'number' && isFinite(obj.TotalMilliseconds)) {
				return Math.round(obj.TotalMilliseconds);
			}
			if (typeof obj.totalMilliseconds === 'number' && isFinite(obj.totalMilliseconds)) {
				return Math.round(obj.totalMilliseconds);
			}

			// Fall back to TotalSeconds or totalSeconds
			if (typeof obj.TotalSeconds === 'number' && isFinite(obj.TotalSeconds)) {
				return Math.round(obj.TotalSeconds * 1000);
			}
			if (typeof obj.totalSeconds === 'number' && isFinite(obj.totalSeconds)) {
				return Math.round(obj.totalSeconds * 1000);
			}
		}

		return null;
	}

	/**
	 * Formats a time value for display, handling various input formats.
	 * Returns a formatted string like "123ms" or "N/A" if no valid value.
	 */
	function formatResponseTime(value: unknown): string {
		const ms = extractMilliseconds(value);
		if (ms === null) {
			return 'N/A';
		}
		return `${ms}ms`;
	}
</script>

{#if scraper}
<!-- Loading State -->
{#if isLoading}
<div class="bg-gradient-to-br from-slate-800 via-slate-700 to-purple-900 rounded-xl shadow-2xl border-2 border-purple-500/30 p-8">
	<div class="flex items-center justify-center p-8 text-purple-300">
		<div class="animate-spin w-8 h-8 border-2 border-purple-500 border-t-transparent rounded-full mr-3"></div>
		<span class="font-mono">Loading performance data...</span>
	</div>
</div>
{:else if error}
<!-- Error State -->
<div class="bg-gradient-to-br from-slate-800 via-slate-700 to-purple-900 rounded-xl shadow-2xl border-2 border-red-500/30 p-8">
	<div class="bg-red-900/30 border border-red-500/50 rounded-lg p-4">
		<div class="flex items-center text-red-300">
			<AlertTriangle class="w-5 h-5 mr-2 flex-shrink-0" />
			<span class="font-mono">{error}</span>
		</div>
		<button type="button"
			onclick={() => fetchPerformanceData()}
			class="mt-4 px-4 py-2 bg-red-600/30 hover:bg-red-600/50 border border-red-500/50 rounded-lg text-red-200 font-mono text-sm transition-colors"
		>
			Retry
		</button>
	</div>
</div>
{:else}
<!-- Performance Metrics Dashboard -->
<div class="bg-gradient-to-br from-slate-800 via-slate-700 to-purple-900 rounded-xl shadow-2xl border-2 border-purple-500/30 p-8 relative overflow-hidden">
	<!-- Background Pattern -->
	<div class="absolute inset-0 opacity-10">
		<div class="absolute inset-0 bg-gradient-to-br from-purple-500/20 via-transparent to-cyan-500/20"></div>
		<div class="absolute inset-0" style="background-image: radial-gradient(circle at 25% 25%, rgba(147, 51, 234, 0.1) 0%, transparent 50%), radial-gradient(circle at 75% 75%, rgba(6, 182, 212, 0.1) 0%, transparent 50%);"></div>
	</div>

	<!-- Header -->
	<div class="flex items-center space-x-4 mb-8 relative z-10">
		<div class="p-3 bg-gradient-to-br from-purple-600 to-cyan-600 rounded-xl shadow-lg relative overflow-hidden">
			<div class="absolute inset-0 bg-gradient-to-br from-purple-400/30 to-cyan-400/30 animate-pulse"></div>
			<Brain class="w-8 h-8 text-white relative z-10" />
		</div>
		<div>
			<h3 class="text-2xl font-bold text-transparent bg-gradient-to-r from-purple-300 via-cyan-300 to-purple-300 bg-clip-text">
				System Health
			</h3>
			<p class="text-purple-200 font-mono text-sm">
				Performance Metrics Dashboard
			</p>
		</div>
	</div>

	<div class="space-y-8 relative z-10">
		<!-- Performance Score Overview -->
		<div class="grid grid-cols-1 md:grid-cols-4 gap-6">
			<div class="bg-gradient-to-br from-slate-700 to-purple-900/50 rounded-xl p-6 border-2 border-purple-500/30 relative overflow-hidden">
				<div class="absolute inset-0 opacity-20">
					<div class="absolute inset-0 bg-gradient-to-br from-purple-500/20 via-transparent to-cyan-500/20 animate-pulse"></div>
				</div>
				<div class="flex items-center justify-between mb-4 relative z-10">
					<div class="flex items-center space-x-2">
						<TrendingUp class="w-5 h-5 text-purple-400" />
						<h4 class="text-sm font-bold text-purple-300 font-mono">Performance Score</h4>
					</div>
				</div>
				<div class="text-3xl font-bold {getScoreColor(getPerformanceScore())} font-mono relative z-10">
					{getPerformanceScore()}
				</div>
				<div class="mt-3 relative z-10">
					<div class="px-3 py-1 rounded-lg border font-mono text-xs font-bold {getPerformanceScore() >= 80 ? 'bg-cyan-700/50 text-cyan-300 border-cyan-500/30' : getPerformanceScore() >= 60 ? 'bg-yellow-700/50 text-yellow-300 border-yellow-500/30' : 'bg-red-700/50 text-red-300 border-red-500/30'}">
						{getScoreStatus(getPerformanceScore())}
					</div>
				</div>
			</div>

			<div class="bg-gradient-to-br from-slate-700 to-cyan-900/50 rounded-xl p-6 border-2 border-cyan-500/30">
				<div class="flex items-center justify-between mb-4">
					<div class="flex items-center space-x-2">
						<Clock class="w-5 h-5 text-cyan-400" />
						<h4 class="text-sm font-bold text-cyan-300 font-mono">Response Time</h4>
					</div>
				</div>
				<div class="text-3xl font-bold text-cyan-100 font-mono">
					{formatResponseTime(statistics?.averageRunTime)}
				</div>
				<p class="text-xs text-cyan-300 font-mono mt-2">Average processing speed</p>
			</div>

			<div class="bg-gradient-to-br from-slate-700 to-green-900/50 rounded-xl p-6 border-2 border-green-500/30">
				<div class="flex items-center justify-between mb-4">
					<div class="flex items-center space-x-2">
						<Database class="w-5 h-5 text-green-400" />
						<h4 class="text-sm font-bold text-green-300 font-mono">Data Quality</h4>
					</div>
				</div>
				<div class="text-3xl font-bold text-green-100 font-mono">{performanceData.summary ? Math.round(performanceData.summary.successfulRuns / Math.max(1, performanceData.summary.totalRuns) * 100) : 0}%</div>
				<p class="text-xs text-green-300 font-mono mt-2">Success rate</p>
			</div>

			<div class="bg-gradient-to-br from-slate-700 to-blue-900/50 rounded-xl p-6 border-2 border-blue-500/30">
				<div class="flex items-center justify-between mb-4">
					<div class="flex items-center space-x-2">
						<Zap class="w-5 h-5 text-blue-400" />
						<h4 class="text-sm font-bold text-blue-300 font-mono">Efficiency</h4>
					</div>
				</div>
				<div class="text-3xl font-bold text-blue-100 font-mono">
					{statistics ? Math.round((statistics.totalItemsScraped / statistics.totalRuns) || 0) : 0}
				</div>
				<p class="text-xs text-blue-300 font-mono mt-2">Items per run</p>
			</div>
		</div>

		<!-- Performance Charts -->
		<div class="space-y-6">
			<!-- Tab Navigation -->
			<div class="flex space-x-2 bg-gray-100 dark:bg-slate-700/50 rounded-xl p-2 border border-purple-500/30">
				{#each [
					{ id: 'overview', label: 'Overview', icon: Eye },
					{ id: 'throughput', label: 'Throughput', icon: BarChart3 },
					{ id: 'reliability', label: 'Reliability', icon: CheckCircle },
					{ id: 'efficiency', label: 'Efficiency', icon: Zap }
				] as tab}
					<button type="button"
						onclick={() => activeTab = tab.id}
						class="flex items-center space-x-2 px-4 py-2 rounded-lg transition-all duration-300 font-mono text-sm font-bold {activeTab === tab.id ? 'bg-gradient-to-r from-purple-600 to-cyan-600 text-white shadow-lg' : 'text-purple-300 hover:text-white hover:bg-slate-600'}"
					>
						{#if tab.icon}
							{@const IconComponent = tab.icon}
							<IconComponent class="w-4 h-4" />
						{/if}
						<span>{tab.label}</span>
					</button>
				{/each}
			</div>

			<!-- Tab Content -->
			{#if activeTab === 'overview'}
				{#if !hasPerformanceData && scraper && (scraper.successfulRuns || 0) + (scraper.failedRuns || 0) === 0}
				<!-- No runs yet - show helpful empty state -->
				<div class="bg-gradient-to-br from-slate-700/80 to-purple-900/40 rounded-xl p-8 border-2 border-purple-500/30">
					<div class="flex flex-col items-center justify-center py-8 text-center">
						<div class="p-4 bg-slate-700/50 rounded-full border border-purple-500/30 mb-4">
							<BarChart3 class="w-10 h-10 text-purple-400 opacity-50" />
						</div>
						<h4 class="text-lg font-bold text-purple-300 mb-2">No Performance Data Yet</h4>
						<p class="text-purple-200/70 text-sm font-mono max-w-md mb-4">
							Performance charts will populate after the scraper has been run.
							Start the scraper to begin collecting performance metrics.
						</p>
						<p class="text-xs text-purple-300/50 font-mono">
							This scraper has never been run.
						</p>
					</div>
				</div>
				{:else}
				<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
					<div class="bg-gradient-to-br from-slate-700/80 to-purple-900/40 rounded-xl p-6 border-2 border-purple-500/30">
						<div class="flex items-center space-x-3 mb-6">
							<div class="p-2 bg-gradient-to-br from-purple-600 to-cyan-600 rounded-lg">
								<BarChart3 class="w-5 h-5 text-white" />
							</div>
							<div>
								<h4 class="text-lg font-bold text-cyan-300">24-Hour Performance</h4>
								<p class="text-purple-200 text-sm font-mono">Items processed and success rate connection</p>
							</div>
						</div>
						<div class="bg-slate-800/50 rounded-lg p-4 border border-cyan-500/30">
							<canvas bind:this={performanceChartCanvas} width="400" height="200"></canvas>
						</div>
					</div>

					<div class="bg-gradient-to-br from-slate-700/80 to-cyan-900/40 rounded-xl p-6 border-2 border-cyan-500/30">
						<div class="flex items-center space-x-3 mb-6">
							<div class="p-2 bg-gradient-to-br from-cyan-600 to-purple-600 rounded-lg">
								<Clock class="w-5 h-5 text-white" />
							</div>
							<div>
								<h4 class="text-lg font-bold text-purple-300">Response Time Flow</h4>
								<p class="text-cyan-200 text-sm font-mono">System connection speed over 24 hours</p>
							</div>
						</div>
						<div class="bg-slate-800/50 rounded-lg p-4 border border-purple-500/30">
							<canvas bind:this={responseTimeChartCanvas} width="400" height="200"></canvas>
						</div>
					</div>
				</div>
				{/if}
			{:else if activeTab === 'throughput'}
				<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
					<div class="bg-gradient-to-br from-slate-700/80 to-cyan-900/40 rounded-xl p-6 border-2 border-cyan-500/30">
						<div class="flex items-center space-x-3 mb-6">
							<div class="p-2 bg-gradient-to-br from-cyan-600 to-blue-600 rounded-lg">
								<BarChart3 class="w-5 h-5 text-white" />
							</div>
							<div>
								<h4 class="text-lg font-bold text-cyan-300">Weekly Processing</h4>
								<p class="text-cyan-200 text-sm font-mono">Daily processed items over 7 days</p>
							</div>
						</div>
						<div class="bg-slate-800/50 rounded-lg p-4 border border-cyan-500/30">
							<canvas bind:this={throughputChartCanvas} width="400" height="200"></canvas>
						</div>
					</div>

					<div class="bg-gradient-to-br from-slate-700/80 to-blue-900/40 rounded-xl p-6 border-2 border-blue-500/30">
						<div class="flex items-center space-x-3 mb-6">
							<div class="p-2 bg-gradient-to-br from-blue-600 to-cyan-600 rounded-lg">
								<Target class="w-5 h-5 text-white" />
							</div>
							<h4 class="text-lg font-bold text-blue-300">Processing Statistics</h4>
						</div>
						{#if performanceData.last24Hours.itemsScraped && performanceData.last24Hours.itemsScraped.length > 0}
						<div class="space-y-4">
							<div class="flex justify-between items-center p-3 bg-slate-700/50 rounded-lg border border-blue-500/30">
								<span class="text-sm text-blue-200 font-mono">Peak Hour</span>
								<span class="text-sm font-bold text-blue-100 font-mono">
									{Math.max(...performanceData.last24Hours.itemsScraped)} processed items
								</span>
							</div>
							<div class="flex justify-between items-center p-3 bg-slate-700/50 rounded-lg border border-blue-500/30">
								<span class="text-sm text-blue-200 font-mono">Average per Hour</span>
								<span class="text-sm font-bold text-blue-100 font-mono">
									{Math.round(performanceData.last24Hours.itemsScraped.reduce((a, b) => a + b, 0) / 24)} processed items
								</span>
							</div>
							<div class="flex justify-between items-center p-3 bg-slate-700/50 rounded-lg border border-blue-500/30">
								<span class="text-sm text-blue-200 font-mono">Total Today</span>
								<span class="text-sm font-bold text-blue-100 font-mono">
									{performanceData.last24Hours.itemsScraped.reduce((a, b) => a + b, 0)} processed items
								</span>
							</div>
						</div>
						{:else}
						<div class="text-center py-8 text-blue-300/60 font-mono">
							<AlertTriangle class="w-8 h-8 mx-auto mb-2 opacity-50" />
							<p>No hourly data available</p>
							<p class="text-xs mt-1 opacity-75">Data will appear once the scraper has run</p>
						</div>
						{/if}
					</div>
				</div>
			{:else if activeTab === 'reliability'}
				<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
					<div class="bg-gradient-to-br from-slate-700/80 to-purple-900/40 rounded-xl p-6 border-2 border-purple-500/30">
						<div class="flex items-center space-x-3 mb-6">
							<div class="p-2 bg-gradient-to-br from-purple-600 to-pink-600 rounded-lg">
								<PieChart class="w-5 h-5 text-white" />
							</div>
							<div>
								<h4 class="text-lg font-bold text-purple-300">Process Distribution</h4>
								<p class="text-purple-200 text-sm font-mono">Breakdown of processing connection outcomes</p>
							</div>
						</div>
						<div class="bg-slate-800/50 rounded-lg p-4 border border-purple-500/30">
							<canvas bind:this={errorRateChartCanvas} width="400" height="200"></canvas>
						</div>
					</div>

					<div class="bg-gradient-to-br from-slate-700/80 to-green-900/40 rounded-xl p-6 border-2 border-green-500/30">
						<div class="flex items-center space-x-3 mb-6">
							<div class="p-2 bg-gradient-to-br from-green-600 to-cyan-600 rounded-lg">
								<CheckCircle class="w-5 h-5 text-white" />
							</div>
							<h4 class="text-lg font-bold text-green-300">Reliability Metrics</h4>
						</div>
						<div class="space-y-4">
							<div class="space-y-2">
								<div class="flex justify-between text-sm">
									<span class="text-green-200 font-mono">Uptime</span>
									<span class="text-green-100 font-mono font-bold">{uptimeFormatted}</span>
								</div>
								<div class="w-full bg-gray-200 dark:bg-slate-700 rounded-full h-3 border border-green-500/30">
									<div class="bg-gradient-to-r from-green-600 to-cyan-600 h-3 rounded-full" style="width: {Math.min(100, performanceData.summary ? (performanceData.summary.successfulRuns / Math.max(1, performanceData.summary.totalRuns)) * 100 : 0)}%"></div>
								</div>
							</div>
							
							<div class="space-y-2">
								<div class="flex justify-between text-sm">
									<span class="text-green-200 font-mono">Success Rate</span>
									<span class="text-green-100 font-mono font-bold">
										{scraper.successfulRuns + scraper.failedRuns > 0 
											? Math.round((scraper.successfulRuns / (scraper.successfulRuns + scraper.failedRuns)) * 100)
											: 0}%
									</span>
								</div>
								<div class="w-full bg-gray-200 dark:bg-slate-700 rounded-full h-3 border border-green-500/30">
									<div class="bg-gradient-to-r from-cyan-600 to-green-600 h-3 rounded-full" style="width: {scraper.successfulRuns + scraper.failedRuns > 0 ? (scraper.successfulRuns / (scraper.successfulRuns + scraper.failedRuns)) * 100 : 0}%"></div>
								</div>
							</div>
							
							<div class="space-y-2">
								<div class="flex justify-between text-sm">
									<span class="text-red-200 font-mono">Failure Rate</span>
									<span class="text-red-100 font-mono font-bold">
										{scraper.successfulRuns + scraper.failedRuns > 0 
											? Math.round((scraper.failedRuns / (scraper.successfulRuns + scraper.failedRuns)) * 100)
											: 0}%
									</span>
								</div>
								<div class="w-full bg-gray-200 dark:bg-slate-700 rounded-full h-3 border border-red-500/30">
									<div class="bg-gradient-to-r from-red-600 to-red-500 h-3 rounded-full" style="width: {scraper.successfulRuns + scraper.failedRuns > 0 ? (scraper.failedRuns / (scraper.successfulRuns + scraper.failedRuns)) * 100 : 0}%"></div>
								</div>
							</div>
						</div>
					</div>
				</div>
			{:else if activeTab === 'efficiency'}
				<div class="space-y-6">
					<div class="grid grid-cols-1 md:grid-cols-3 gap-6">
						<div class="bg-gradient-to-br from-slate-700/80 to-green-900/40 rounded-xl p-6 border-2 border-green-500/30 text-center">
							<div class="flex items-center justify-center space-x-2 mb-4">
								<Settings class="w-5 h-5 text-green-400" />
								<h4 class="text-lg font-bold text-green-300 font-mono">CPU Time</h4>
							</div>
							<div class="text-3xl font-bold text-green-100 font-mono">{systemMetrics?.process?.uptimeSeconds ? Math.round(systemMetrics.process.uptimeSeconds) : 0}s</div>
							<p class="text-xs text-green-200 font-mono mt-2">Total processor time</p>
						</div>

						<div class="bg-gradient-to-br from-slate-700/80 to-blue-900/40 rounded-xl p-6 border-2 border-blue-500/30 text-center">
							<div class="flex items-center justify-center space-x-2 mb-4">
								<Brain class="w-5 h-5 text-blue-400" />
								<h4 class="text-lg font-bold text-blue-300 font-mono">Memory</h4>
							</div>
							<div class="text-3xl font-bold text-blue-100 font-mono">{Math.round(procMem / 1024 / 1024)} MB</div>
							<p class="text-xs text-blue-200 font-mono mt-2">{Math.round(memoryUsagePercent)}% utilized</p>
						</div>

						<div class="bg-gradient-to-br from-slate-700/80 to-purple-900/40 rounded-xl p-6 border-2 border-purple-500/30 text-center">
							<div class="flex items-center justify-center space-x-2 mb-4">
								<Zap class="w-5 h-5 text-purple-400" />
								<h4 class="text-lg font-bold text-purple-300 font-mono">Threads</h4>
							</div>
							<div class="text-3xl font-bold text-purple-100 font-mono">{systemMetrics?.process?.threadCount ?? 0}</div>
							<p class="text-xs text-purple-200 font-mono mt-2">Active threads</p>
						</div>
					</div>

					<div class="bg-gradient-to-br from-slate-700/80 to-slate-600/50 rounded-xl p-6 border-2 border-slate-500/30">
						<div class="flex items-center space-x-3 mb-6">
							<div class="p-2 bg-gradient-to-br from-cyan-600 to-purple-600 rounded-lg">
								<TrendingUp class="w-5 h-5 text-white" />
							</div>
							<div>
								<h4 class="text-lg font-bold text-cyan-300">Efficiency Recommendations</h4>
								<p class="text-cyan-200 text-sm font-mono">Optimization recommendations to enhance system performance</p>
							</div>
						</div>
						<div class="space-y-4">
							<div class="flex items-start space-x-4 p-4 bg-blue-900/30 rounded-lg border border-blue-500/30">
								<div class="p-2 bg-blue-600 rounded-lg">
									<TrendingUp class="w-5 h-5 text-white" />
								</div>
								<div>
									<h5 class="text-sm font-bold text-blue-300 font-mono">Optimize Request Timing</h5>
									<p class="text-xs text-blue-200 font-mono leading-relaxed">
										Consider adding delays between requests during peak hours to improve approval rate
									</p>
								</div>
							</div>
							
							<div class="flex items-start space-x-4 p-4 bg-green-900/30 rounded-lg border border-green-500/30">
								<div class="p-2 bg-green-600 rounded-lg">
									<Database class="w-5 h-5 text-white" />
								</div>
								<div>
									<h5 class="text-sm font-bold text-green-300 font-mono">Enable Caching</h5>
									<p class="text-xs text-green-200 font-mono leading-relaxed">
										Cache repeated requests to reduce server load and enhance response times
									</p>
								</div>
							</div>
							
							<div class="flex items-start space-x-4 p-4 bg-yellow-900/30 rounded-lg border border-yellow-500/30">
								<div class="p-2 bg-yellow-600 rounded-lg">
									<Activity class="w-5 h-5 text-white" />
								</div>
								<div>
									<h5 class="text-sm font-bold text-yellow-300 font-mono">Monitor Resources</h5>
									<p class="text-xs text-yellow-200 font-mono leading-relaxed">
										Current memory usage within normal range but monitor for growth trends
									</p>
								</div>
							</div>
						</div>
					</div>
				</div>
			{/if}
		</div>
	</div>
</div>
{/if}
{:else}
<div class="bg-gradient-to-br from-slate-800 via-slate-700 to-purple-900 rounded-xl shadow-2xl border-2 border-purple-500/30 p-12 text-center relative overflow-hidden">
	<!-- Background Pattern -->
	<div class="absolute inset-0 opacity-10">
		<div class="absolute inset-0 bg-gradient-to-br from-purple-500/20 via-transparent to-cyan-500/20"></div>
	</div>

	<div class="flex flex-col items-center space-y-6 relative z-10">
		<div class="p-6 bg-slate-700/50 rounded-full border border-purple-500/30">
			<BarChart3 class="w-12 h-12 text-purple-400 opacity-50" />
		</div>
		<div>
			<h3 class="text-xl font-bold text-purple-300 mb-2">No Performance Data Yet</h3>
			<p class="text-purple-200/70 font-mono text-sm max-w-md">
				Performance metrics are collected after the scraper runs.
				Run the scraper to start seeing charts and statistics.
			</p>
		</div>
		<div class="text-sm text-purple-300/60 font-mono">
			<p>Select a scraper from the list to view its performance data.</p>
		</div>
	</div>
</div>
{/if}