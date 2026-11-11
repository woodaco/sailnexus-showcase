<script lang="ts">
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import SubsectionHeader from '$lib/components/ui/subsection-header.svelte';
	import { Search } from '@lucide/svelte';
	import type { ToolCallingConfiguration } from '$lib/types/toolCallingConfiguration';

	let { config = $bindable() }: { config: ToolCallingConfiguration } = $props();
</script>

<ConfigSection id="search-logging" title="Search & Logging" number={4} color="aqua" icon={Search}>
	<div class="space-y-6">
		<SubsectionHeader title="Search Engine" description="Configure the SearXNG metasearch engine used for web searches" />

		<div class="space-y-2">
			<Label>SearXNG Base URL</Label>
			<Input bind:value={config.searxngBaseUrl} placeholder="http://searxng.example.internal:8568" />
			<p class="text-xs text-muted-foreground">
				URL of your SearXNG instance. All tool web searches are routed through this search engine.
			</p>
		</div>

		<SubsectionHeader title="Search Behavior" description="Configure how web searches are performed" />

		<div class="space-y-2">
			<Label>User Agent</Label>
			<Input bind:value={config.userAgent} placeholder="Mozilla/5.0..." />
			<p class="text-xs text-muted-foreground">
				User agent string for web requests. Leave empty to use default.
			</p>
		</div>

		<div class="flex items-center justify-between">
			<div>
				<Label class="text-base font-medium">Fetch Page Content</Label>
				<p class="text-sm text-muted-foreground">
					Download and parse full page content (slower but more detailed)
				</p>
			</div>
			<Switch bind:checked={config.fetchPageContent} />
		</div>

		{#if config.fetchPageContent}
			<div class="space-y-2">
				<Label>Max Page Content Length</Label>
				<Input type="number" min="1000" max="50000" bind:value={config.maxPageContentLength} />
				<p class="text-xs text-muted-foreground">
					Maximum characters to fetch per page (larger = more context but slower)
				</p>
			</div>
		{/if}

		<SubsectionHeader title="Logging" description="Configure tool calling logs" />

		<div class="flex items-center justify-between">
			<div>
				<Label class="text-base font-medium">Detailed Logging</Label>
				<p class="text-sm text-muted-foreground">
					Log detailed information about tool calling operations
				</p>
			</div>
			<Switch bind:checked={config.detailedLoggingEnabled} />
		</div>

		<div class="flex items-center justify-between">
			<div>
				<Label class="text-base font-medium">Log Tool Arguments</Label>
				<p class="text-sm text-muted-foreground">
					Include tool call arguments in logs (useful for debugging)
				</p>
			</div>
			<Switch bind:checked={config.logToolArguments} />
		</div>

		<div class="flex items-center justify-between">
			<div>
				<Label class="text-base font-medium">Log Tool Results</Label>
				<p class="text-sm text-muted-foreground">
					Include full tool results in logs (can be verbose)
				</p>
			</div>
			<Switch bind:checked={config.logToolResults} />
		</div>
	</div>
</ConfigSection>
