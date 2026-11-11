<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Edit } from '@lucide/svelte';
	import type { ScraperConfiguration } from '$lib/stores/scraperStore.svelte';

	let {
		scraper,
		scraperId
	}: {
		scraper: ScraperConfiguration | null;
		scraperId: number;
	} = $props();

	const hasConfig = $derived(
		!!(
			scraper?.browserConfig ||
			scraper?.config ||
			scraper?.discoveryConfig ||
			scraper?.domainConfig ||
			scraper?.extractionConfig ||
			scraper?.boatSpecsSchema
		)
	);
</script>

<div class="space-y-6">
	<Card>
		<CardHeader>
			<CardTitle>Configuration</CardTitle>
			<CardDescription>Manage scraper configuration and settings</CardDescription>
		</CardHeader>
		<CardContent class="space-y-4">
			<div class="flex justify-between items-center">
				<div>
					<h4 class="text-sm font-medium">JSON Configuration</h4>
					<p class="text-sm text-muted-foreground">Scraper-specific settings and parameters</p>
				</div>
				<a href="/admin/scrapers/{scraperId}/edit">
					<Button variant="outline">
						<Edit class="h-4 w-4 mr-1" />
						Edit Config
					</Button>
				</a>
			</div>

			{#if hasConfig}
				<pre
					class="bg-muted p-4 rounded-lg text-xs overflow-auto max-h-96 max-w-full whitespace-pre-wrap break-words">
{JSON.stringify(
						{
							BrowserConfig: scraper?.browserConfig,
							Config: scraper?.config,
							DiscoveryConfig: scraper?.discoveryConfig,
							DomainConfig: scraper?.domainConfig,
							ExtractionConfig: scraper?.extractionConfig,
							BoatSpecsSchema: scraper?.boatSpecsSchema
						},
						null,
						2
					)}
								</pre>
			{/if}
		</CardContent>
	</Card>
</div>
