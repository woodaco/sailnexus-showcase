<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import SubsectionHeader from '$lib/components/ui/subsection-header.svelte';
	import { Zap } from '@lucide/svelte';
	import type { ResilienceConfiguration } from '$lib/types/resilienceConfiguration';

	interface Props {
		resilienceConfig: ResilienceConfiguration;
		savingResilience: boolean;
		onSave: () => void;
		onReset: () => void;
	}

	let {
		resilienceConfig = $bindable(),
		savingResilience,
		onSave,
		onReset
	}: Props = $props();
</script>

<ConfigSection
	id="resilience"
	title="Resilience"
	description="Retry, circuit breaker, and bulkhead settings"
	number={6}
	color="rose"
	icon={Zap}
>
	{#snippet headerActions()}
		<Button variant="outline" onclick={onReset} disabled={savingResilience} size="sm">
			Reset
		</Button>
		<Button onclick={onSave} disabled={savingResilience} size="sm">
			{savingResilience ? 'Saving...' : 'Save'}
		</Button>
	{/snippet}

	<div class="space-y-6">
		<SubsectionHeader title="General Retry Settings" color="rose" />
		<div class="grid grid-cols-4 gap-4">
			<div class="space-y-2">
				<Label>Max Retries</Label>
				<Input type="number" bind:value={resilienceConfig.maxRetries} />
			</div>
			<div class="space-y-2">
				<Label>Base Delay (seconds)</Label>
				<Input type="number" bind:value={resilienceConfig.baseDelaySeconds} />
			</div>
			<div class="space-y-2">
				<Label>Max Delay (seconds)</Label>
				<Input type="number" bind:value={resilienceConfig.maxDelaySeconds} />
			</div>
			<div class="space-y-2">
				<Label>Timeout (seconds)</Label>
				<Input type="number" bind:value={resilienceConfig.timeoutSeconds} />
			</div>
		</div>

		<SubsectionHeader title="Circuit Breaker Settings" color="rose" />
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Failure Threshold</Label>
				<Input type="number" bind:value={resilienceConfig.circuitBreakerFailureThreshold} />
			</div>
			<div class="space-y-2">
				<Label>Duration (seconds)</Label>
				<Input type="number" bind:value={resilienceConfig.circuitBreakerDurationSeconds} />
			</div>
			<div class="flex items-center justify-between">
				<div>
					<Label>Enable Circuit Breaker</Label>
					<p class="text-xs text-muted-foreground">Enable circuit breaker pattern</p>
				</div>
				<Switch bind:checked={resilienceConfig.enableCircuitBreaker} />
			</div>
		</div>

		<SubsectionHeader title="Bulkhead Settings" color="rose" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Max Parallelization</Label>
				<Input type="number" bind:value={resilienceConfig.bulkheadMaxParallelization} />
			</div>
			<div class="space-y-2">
				<Label>Max Queuing Actions</Label>
				<Input type="number" bind:value={resilienceConfig.bulkheadMaxQueuingActions} />
			</div>
		</div>

		<SubsectionHeader title="Python Scraper Service Settings" color="rose" />
		<div class="grid grid-cols-5 gap-4">
			<div class="space-y-2">
				<Label>Max Retries</Label>
				<Input type="number" bind:value={resilienceConfig.pythonScraperMaxRetries} />
			</div>
			<div class="space-y-2">
				<Label>Base Delay (s)</Label>
				<Input type="number" bind:value={resilienceConfig.pythonScraperBaseDelay} />
			</div>
			<div class="space-y-2">
				<Label>Max Delay (s)</Label>
				<Input type="number" bind:value={resilienceConfig.pythonScraperMaxDelay} />
			</div>
			<div class="space-y-2">
				<Label>Timeout (s)</Label>
				<Input type="number" bind:value={resilienceConfig.pythonScraperTimeout} />
			</div>
			<div class="space-y-2">
				<Label>CB Duration (s)</Label>
				<Input type="number" bind:value={resilienceConfig.pythonScraperCBDuration} />
			</div>
		</div>

		{#if resilienceConfig.updatedAt}
			<div class="text-xs text-muted-foreground">
				Last updated: {new Date(resilienceConfig.updatedAt).toLocaleString()}
			</div>
		{/if}
	</div>
</ConfigSection>
