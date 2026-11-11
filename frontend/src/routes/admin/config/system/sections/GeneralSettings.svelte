<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import * as Select from '$lib/components/ui/select';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import SubsectionHeader from '$lib/components/ui/subsection-header.svelte';
	import { Settings } from '@lucide/svelte';
	import type { SystemSettings } from '$lib/types/systemSettings';

	interface Props {
		systemSettings: SystemSettings;
		savingSystem: boolean;
		onSave: () => void;
		onReset: () => void;
	}

	let {
		systemSettings = $bindable(),
		savingSystem,
		onSave,
		onReset
	}: Props = $props();
</script>

<ConfigSection
	id="general-settings"
	title="General Settings"
	description="Application name, environment, and core settings"
	number={1}
	color="ocean"
	icon={Settings}
>
	{#snippet headerActions()}
		<Button variant="outline" onclick={onReset} disabled={savingSystem} size="sm">
			Reset
		</Button>
		<Button onclick={onSave} disabled={savingSystem} size="sm">
			{savingSystem ? 'Saving...' : 'Save'}
		</Button>
	{/snippet}

	<div class="space-y-6">
		<SubsectionHeader title="Application Identity" color="ocean" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Application Name</Label>
				<Input bind:value={systemSettings.applicationName} />
			</div>
			<div class="space-y-2">
				<Label>Environment</Label>
				<Select.Root type="single" bind:value={systemSettings.environment}>
					<Select.Trigger>
						<span>{systemSettings.environment || 'Select environment...'}</span>
					</Select.Trigger>
					<Select.Content>
						<Select.Item value="Development">Development</Select.Item>
						<Select.Item value="Production">Production</Select.Item>
						<Select.Item value="Staging">Staging</Select.Item>
					</Select.Content>
				</Select.Root>
			</div>
		</div>

		<SubsectionHeader title="Regional & Logging" color="ocean" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Default Timezone</Label>
				<Select.Root type="single" bind:value={systemSettings.timezone}>
					<Select.Trigger>
						<span>{systemSettings.timezone || 'Select timezone...'}</span>
					</Select.Trigger>
					<Select.Content>
						<Select.Item value="UTC">UTC</Select.Item>
						<Select.Item value="EST">EST</Select.Item>
						<Select.Item value="PST">PST</Select.Item>
						<Select.Item value="GMT">GMT</Select.Item>
					</Select.Content>
				</Select.Root>
			</div>
			<div class="space-y-2">
				<Label>Log Level</Label>
				<Select.Root type="single" bind:value={systemSettings.logLevel}>
					<Select.Trigger>
						<span>{systemSettings.logLevel || 'Select log level...'}</span>
					</Select.Trigger>
					<Select.Content>
						<Select.Item value="Debug">Debug</Select.Item>
						<Select.Item value="Information">Information</Select.Item>
						<Select.Item value="Warning">Warning</Select.Item>
						<Select.Item value="Error">Error</Select.Item>
					</Select.Content>
				</Select.Root>
			</div>
		</div>

		<SubsectionHeader title="Scheduling & Load Balancing" color="ocean" />
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Load Balancing Strategy</Label>
				<Select.Root type="single" bind:value={systemSettings.loadBalancingStrategy}>
					<Select.Trigger>
						<span>{systemSettings.loadBalancingStrategy || 'Select strategy...'}</span>
					</Select.Trigger>
					<Select.Content>
						<Select.Item value="RoundRobin">Round Robin</Select.Item>
						<Select.Item value="WeightedRoundRobin">Weighted Round Robin</Select.Item>
						<Select.Item value="LeastConnections">Least Connections</Select.Item>
						<Select.Item value="ResourceBased">Resource Based</Select.Item>
						<Select.Item value="Performance">Performance</Select.Item>
					</Select.Content>
				</Select.Root>
				<p class="text-xs text-muted-foreground">Strategy for distributing work across LLM servers</p>
			</div>
			<div class="space-y-2">
				<Label>Min Delay Between Scrapers (seconds)</Label>
				<Input type="number" min="0" max="300" bind:value={systemSettings.minDelayBetweenScrapersSeconds} />
				<p class="text-xs text-muted-foreground">Minimum gap between starting consecutive scrapers (anti-bot rhythm). Enforced by the global scraper concurrency gate.</p>
			</div>
		</div>
	</div>
</ConfigSection>
