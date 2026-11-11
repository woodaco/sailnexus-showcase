<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import SubsectionHeader from '$lib/components/ui/subsection-header.svelte';
	import { Bug } from '@lucide/svelte';
	import type { SystemSettings } from '$lib/types/systemSettings';

	interface GateStatus {
		maxPermits: number;
		availablePermits: number;
		inUseCount: number;
	}

	interface Props {
		systemSettings: SystemSettings;
		savingSystem: boolean;
		gateStatus: GateStatus | null;
		onSave: () => void;
	}

	let {
		systemSettings = $bindable(),
		savingSystem,
		gateStatus,
		onSave
	}: Props = $props();
</script>

<ConfigSection
	id="debugging"
	title="Debugging"
	description="Basic scraper behavior and retry settings"
	number={2}
	color="aqua"
	icon={Bug}
>
	{#snippet headerActions()}
		<Button onclick={onSave} disabled={savingSystem} size="sm">
			{savingSystem ? 'Saving...' : 'Save'}
		</Button>
	{/snippet}

	<div class="space-y-4">
		<SubsectionHeader title="Scraper Defaults" color="aqua" />
		{#if gateStatus}
			<div class="flex items-center gap-2 text-xs text-muted-foreground">
				<div class="w-2 h-2 rounded-full {gateStatus.inUseCount >= gateStatus.maxPermits ? 'bg-amber-500' : gateStatus.inUseCount > 0 ? 'bg-emerald-500 animate-pulse' : 'bg-muted-foreground/40'}"></div>
				<span>{gateStatus.inUseCount} of {gateStatus.maxPermits} scraper slots in use</span>
			</div>
		{/if}
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Max Concurrent Scrapers</Label>
				<Input type="number" min={1} max={20} bind:value={systemSettings.maxConcurrentScrapers} />
			</div>
			<div class="space-y-2">
				<Label>Default Timeout (seconds)</Label>
				<Input type="number" min={30} max={1800} bind:value={systemSettings.defaultTimeout} />
			</div>
			<div class="space-y-2">
				<Label>Retry Attempts</Label>
				<Input type="number" min={0} max={10} bind:value={systemSettings.retryAttempts} />
			</div>
		</div>
		<p class="text-xs text-muted-foreground">Changes apply immediately. No restart required.</p>
	</div>
</ConfigSection>
