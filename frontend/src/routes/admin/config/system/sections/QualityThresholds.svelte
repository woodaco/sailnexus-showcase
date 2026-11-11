<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import SubsectionHeader from '$lib/components/ui/subsection-header.svelte';
	import { ShieldCheck } from '@lucide/svelte';
	import type { QualityThresholdsConfiguration } from '$lib/types/qualityThresholdsConfiguration';

	interface Props {
		qualityThresholdsConfig: QualityThresholdsConfiguration;
		savingQualityThresholds: boolean;
		onSave: () => void;
		onReset: () => void;
	}

	let {
		qualityThresholdsConfig = $bindable(),
		savingQualityThresholds,
		onSave,
		onReset
	}: Props = $props();
</script>

<ConfigSection
	id="quality-thresholds"
	title="Quality Thresholds"
	description="Data quality and validation thresholds"
	number={5}
	color="amber"
	icon={ShieldCheck}
>
	{#snippet headerActions()}
		<Button variant="outline" onclick={onReset} disabled={savingQualityThresholds} size="sm">
			Reset
		</Button>
		<Button onclick={onSave} disabled={savingQualityThresholds} size="sm">
			{savingQualityThresholds ? 'Saving...' : 'Save'}
		</Button>
	{/snippet}

	<div class="space-y-6">
		<SubsectionHeader title="Quality Thresholds" color="amber" />
		<div class="grid grid-cols-4 gap-4">
			<div class="space-y-2">
				<Label>Sailboat Quality Threshold</Label>
				<Input type="number" step="0.1" min="0" max="1" bind:value={qualityThresholdsConfig.sailboatQualityThreshold} />
			</div>
			<div class="space-y-2">
				<Label>General Quality Threshold</Label>
				<Input type="number" step="0.1" min="0" max="1" bind:value={qualityThresholdsConfig.generalQualityThreshold} />
			</div>
			<div class="space-y-2">
				<Label>Boat Listing Threshold</Label>
				<Input type="number" step="0.1" min="0" max="1" bind:value={qualityThresholdsConfig.boatListingThreshold} />
			</div>
			<div class="space-y-2">
				<Label>Yacht Listing Threshold</Label>
				<Input type="number" step="0.1" min="0" max="1" bind:value={qualityThresholdsConfig.yachtListingThreshold} />
			</div>
		</div>

		<SubsectionHeader title="Confidence Thresholds" color="amber" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Min Confidence Score</Label>
				<Input type="number" step="0.1" min="0" max="1" bind:value={qualityThresholdsConfig.minConfidenceScore} />
			</div>
			<div class="space-y-2">
				<Label>Confidence Validity Threshold</Label>
				<Input type="number" step="0.1" min="0" max="1" bind:value={qualityThresholdsConfig.confidenceValidityThreshold} />
			</div>
		</div>

		<SubsectionHeader title="Success Rate Thresholds" color="amber" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Success Rate Threshold</Label>
				<Input type="number" step="0.1" min="0" max="1" bind:value={qualityThresholdsConfig.successRateThreshold} />
			</div>
			<div class="space-y-2">
				<Label>Field Success Rate Threshold</Label>
				<Input type="number" step="0.1" min="0" max="1" bind:value={qualityThresholdsConfig.fieldSuccessRateThreshold} />
			</div>
		</div>

		<SubsectionHeader title="Year Validation" color="amber" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Minimum Year</Label>
				<Input type="number" min="1800" max="2100" bind:value={qualityThresholdsConfig.minimumYear} />
				<p class="text-xs text-muted-foreground">Earliest valid year for boat listings</p>
			</div>
			<div class="space-y-2">
				<Label>Maximum Year</Label>
				<Input type="number" min="1900" max="2100" bind:value={qualityThresholdsConfig.maximumYear} />
				<p class="text-xs text-muted-foreground">Latest valid year for boat listings</p>
			</div>
		</div>

		<SubsectionHeader title="Price Validation" color="amber" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Min Price ($)</Label>
				<Input type="number" min="0" bind:value={qualityThresholdsConfig.minPrice} />
				<p class="text-xs text-muted-foreground">Minimum valid price (listings below are flagged)</p>
			</div>
			<div class="space-y-2">
				<Label>Max Price ($)</Label>
				<Input type="number" min="0" bind:value={qualityThresholdsConfig.maxPrice} />
				<p class="text-xs text-muted-foreground">Maximum valid price (listings above are flagged)</p>
			</div>
		</div>

		<SubsectionHeader title="Length Validation (feet)" color="amber" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Min Length (feet)</Label>
				<Input type="number" min="0" max="1000" bind:value={qualityThresholdsConfig.minLength} />
				<p class="text-xs text-muted-foreground">Minimum valid length in feet</p>
			</div>
			<div class="space-y-2">
				<Label>Max Length (feet)</Label>
				<Input type="number" min="0" max="1000" bind:value={qualityThresholdsConfig.maxLength} />
				<p class="text-xs text-muted-foreground">Maximum valid length in feet</p>
			</div>
		</div>

		<SubsectionHeader title="Required Fields" color="amber" />
		<div class="space-y-2">
			<Label>Required Fields (JSON array)</Label>
			<Input bind:value={qualityThresholdsConfig.requiredFields} placeholder='["title", "price"]' />
			<p class="text-xs text-muted-foreground">JSON array of field names that must be present</p>
		</div>

		{#if qualityThresholdsConfig.updatedAt}
			<div class="text-xs text-muted-foreground">
				Last updated: {new Date(qualityThresholdsConfig.updatedAt).toLocaleString()}
			</div>
		{/if}
	</div>
</ConfigSection>
