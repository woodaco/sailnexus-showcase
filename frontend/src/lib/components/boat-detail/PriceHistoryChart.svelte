<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import {
		Chart,
		LineController,
		LinearScale,
		PointElement,
		LineElement,
		Title,
		Tooltip,
		Legend,
		TimeScale,
		Filler
	} from 'chart.js';
	import type { TooltipItem } from 'chart.js';
	import 'chartjs-adapter-date-fns';
	import { getChartThemeColors, getDatasetColor, setupThemeWatcher } from '$lib/utils/chartColors';
	import type { PriceHistory } from '$lib/types/boat';

	interface Props {
		data: PriceHistory[];
		currency?: string;
		height?: number;
	}

	let { data, currency = 'USD', height = 320 }: Props = $props();

	let canvas = $state<HTMLCanvasElement>();
	let chart: Chart | undefined;
	let isDark = $state(false);
	let cleanupThemeWatch: (() => void) | undefined;

	type Range = '1M' | '3M' | '6M' | '1Y' | 'ALL';
	let activeRange = $state<Range>('ALL');
	let customZoom = $state<{ min: number; max: number } | null>(null);

	Chart.register(
		LineController,
		LinearScale,
		PointElement,
		LineElement,
		Title,
		Tooltip,
		Legend,
		TimeScale,
		Filler
	);

	const sorted = $derived(
		[...(data ?? [])]
			.filter((p) => p?.date && typeof p.price === 'number')
			.map((p) => ({ x: new Date(p.date).getTime(), y: p.price }))
			.sort((a, b) => a.x - b.x)
	);

	const fmtCurrency = (n: number) =>
		new Intl.NumberFormat('en-US', {
			style: 'currency',
			currency,
			maximumFractionDigits: 0
		}).format(n);

	function rangeBounds(range: Range): { min: number; max: number } | null {
		if (sorted.length === 0) return null;
		const max = sorted[sorted.length - 1].x;
		const dayMs = 86_400_000;
		switch (range) {
			case '1M':
				return { min: max - 30 * dayMs, max };
			case '3M':
				return { min: max - 90 * dayMs, max };
			case '6M':
				return { min: max - 180 * dayMs, max };
			case '1Y':
				return { min: max - 365 * dayMs, max };
			case 'ALL':
			default:
				return { min: sorted[0].x, max };
		}
	}

	const visibleBounds = $derived(customZoom ?? rangeBounds(activeRange));

	function setRange(r: Range) {
		activeRange = r;
		customZoom = null;
		applyBoundsToChart();
	}

	function resetZoom() {
		customZoom = null;
		activeRange = 'ALL';
		applyBoundsToChart();
	}

	function applyBoundsToChart() {
		if (!chart || !visibleBounds) return;
		const xScale = chart.options.scales?.x;
		if (xScale) {
			(xScale as { min?: number; max?: number }).min = visibleBounds.min;
			(xScale as { min?: number; max?: number }).max = visibleBounds.max;
		}
		chart.update('none');
	}

	function buildChart() {
		if (!canvas || sorted.length === 0) return;
		if (chart) {
			chart.destroy();
			chart = undefined;
		}
		const ctx = canvas.getContext('2d');
		if (!ctx) return;

		const colors = getChartThemeColors(isDark);
		const ds = getDatasetColor(isDark, 0);
		const bounds = visibleBounds;

		chart = new Chart(ctx, {
			type: 'line',
			data: {
				datasets: [
					{
						label: 'Asking Price',
						data: sorted,
						borderColor: ds.border,
						backgroundColor: ds.bgSubtle,
						fill: true,
						tension: 0.25,
						pointRadius: 3,
						pointHoverRadius: 5,
						borderWidth: 2
					}
				]
			},
			options: {
				responsive: true,
				maintainAspectRatio: false,
				interaction: { intersect: false, mode: 'index' },
				plugins: {
					legend: { display: false },
					tooltip: {
						backgroundColor: colors.tooltipBg,
						titleColor: colors.tooltipText,
						bodyColor: colors.tooltipText,
						borderColor: colors.tooltipBorder,
						borderWidth: 1,
						callbacks: {
							title: (items: TooltipItem<'line'>[]) => {
								const v = items[0]?.parsed?.x;
								return v ? new Date(v).toLocaleDateString() : '';
							},
							label: (item: TooltipItem<'line'>) =>
								`${item.dataset.label}: ${fmtCurrency(item.parsed.y ?? 0)}`
						}
					}
				},
				scales: {
					x: {
						type: 'time',
						time: { unit: 'month', tooltipFormat: 'MMM d, yyyy' },
						min: bounds?.min,
						max: bounds?.max,
						grid: { color: colors.grid },
						ticks: { color: colors.text }
					},
					y: {
						grid: { color: colors.grid },
						ticks: {
							color: colors.text,
							callback: (val: number | string) =>
								typeof val === 'number' ? fmtCurrency(val) : String(val)
						}
					}
				}
			}
		});

		attachDragZoom();
	}

	// Drag-to-zoom on x-axis using built-in Chart.js (no plugin dependency).
	function attachDragZoom() {
		if (!canvas || !chart) return;
		let dragging = false;
		let startX = 0;
		let overlay: HTMLDivElement | null = null;

		const parent = canvas.parentElement;
		if (!parent) return;

		const onDown = (e: PointerEvent) => {
			if (!chart) return;
			dragging = true;
			startX = e.offsetX;
			overlay = document.createElement('div');
			overlay.style.position = 'absolute';
			overlay.style.top = '0';
			overlay.style.bottom = '0';
			overlay.style.left = `${startX}px`;
			overlay.style.width = '0px';
			overlay.style.background = 'rgba(56, 189, 248, 0.18)';
			overlay.style.borderLeft = '1px solid rgba(56, 189, 248, 0.6)';
			overlay.style.borderRight = '1px solid rgba(56, 189, 248, 0.6)';
			overlay.style.pointerEvents = 'none';
			parent.style.position = 'relative';
			parent.appendChild(overlay);
		};
		const onMove = (e: PointerEvent) => {
			if (!dragging || !overlay) return;
			const cur = e.offsetX;
			const left = Math.min(cur, startX);
			const width = Math.abs(cur - startX);
			overlay.style.left = `${left}px`;
			overlay.style.width = `${width}px`;
		};
		const onUp = (e: PointerEvent) => {
			if (!dragging || !chart) {
				dragging = false;
				return;
			}
			dragging = false;
			const endX = e.offsetX;
			if (overlay) {
				overlay.remove();
				overlay = null;
			}
			if (Math.abs(endX - startX) < 8) return;
			const xScale = chart.scales.x;
			if (!xScale) return;
			const a = xScale.getValueForPixel(Math.min(startX, endX));
			const b = xScale.getValueForPixel(Math.max(startX, endX));
			if (typeof a === 'number' && typeof b === 'number' && b > a) {
				customZoom = { min: a, max: b };
				applyBoundsToChart();
			}
		};

		canvas.addEventListener('pointerdown', onDown);
		canvas.addEventListener('pointermove', onMove);
		canvas.addEventListener('pointerup', onUp);
		canvas.addEventListener('pointerleave', onUp);

		// Wheel zoom (centered on cursor)
		const onWheel = (e: WheelEvent) => {
			if (!chart) return;
			e.preventDefault();
			const xScale = chart.scales.x;
			if (!xScale) return;
			const min = (xScale.options as { min?: number }).min ?? xScale.min;
			const max = (xScale.options as { max?: number }).max ?? xScale.max;
			if (typeof min !== 'number' || typeof max !== 'number') return;
			const cursorVal = xScale.getValueForPixel(e.offsetX);
			if (typeof cursorVal !== 'number') return;
			const factor = e.deltaY < 0 ? 0.85 : 1.18;
			const newMin = cursorVal - (cursorVal - min) * factor;
			const newMax = cursorVal + (max - cursorVal) * factor;
			if (newMax - newMin < 86_400_000) return; // floor at 1 day
			customZoom = { min: newMin, max: newMax };
			applyBoundsToChart();
		};
		canvas.addEventListener('wheel', onWheel, { passive: false });

		cleanupListeners = () => {
			canvas?.removeEventListener('pointerdown', onDown);
			canvas?.removeEventListener('pointermove', onMove);
			canvas?.removeEventListener('pointerup', onUp);
			canvas?.removeEventListener('pointerleave', onUp);
			canvas?.removeEventListener('wheel', onWheel);
			overlay?.remove();
		};
	}

	let cleanupListeners: (() => void) | undefined;

	onMount(() => {
		const result = setupThemeWatcher((dark) => {
			isDark = dark;
			buildChart();
		});
		isDark = result.isDark;
		cleanupThemeWatch = result.cleanup;
		buildChart();
	});

	onDestroy(() => {
		cleanupListeners?.();
		cleanupThemeWatch?.();
		chart?.destroy();
	});

	$effect(() => {
		// rebuild when the dataset changes
		void sorted;
		if (canvas) buildChart();
	});

	const stats = $derived.by(() => {
		if (sorted.length === 0) return null;
		const first = sorted[0].y;
		const last = sorted[sorted.length - 1].y;
		const min = Math.min(...sorted.map((p) => p.y));
		const max = Math.max(...sorted.map((p) => p.y));
		const change = last - first;
		const pct = first === 0 ? 0 : (change / first) * 100;
		return { first, last, min, max, change, pct };
	});
