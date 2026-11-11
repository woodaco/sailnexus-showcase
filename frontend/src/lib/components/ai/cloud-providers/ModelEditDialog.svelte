<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Switch } from '$lib/components/ui/switch';
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription } from '$lib/components/ui/dialog';
	import type { UpsertLlmProviderModelRequest } from '$lib/types/llmProvider';
	import { parseCapabilities } from '$lib/types/llmProvider';

	interface Props {
		open: boolean;
		editingModel: UpsertLlmProviderModelRequest;
		editingExisting: boolean;
		savingModelId: string | null;
		onCancel: () => void;
		onSave: () => void;
	}

	let { open = $bindable(), editingModel = $bindable(), editingExisting, savingModelId, onCancel, onSave }: Props = $props();

	const CAPABILITY_OPTIONS = ['Text', 'Vision', 'Embeddings', 'FunctionCalling', 'JsonMode', 'Streaming'];

	function getEditingCapabilities(): string[] {
		return parseCapabilities(editingModel.capabilities || '');
	}

	function toggleCapability(cap: string) {
		const caps = getEditingCapabilities();
		const idx = caps.indexOf(cap);
		if (idx >= 0) {
			caps.splice(idx, 1);
		} else {
			caps.push(cap);
		}
		editingModel.capabilities = caps.join(',');
	}

	function hasEditingCapability(cap: string): boolean {
		return getEditingCapabilities().includes(cap);
	}
</script>

<Dialog bind:open>
	<DialogContent class="max-w-lg max-h-[90vh] overflow-y-auto">
		<DialogHeader>
			<DialogTitle>{editingExisting ? 'Edit Model' : 'Add Model'}</DialogTitle>
			<DialogDescription>
				{editingExisting ? 'Update model configuration.' : 'Register a new model for this provider.'}
			</DialogDescription>
		</DialogHeader>
		<div class="space-y-4 py-4">
			<div class="space-y-2">
				<Label for="model-id">Model ID</Label>
				<Input id="model-id" bind:value={editingModel.modelId} placeholder="e.g., gpt-4o" disabled={editingExisting} />
				<p class="text-xs text-muted-foreground">The exact model identifier used in API calls</p>
			</div>

			<div class="space-y-2">
				<Label for="model-display-name">Display Name</Label>
				<Input id="model-display-name" bind:value={editingModel.displayName} placeholder="e.g., GPT-4o" />
			</div>

			<div class="space-y-2">
				<Label>Capabilities</Label>
				<div class="flex flex-wrap gap-2">
					{#each CAPABILITY_OPTIONS as cap}
						<label class="inline-flex items-center gap-1.5 cursor-pointer">
							<input
								type="checkbox"
								checked={hasEditingCapability(cap)}
								onchange={() => toggleCapability(cap)}
								class="rounded"
							/>
							<span class="text-sm">{cap}</span>
						</label>
					{/each}
				</div>
			</div>

			<div class="grid grid-cols-2 gap-4">
				<div class="space-y-2">
					<Label for="model-context">Context Window</Label>
					<Input id="model-context" type="number" bind:value={editingModel.contextWindowSize} placeholder="128000" />
				</div>
				<div class="space-y-2">
					<Label for="model-max-output">Max Output Tokens</Label>
					<Input id="model-max-output" type="number" bind:value={editingModel.maxOutputTokens} placeholder="4096" />
				</div>
			</div>

			<div class="grid grid-cols-2 gap-4">
				<div class="space-y-2">
					<Label for="model-input-cost">Input Cost ($/1k)</Label>
					<Input id="model-input-cost" type="number" step="0.0001" bind:value={editingModel.inputCostPer1k} placeholder="0.0025" />
				</div>
				<div class="space-y-2">
					<Label for="model-output-cost">Output Cost ($/1k)</Label>
					<Input id="model-output-cost" type="number" step="0.0001" bind:value={editingModel.outputCostPer1k} placeholder="0.01" />
				</div>
			</div>

			{#if hasEditingCapability('Embeddings')}
				<div class="space-y-2">
					<Label for="model-embed-dim">Embedding Dimension</Label>
					<Input id="model-embed-dim" type="number" bind:value={editingModel.embeddingDimension} placeholder="3072" />
				</div>
			{/if}

			<div class="space-y-3 pt-4 border-t">
				<Label>Default Roles</Label>
				<div class="grid grid-cols-3 gap-4">
					<div class="flex items-center gap-2">
						<Switch id="model-default-text" bind:checked={editingModel.isDefaultText} />
						<Label for="model-default-text" class="text-sm">Default Text</Label>
					</div>
					<div class="flex items-center gap-2">
						<Switch id="model-default-vision" bind:checked={editingModel.isDefaultVision} />
						<Label for="model-default-vision" class="text-sm">Default Vision</Label>
					</div>
					<div class="flex items-center gap-2">
						<Switch id="model-default-embed" bind:checked={editingModel.isDefaultEmbedding} />
						<Label for="model-default-embed" class="text-sm">Default Embed</Label>
					</div>
				</div>
				<div class="grid grid-cols-2 gap-4 pt-2">
					<div class="space-y-2">
						<Label for="model-priority">Priority</Label>
						<Input id="model-priority" type="number" bind:value={editingModel.priority} min={1} max={100} />
						<p class="text-xs text-muted-foreground">Lower = higher priority</p>
					</div>
				</div>
			</div>

			<div class="flex items-center gap-2 pt-2">
				<Switch id="model-enabled" bind:checked={editingModel.isEnabled} />
				<Label for="model-enabled">Enabled</Label>
			</div>

			<div class="space-y-2">
				<Label for="model-notes">Notes</Label>
				<Textarea id="model-notes" bind:value={editingModel.notes} placeholder="Additional notes..." rows={2} />
			</div>
		</div>
		<DialogFooter>
			<Button variant="outline" onclick={onCancel}>Cancel</Button>
			<Button onclick={onSave} disabled={!editingModel.modelId || !editingModel.displayName || savingModelId !== null}>
				{savingModelId ? 'Saving...' : editingExisting ? 'Save Changes' : 'Add Model'}
			</Button>
		</DialogFooter>
	</DialogContent>
</Dialog>
