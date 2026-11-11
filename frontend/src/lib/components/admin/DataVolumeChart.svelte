<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount, onDestroy } from 'svelte';
	import { apiService } from '../../services/apiService';
	import { getChartThemeColors, getChartPalette, setupThemeWatcher } from '$lib/utils/chartColors';

	let chartContainer = $state<HTMLDivElement>();
	let volumeData = $state<{
		labels: string[];
		datasets: Array<{
			label: string;
			data: number[];
			backgroundColor: string;
		}>;
	} | null>(null);
	let loading = $state(true);
	let error = $state<string | null>(null);
	let isDark = $state(false);
	let cleanupThemeWatch: (() => void) | undefined;

	async function loadVolumeData() {
		try {
			loading = true;
			// Load real scraper statistics from backend
			const response = await apiService.get('/api/admin/analytics/volume-stats');

			if (response.success && response.data) {
				volumeData = response.data as typeof volumeData;
			} else {
				throw new Error('Failed to load volume data');
			}
			error = null;
		} catch (err) {
			logger.error('Failed to load volume data:', err);
			error = 'Unable to load volume statistics';
			volumeData = null;
		} finally {
			loading = false;
		}
	}

	function createBarChart() {
		if (!chartContainer || !volumeData) return;

		// Clear any existing SVG
		chartContainer.innerHTML = '';

		const colors = getChartThemeColors(isDark);
		const palette = getChartPalette(isDark);
		const barColor = palette[5]; // Violet from palette

		const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
		svg.setAttribute('width', '100%');
		svg.setAttribute('height', '200');
		svg.setAttribute('viewBox', '0 0 400 200');

		const maxValue = Math.max(...volumeData.datasets[0].data, 1);
		const barWidth = 40;
		const barSpacing = 10;
		const startX = 30;

		volumeData.datasets[0].data.forEach((value, index) => {
			const x = startX + index * (barWidth + barSpacing);
			const height = (value / maxValue) * 150;
			const y = 170 - height;

			const rect = document.createElementNS('http://www.w3.org/2000/svg', 'rect');
			rect.setAttribute('x', x.toString());
			rect.setAttribute('y', y.toString());
			rect.setAttribute('width', barWidth.toString());
			rect.setAttribute('height', height.toString());
			rect.setAttribute('fill', barColor.bg);
			rect.setAttribute('rx', '3');

			// Add value label
			const text = document.createElementNS('http://www.w3.org/2000/svg', 'text');
			text.setAttribute('x', (x + barWidth / 2).toString());
			text.setAttribute('y', (y - 5).toString());
			text.setAttribute('text-anchor', 'middle');
			text.setAttribute('font-size', '10');
			text.setAttribute('fill', colors.textSecondary);
			text.textContent = value.toLocaleString();

			const dayLabel = document.createElementNS('http://www.w3.org/2000/svg', 'text');
			dayLabel.setAttribute('x', (x + barWidth / 2).toString());
			dayLabel.setAttribute('y', '185');
			dayLabel.setAttribute('text-anchor', 'middle');
			dayLabel.setAttribute('font-size', '10');
			dayLabel.setAttribute('fill', colors.textMuted);
			dayLabel.textContent = volumeData?.labels[index] || '';

			svg.appendChild(rect);
			svg.appendChild(text);
			svg.appendChild(dayLabel);
		});

		chartContainer.appendChild(svg);
	}

	onMount(() => {
		const result = setupThemeWatcher((dark) => {
			isDark = dark;
			if (volumeData) createBarChart();
		});
		isDark = result.isDark;
		cleanupThemeWatch = result.cleanup;

		loadVolumeData();
	});

	// Redraw whenever the data changes — routine polling refreshes reassign
	// volumeData, and without this the chart would stay stale until a full
	// page reload. createBarChart clears the container first, so re-runs are
	// idempotent (no duplicate SVGs).
	$effect(() => {
		if (volumeData) createBarChart();
	});

	onDestroy(() => {
		cleanupThemeWatch?.();
	});
</script>

<div>
	{#if loading}
		<div class="flex items-center justify-center h-48">
			<div class="text-center">
				<div class="animate-spin w-6 h-6 border-4 border-primary border-t-transparent rounded-full mx-auto mb-2"></div>
				<p class="text-sm text-muted-foreground">Loading volume data...</p>
			</div>
		</div>
	{:else if error}
		<div class="flex items-center justify-center h-48">
			<div class="text-center text-muted-foreground">
				<p class="text-lg font-medium mb-2">Unable to load data</p>
				<p class="text-sm">{error}</p>
				<button type="button"
					onclick={loadVolumeData}
					class="mt-3 px-4 py-2 bg-primary text-primary-foreground rounded-lg hover:opacity-90 transition-colors text-sm"
				>
					Retry
				</button>
			</div>
		</div>
	{:else if volumeData}
		<div bind:this={chartContainer} class="w-full h-48"></div>

		<!-- Chart Info -->
		<div class="flex items-center justify-center mt-4 text-sm text-muted-foreground">
			<span>Total items processed this week: {volumeData.datasets[0].data.reduce((a, b) => a + b, 0).toLocaleString()}</span>
		</div>
	{:else}
		<div class="flex items-center justify-center h-48">
			<div class="text-center text-muted-foreground">
				<p class="text-lg font-medium">No volume data available</p>
				<p class="text-sm mt-1">Chart will appear when backend provides statistics</p>
			</div>
		</div>
	{/if}
</div>