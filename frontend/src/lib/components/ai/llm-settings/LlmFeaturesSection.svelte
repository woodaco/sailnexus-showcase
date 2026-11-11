<script lang="ts">
	/** Section 1: Features & Toggles + server-selection strategy. */
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import { Zap } from '@lucide/svelte';
	import type { LlmConfiguration } from '$lib/types/llmConfiguration';

	interface Props {
		llmConfig: LlmConfiguration;
	}

	let { llmConfig = $bindable() }: Props = $props();
</script>

<ConfigSection
	id="llm-features"
	title="Features & Toggles"
	description="Enable or disable core LLM capabilities"
	number={1}
	color="indigo"
	icon={Zap}
>
	<div class="space-y-4">
		<div class="flex items-center justify-between">
			<div>
				<Label>Enable LLM Service</Label>
				<p class="text-xs text-muted-foreground">Enable or disable the LLM service</p>
			</div>
			<Switch bind:checked={llmConfig.isEnabled} />
		</div>
		<div class="flex items-center justify-between">
			<div>
				<Label>Auto-Download Models</Label>
				<p class="text-xs text-muted-foreground">Automatically download missing models</p>
			</div>
			<Switch bind:checked={llmConfig.autoDownloadModels} />
		</div>
		<div class="flex items-center justify-between">
			<div>
				<Label>Enable Cloud Fallback</Label>
				<p class="text-xs text-muted-foreground">Fall back to cloud providers when local servers fail</p>
			</div>
			<Switch bind:checked={llmConfig.enableCloudFallback} />
		</div>
		<div class="flex items-center justify-between">
			<div>
				<Label>Enable Cost Tracking</Label>
				<p class="text-xs text-muted-foreground">Track and record LLM usage costs</p>
			</div>
			<Switch bind:checked={llmConfig.enableCostTracking} />
		</div>
		<div class="space-y-2 pt-2 border-t">
			<Label>Server Selection Strategy</Label>
			<select
				class="w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
				bind:value={llmConfig.serverSelectionStrategy}
			>
				<option value="PriorityFailover">Priority Failover</option>
				<option value="RoundRobin">Round Robin</option>
				<option value="WeightedRoundRobin">Weighted Round Robin</option>
				<option value="LeastLoaded">Least Loaded</option>
				<option value="LeastConnections">Least Connections</option>
				<option value="FastestResponse">Fastest Response</option>
				<option value="Random">Random</option>
			</select>
			<p class="text-xs text-muted-foreground">
				{#if llmConfig.serverSelectionStrategy === 'PriorityFailover'}
					Try route entries in strict priority order. If one fails, try the next. (Default)
				{:else if llmConfig.serverSelectionStrategy === 'RoundRobin'}
					Rotate requests across all healthy route entries evenly.
				{:else if llmConfig.serverSelectionStrategy === 'WeightedRoundRobin'}
					Rotate weighted by priority — higher priority entries get more requests.
				{:else if llmConfig.serverSelectionStrategy === 'LeastLoaded'}
					Send requests to the entry with the lowest current load score.
				{:else if llmConfig.serverSelectionStrategy === 'LeastConnections'}
					Send requests to the entry with the fewest active connections.
				{:else if llmConfig.serverSelectionStrategy === 'FastestResponse'}
					Send requests to the entry with the fastest recent response time.
				{:else if llmConfig.serverSelectionStrategy === 'Random'}
					Randomly select among healthy route entries.
				{/if}
			</p>
		</div>
	</div>
</ConfigSection>
