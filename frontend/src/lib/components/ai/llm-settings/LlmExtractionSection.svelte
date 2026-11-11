<script lang="ts">
	/** Section 6: Extraction Behavior — retries, circuit breaker, pattern cache. */
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Cog } from '@lucide/svelte';
	import type { LlmConfiguration } from '$lib/types/llmConfiguration';

	interface Props {
		llmConfig: LlmConfiguration;
	}

	let { llmConfig = $bindable() }: Props = $props();
</script>

<ConfigSection
	id="llm-extraction"
	title="Extraction Behavior"
	description="Retry logic, circuit breaker, and pattern caching for LLM extraction"
	number={6}
	color="indigo"
	icon={Cog}
	defaultOpen={false}
>
	<div class="space-y-4">
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Max Retries</Label>
				<Input type="number" min="0" max="10" bind:value={llmConfig.extractionMaxRetries} />
			</div>
			<div class="space-y-2">
				<Label>Retry Delay (seconds)</Label>
				<Input type="number" min="0" bind:value={llmConfig.extractionRetryDelaySeconds} />
			</div>
			<div class="space-y-2">
				<Label>Base Confidence</Label>
				<Input type="number" step="0.05" min="0" max="1" bind:value={llmConfig.extractionBaseConfidence} />
			</div>
		</div>
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>CB Failure Threshold</Label>
				<Input type="number" min="1" bind:value={llmConfig.extractionCircuitBreakerFailureThreshold} />
			</div>
			<div class="space-y-2">
				<Label>CB Recovery (seconds)</Label>
				<Input type="number" min="1" bind:value={llmConfig.extractionCircuitBreakerRecoverySeconds} />
			</div>
			<div class="space-y-2">
				<Label>CB Success Threshold</Label>
				<Input type="number" min="1" bind:value={llmConfig.extractionCircuitBreakerSuccessThreshold} />
			</div>
		</div>
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Pattern Cache TTL (seconds)</Label>
				<Input type="number" min="0" bind:value={llmConfig.extractionPatternCacheTtlSeconds} />
			</div>
			<div class="space-y-2">
				<Label>Pattern Cache Max Entries</Label>
				<Input type="number" min="1" bind:value={llmConfig.extractionPatternCacheMaxEntries} />
			</div>
			<div class="space-y-2">
				<Label>Pattern Min Similarity</Label>
				<Input type="number" step="0.05" min="0" max="1" bind:value={llmConfig.extractionPatternMinSimilarity} />
			</div>
		</div>
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>SailboatData Quality Threshold</Label>
				<Input type="number" step="0.05" min="0" max="1" bind:value={llmConfig.sailboatDataQualityThreshold} />
			</div>
		</div>
	</div>
</ConfigSection>