</script>

{#if sorted.length === 0}
	<p class="text-neutral-500 dark:text-neutral-400 italic text-sm">No price history available.</p>
{:else}
	<div class="space-y-3">
		<div class="flex flex-wrap items-center justify-between gap-2">
			<div class="flex flex-wrap gap-1" role="group" aria-label="Time range">
				{#each ['1M', '3M', '6M', '1Y', 'ALL'] as r (r)}
					<button
						type="button"
						class="px-2.5 py-1 text-xs rounded-md border transition-colors {activeRange === r && !customZoom
							? 'bg-ocean-600 border-ocean-600 text-white'
							: 'bg-card border-neutral-200 dark:border-neutral-700 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
						onclick={() => setRange(r as Range)}
					>
						{r}
					</button>
				{/each}
			</div>
			<div class="flex items-center gap-2">
				{#if customZoom}
					<span class="text-xs text-neutral-500 dark:text-neutral-400">Custom zoom</span>
				{/if}
				<button
					type="button"
					class="px-2.5 py-1 text-xs rounded-md border border-neutral-200 dark:border-neutral-700 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800"
					onclick={resetZoom}
				>
					Reset zoom
				</button>
			</div>
		</div>

		<div style="height: {height}px;" class="relative">
			<canvas bind:this={canvas} aria-label="Price history chart"></canvas>
		</div>

		{#if stats}
			<div class="grid grid-cols-2 sm:grid-cols-4 gap-3 text-xs">
				<div class="p-2 rounded bg-neutral-50 dark:bg-neutral-900">
					<div class="text-neutral-500 dark:text-neutral-400">First</div>
					<div class="font-semibold text-neutral-900 dark:text-white">{fmtCurrency(stats.first)}</div>
				</div>
				<div class="p-2 rounded bg-neutral-50 dark:bg-neutral-900">
					<div class="text-neutral-500 dark:text-neutral-400">Latest</div>
					<div class="font-semibold text-neutral-900 dark:text-white">{fmtCurrency(stats.last)}</div>
				</div>
				<div class="p-2 rounded bg-neutral-50 dark:bg-neutral-900">
					<div class="text-neutral-500 dark:text-neutral-400">Min / Max</div>
					<div class="font-semibold text-neutral-900 dark:text-white">
						{fmtCurrency(stats.min)} / {fmtCurrency(stats.max)}
					</div>
				</div>
				<div class="p-2 rounded bg-neutral-50 dark:bg-neutral-900">
					<div class="text-neutral-500 dark:text-neutral-400">Net change</div>
					<div
						class="font-semibold {stats.change >= 0
							? 'text-red-600 dark:text-red-400'
							: 'text-seafoam-600 dark:text-seafoam-400'}"
					>
						{stats.change >= 0 ? '+' : ''}{fmtCurrency(stats.change)} ({stats.pct.toFixed(1)}%)
					</div>
				</div>
			</div>
		{/if}

		<p class="text-[11px] text-neutral-500 dark:text-neutral-400">
			Tip: drag horizontally on the chart to zoom into a date range, or scroll to zoom.
		</p>
	</div>
{/if}
