<script lang="ts">
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import { Settings } from '@lucide/svelte';
	import type { ToolCallingConfiguration } from '$lib/types/toolCallingConfiguration';

	let { config = $bindable() }: { config: ToolCallingConfiguration } = $props();
</script>

<ConfigSection id="global-settings" title="Global Settings" number={1} color="ocean" icon={Settings}>
	<div class="space-y-6">
		<div class="flex items-center justify-between">
			<div>
				<Label class="text-base font-medium">Enable Tool Calling</Label>
				<p class="text-sm text-muted-foreground">
					Allow LLM models to use external tools during generation
				</p>
			</div>
			<Switch bind:checked={config.isEnabled} />
		</div>

		<div class="grid grid-cols-2 gap-6">
			<div class="space-y-2">
				<Label>Max Iterations</Label>
				<Input type="number" min="1" max="20" bind:value={config.maxIterations} />
				<p class="text-xs text-muted-foreground">
					Maximum tool calling rounds before returning response
				</p>
			</div>
			<div class="space-y-2">
				<Label>Tool Timeout (seconds)</Label>
				<Input type="number" min="5" max="300" bind:value={config.toolTimeoutSeconds} />
				<p class="text-xs text-muted-foreground">
					Maximum time to wait for each tool execution
				</p>
			</div>
			<div class="space-y-2">
				<Label>Rate Limit Delay (ms)</Label>
				<Input type="number" min="0" max="10000" bind:value={config.rateLimitDelayMs} />
				<p class="text-xs text-muted-foreground">Delay between tool calls to avoid rate limiting</p>
			</div>
			<div class="space-y-2">
				<Label>Max Results Per Tool</Label>
				<Input type="number" min="1" max="20" bind:value={config.maxResultsPerTool} />
				<p class="text-xs text-muted-foreground">
					Maximum search results returned by each tool
				</p>
			</div>
		</div>
	</div>
</ConfigSection>
