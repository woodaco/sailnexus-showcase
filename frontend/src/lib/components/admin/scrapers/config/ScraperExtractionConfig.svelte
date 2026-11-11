<script lang="ts">
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Button } from '$lib/components/ui';
	import { Slider } from '$lib/components/ui/slider';
	import { Brain, Cpu, Code, FileJson, Plus, Minus } from '@lucide/svelte';

	import type { ScraperConfiguration } from '$lib/types/scraper';

	let {
		config,
		cssSelectors,
		xpathSelectors,
		temperatureValue,
		onAddToArray,
		onRemoveFromArray,
		onSyncArrays,
		LLM_BASE_URL
	}: {
		config: ScraperConfiguration;
		cssSelectors: string[][];
		xpathSelectors: string[][];
		temperatureValue: number[];
		onAddToArray: (arrayName: 'cssSelectors' | 'xpathSelectors') => void;
		onRemoveFromArray: (arrayName: 'cssSelectors' | 'xpathSelectors', index: number) => void;
		onSyncArrays: () => void;
		LLM_BASE_URL: string;
	} = $props();
</script>

<div class="space-y-6">
	<!-- LLM Configuration -->
	<div class="space-y-4">
		<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
			<Brain class="w-5 h-5" />
			<span>LLM Configuration</span>
		</h3>

		<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
			<div class="space-y-4">
				<div>
					<Label class="text-sm font-medium flex items-center space-x-2">
						<Cpu class="w-4 h-4 text-ocean-400" />
						<span>Provider</span>
					</Label>
					<Input
						bind:value={config.config!.extraction_strategy.provider}
						placeholder="local/granite3.3:8b"
						class="border-ocean-600/50 focus:border-ocean-400 mt-2"
					/>
				</div>

				<div>
					<Label class="text-sm font-medium">Model</Label>
					<Input
						bind:value={config.config!.extraction_strategy.model}
						placeholder="granite3.3:8b"
						class="border-ocean-600/50 focus:border-ocean-400 mt-2"
					/>
				</div>
			</div>

			<div class="space-y-4">
				<div>
					<Label class="text-sm font-medium">Base URL</Label>
					<Input
						bind:value={config.config!.extraction_strategy.base_url}
						placeholder={LLM_BASE_URL}
						class="border-ocean-600/50 focus:border-ocean-400 mt-2"
					/>
				</div>

				<div>
					<div class="flex items-center justify-between mb-2">
						<Label class="text-sm font-medium">Temperature</Label>
						<span class="text-xs text-muted-foreground">{temperatureValue[0]}</span>
					</div>
					<Slider
						type="single"
						value={temperatureValue[0]}
						onValueChange={(v: number) => {temperatureValue[0] = v; onSyncArrays();}}
						min={0.0}
						max={2.0}
						step={0.1}
						class="w-full"
					/>
				</div>
			</div>
		</div>

		<div>
			<Label class="text-sm font-medium">LLM Instruction</Label>
			<Textarea
				bind:value={config.config!.extraction_strategy.instruction}
				placeholder="Extract boat listings with all details according to the provided schema."
				rows={3}
				class="border-ocean-600/50 focus:border-ocean-400 mt-2 resize-none"
			/>
		</div>
	</div>

	<!-- CSS Selectors -->
	<div class="space-y-4">
		<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
			<Code class="w-5 h-5" />
			<span>CSS Selectors</span>
		</h3>

		<div class="space-y-2">
			<div class="flex items-center justify-between">
				<Label class="text-sm font-medium text-cyan-400">CSS Selectors (Key: Selector)</Label>
				<Button
					variant="outline"
					size="sm"
					onclick={() => onAddToArray('cssSelectors')}
					aria-label="Add CSS selector"
					class="border-cyan-400/50 hover:border-cyan-400 text-cyan-400"
				>
					<Plus class="w-4 h-4" />
				</Button>
			</div>
			<div class="space-y-2 max-h-64 overflow-y-auto">
				{#each cssSelectors as _pair, index}
					<div class="grid grid-cols-5 gap-2">
						<Input
							bind:value={cssSelectors[index][0]}
							placeholder="Field name"
							class="border-ocean-600/50 focus:border-ocean-400 col-span-2"
							onblur={() => onSyncArrays()}
						/>
						<Input
							bind:value={cssSelectors[index][1]}
							placeholder="CSS selector"
							class="border-ocean-600/50 focus:border-ocean-400 col-span-2"
							onblur={() => onSyncArrays()}
						/>
						<Button
							variant="outline"
							size="sm"
							onclick={() => onRemoveFromArray('cssSelectors', index)}
							aria-label="Remove CSS selector"
							class="border-red-400/50 hover:border-red-400 text-red-400"
						>
							<Minus class="w-4 h-4" />
						</Button>
					</div>
				{/each}
			</div>
		</div>
	</div>

	<!-- XPath Selectors -->
	<div class="space-y-4">
		<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
			<FileJson class="w-5 h-5" />
			<span>XPath Selectors</span>
		</h3>

		<div class="space-y-2">
			<div class="flex items-center justify-between">
				<Label class="text-sm font-medium text-purple-400">XPath Selectors (Key: XPath)</Label>
				<Button
					variant="outline"
					size="sm"
					onclick={() => onAddToArray('xpathSelectors')}
					aria-label="Add XPath selector"
					class="border-purple-400/50 hover:border-purple-400 text-purple-400"
				>
					<Plus class="w-4 h-4" />
				</Button>
			</div>
			<div class="space-y-2 max-h-64 overflow-y-auto">
				{#each xpathSelectors as _pair, index}
					<div class="grid grid-cols-5 gap-2">
						<Input
							bind:value={xpathSelectors[index][0]}
							placeholder="Field name"
							class="border-ocean-600/50 focus:border-ocean-400 col-span-2"
							onblur={() => onSyncArrays()}
						/>
						<Input
							bind:value={xpathSelectors[index][1]}
							placeholder="XPath expression"
							class="border-ocean-600/50 focus:border-ocean-400 col-span-2"
							onblur={() => onSyncArrays()}
						/>
						<Button
							variant="outline"
							size="sm"
							onclick={() => onRemoveFromArray('xpathSelectors', index)}
							aria-label="Remove XPath selector"
							class="border-red-400/50 hover:border-red-400 text-red-400"
						>
							<Minus class="w-4 h-4" />
						</Button>
					</div>
				{/each}
			</div>
		</div>
	</div>
</div>
