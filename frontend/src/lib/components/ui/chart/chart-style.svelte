<script lang="ts">
	import { type ChartConfig } from "./chart-utils.js";

	let { id, config, children }: { id: string; config: ChartConfig; children?: import('svelte').Snippet } = $props();

	const colorConfig = $derived(
		config ? Object.entries(config).filter(([, config]) => config.theme || config.color) : null
	);

	// Create CSS custom properties for the chart
	const chartStyles = $derived.by(() => {
		if (!colorConfig || !colorConfig.length) return {};

		const styles: Record<string, string> = {};
		
		for (const [key, itemConfig] of colorConfig) {
			// Light theme color
			const lightColor = itemConfig.theme?.light || itemConfig.color;
			if (lightColor) {
				styles[`--color-${key}`] = lightColor;
			}
			
			// Dark theme color (if different)
			const darkColor = itemConfig.theme?.dark;
			if (darkColor && darkColor !== lightColor) {
				styles[`--color-${key}-dark`] = darkColor;
			}
		}
		
		return styles;
	});
</script>

<!-- Apply styles directly to the chart container via CSS custom properties -->
<div 
	data-chart={id} 
	style={Object.entries(chartStyles).map(([prop, value]) => `${prop}: ${value}`).join('; ')}
	class="chart-styles-container"
>
	{@render children?.()}
</div>

<style>
	.chart-styles-container {
		display: contents;
	}
	
	/* Dark theme overrides */
	:global(.dark) .chart-styles-container {
		/* Dark theme styles would be applied here if needed */
		color-scheme: dark;
	}
</style>
