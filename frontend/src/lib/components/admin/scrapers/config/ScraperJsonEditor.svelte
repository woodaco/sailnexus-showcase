<script lang="ts">
	import type { ScraperConfiguration } from '$lib/types/scraper';

	let {
		config,
		visible
	}: {
		config: ScraperConfiguration;
		visible: boolean;
	} = $props();

	let jsonString = $derived(JSON.stringify(config, null, 2));
</script>

{#if visible}
	<div class="mt-4 bg-background/90 border border-ocean-500/30 rounded-lg p-4 max-h-96 overflow-auto">
		<h4 class="text-sm font-medium text-ocean-300 mb-2">JSON Configuration Preview</h4>
		<pre class="text-xs font-mono text-muted-foreground whitespace-pre-wrap break-words">{jsonString}</pre>
	</div>
{/if}
