<script lang="ts">
	/** Section 4: per-operation timeout overrides. */
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Clock } from '@lucide/svelte';
	import type { LlmConfiguration } from '$lib/types/llmConfiguration';

	interface Props {
		llmConfig: LlmConfiguration;
	}

	let { llmConfig = $bindable() }: Props = $props();
</script>

<ConfigSection
	id="llm-operation-timeouts"
	title="Operation Timeouts"
	description="Per-operation timeout overrides (seconds)"
	number={4}
	color="indigo"
	icon={Clock}
	defaultOpen={false}
>
	<div class="space-y-4">
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Condition Analysis</Label>
				<Input type="number" bind:value={llmConfig.conditionAnalysisTimeoutSeconds} />
			</div>
			<div class="space-y-2">
				<Label>Market Prediction</Label>
				<Input type="number" bind:value={llmConfig.marketPredictionTimeoutSeconds} />
			</div>
			<div class="space-y-2">
				<Label>Negotiation Strategy</Label>
				<Input type="number" bind:value={llmConfig.negotiationStrategyTimeoutSeconds} />
			</div>
		</div>
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Authenticity Check</Label>
				<Input type="number" bind:value={llmConfig.authenticityCheckTimeoutSeconds} />
			</div>
			<div class="space-y-2">
				<Label>Natural Language Search</Label>
				<Input type="number" bind:value={llmConfig.naturalLanguageSearchTimeoutSeconds} />
			</div>
			<div class="space-y-2">
				<Label>Data Extraction</Label>
				<Input type="number" bind:value={llmConfig.dataExtractionTimeoutSeconds} />
			</div>
		</div>
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>SailboatData Extraction</Label>
				<Input type="number" bind:value={llmConfig.sailboatDataExtractionTimeoutSeconds} />
			</div>
			<div class="space-y-2">
				<Label>Enrichment Total</Label>
				<Input type="number" bind:value={llmConfig.enrichmentTotalTimeoutSeconds} />
			</div>
			<div class="space-y-2">
				<Label>Boat Research</Label>
				<Input type="number" bind:value={llmConfig.boatResearchTimeoutSeconds} />
			</div>
		</div>
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Text Generation</Label>
				<Input type="number" bind:value={llmConfig.textGenerationTimeoutSeconds} />
			</div>
			<div class="space-y-2">
				<Label>Semantic Recommendations</Label>
				<Input type="number" bind:value={llmConfig.semanticRecommendationsTimeoutSeconds} />
			</div>
			<div class="space-y-2">
				<Label>Semantic Search</Label>
				<Input type="number" bind:value={llmConfig.semanticSearchTimeoutSeconds} />
			</div>
		</div>
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Investment Analysis</Label>
				<Input type="number" bind:value={llmConfig.semanticInvestmentAnalysisTimeoutSeconds} />
			</div>
			<div class="space-y-2">
				<Label>Semantic Tracking</Label>
				<Input type="number" bind:value={llmConfig.semanticTrackingTimeoutSeconds} />
			</div>
		</div>
	</div>
</ConfigSection>
