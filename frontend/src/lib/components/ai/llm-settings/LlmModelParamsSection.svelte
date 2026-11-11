<script lang="ts">
	/** Section 3: Model Parameters — token limits, temperature, token budget. */
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import SubsectionHeader from '$lib/components/ui/subsection-header.svelte';
	import TokenBudgetPanel from '$lib/components/admin/extraction/TokenBudgetPanel.svelte';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { SlidersHorizontal } from '@lucide/svelte';
	import type { LlmConfiguration } from '$lib/types/llmConfiguration';

	interface OverrideCounts {
		maxTokens: number;
		numPredict: number;
		temperature: number;
		topK: number;
		topP: number;
		contextWindow: number;
		timeout: number;
	}

	interface ActiveModelRow {
		serverId: number;
		serverName: string;
		modelName: string;
		contextWindow: number | null;
		isOverride: boolean;
		source: 'override' | 'launch' | 'global';
	}

	interface Props {
		llmConfig: LlmConfiguration;
		serverCount: number;
		overrideCounts: OverrideCounts;
		serverDetectedContextWindow: number | null;
		tokenBudgetActiveModels: ActiveModelRow[];
	}

	let {
		llmConfig = $bindable(),
		serverCount,
		overrideCounts,
		serverDetectedContextWindow,
		tokenBudgetActiveModels
	}: Props = $props();
</script>

<ConfigSection
	id="llm-model-params"
	title="Model Parameters"
	description="Token limits, temperature, and generation settings"
	number={3}
	color="indigo"
	icon={SlidersHorizontal}
>
	<div class="space-y-4">
		<SubsectionHeader title="System Defaults" color="indigo" />
		<p class="text-xs text-muted-foreground -mt-2">
			Used when a server doesn't override these values. Per-server values live in the
			<a href="?tab=local-servers" class="text-primary underline-offset-4 hover:underline">Local Servers</a>
			tab (Model Parameters → overrides).
		</p>
		{#snippet overrideBadge(n: number)}
			{#if n > 0}
				<span class="ml-1 text-[10px] font-normal text-amber-400">
					· {n}/{serverCount} servers override
				</span>
			{/if}
		{/snippet}
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Max Tokens{@render overrideBadge(overrideCounts.maxTokens)}</Label>
				<Input type="number" bind:value={llmConfig.maxTokens} />
			</div>
			<div class="space-y-2">
				<Label>Num Predict{@render overrideBadge(overrideCounts.numPredict)}</Label>
				<Input type="number" bind:value={llmConfig.numPredict} />
			</div>
		</div>
		<div class="rounded-lg border border-border/40 bg-muted/20 p-3 text-xs text-muted-foreground">
			<span class="font-medium text-foreground">Context Window Size</span> is auto-detected per
			server from its live configuration{#if serverDetectedContextWindow}
				(currently {serverDetectedContextWindow.toLocaleString()} tokens — minimum across enabled
				text-generation routes){/if}. It is not a global setting — see the Local Servers tab for each
			server's detected value.
		</div>
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Temperature{@render overrideBadge(overrideCounts.temperature)}</Label>
				<Input type="number" step="0.1" min="0" max="2" bind:value={llmConfig.temperature} />
			</div>
			<div class="space-y-2">
				<Label>Top K{@render overrideBadge(overrideCounts.topK)}</Label>
				<Input type="number" bind:value={llmConfig.topK} />
			</div>
			<div class="space-y-2">
				<Label>Top P{@render overrideBadge(overrideCounts.topP)}</Label>
				<Input type="number" step="0.05" min="0" max="1" bind:value={llmConfig.topP} />
			</div>
		</div>

		<SubsectionHeader title="Request Settings" color="indigo" />
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Default Timeout (seconds){@render overrideBadge(overrideCounts.timeout)}</Label>
				<Input type="number" bind:value={llmConfig.timeoutSeconds} />
			</div>
			<div class="space-y-2">
				<Label>Max Content Tokens (optional override)</Label>
				<Input
					type="number"
					placeholder="Auto (derived)"
					value={llmConfig.maxContentTokens ?? ''}
					oninput={(e) => {
						const raw = (e.currentTarget as HTMLInputElement).value;
						llmConfig.maxContentTokens = raw === '' ? null : Number(raw);
					}}
				/>
			</div>
		</div>

		<SubsectionHeader title="Token Budget" color="indigo" />
		<TokenBudgetPanel
			contextWindowSize={llmConfig.contextWindowSize}
			numPredict={llmConfig.numPredict}
			bind:maxContentTokens={llmConfig.maxContentTokens}
			{serverDetectedContextWindow}
			activeModels={tokenBudgetActiveModels}
		/>
	</div>
</ConfigSection>
