<script lang="ts">
	/** Section 5: URL Ranking — LLM-guided URL scoring. */
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import { Link } from '@lucide/svelte';
	import type { LlmConfiguration } from '$lib/types/llmConfiguration';

	interface Props {
		llmConfig: LlmConfiguration;
	}

	let { llmConfig = $bindable() }: Props = $props();
</script>

<ConfigSection
	id="llm-url-ranking"
	title="URL Ranking"
	description="LLM-guided URL scoring drives the crawl frontier priority queue"
	number={5}
	color="indigo"
	icon={Link}
	defaultOpen={false}
>
	<div class="space-y-4">
		<div class="flex items-center justify-between mb-2">
			<div>
				<Label>Enable LLM URL Ranking</Label>
				<p class="text-xs text-muted-foreground">
					LLM scores drive the crawl frontier priority queue — best-first discovery
				</p>
			</div>
			<Switch bind:checked={llmConfig.enableLlmUrlRanking} />
		</div>
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Max Calls Per Run</Label>
				<Input type="number" bind:value={llmConfig.maxLlmUrlRankingCallsPerRun} />
			</div>
			<div class="space-y-2">
				<Label>Max Calls Per Domain</Label>
				<Input type="number" bind:value={llmConfig.maxLlmUrlRankingCallsPerDomain} />
			</div>
			<div class="space-y-2">
				<Label>URLs Per Batch</Label>
				<Input type="number" bind:value={llmConfig.llmUrlRankingBatchSize} />
			</div>
		</div>
		<div class="grid grid-cols-3 gap-4 pt-2 border-t">
			<div class="space-y-2">
				<Label>Pattern Cache Min Confidence</Label>
				<Input type="number" step="0.01" bind:value={llmConfig.urlPatternCacheMinConfidence} />
			</div>
			<div class="space-y-2">
				<Label>Pattern Cache Min Support</Label>
				<Input type="number" bind:value={llmConfig.urlPatternCacheMinSupport} />
			</div>
			<div class="space-y-2">
				<Label>Pattern Staleness (days)</Label>
				<Input type="number" bind:value={llmConfig.urlPatternStalenessDays} />
			</div>
		</div>
		<div class="flex items-center justify-between pt-2 border-t">
			<div>
				<Label>Enable URL Embedding Fast Path</Label>
				<p class="text-xs text-muted-foreground">
					K-NN embedding lookup in Qdrant as tier-1 cache (off by default)
				</p>
			</div>
			<Switch bind:checked={llmConfig.enableUrlEmbeddingFastPath} />
		</div>
	</div>
</ConfigSection>
