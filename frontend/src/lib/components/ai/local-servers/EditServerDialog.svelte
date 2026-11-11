<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Switch } from '$lib/components/ui/switch';
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription } from '$lib/components/ui/dialog';
	import type { LlmServer, UpdateLlmServerRequest } from '$lib/types/llmServer';
	import type { LlmConfiguration } from '$lib/types/llmConfiguration';
	import OverrideNumber from '../overrides/OverrideNumber.svelte';

	interface Props {
		open: boolean;
		editServer: UpdateLlmServerRequest & { id: number };
		selectedServer: LlmServer | null;
		llmConfig: LlmConfiguration | null;
		loading: boolean;
		onCancel: () => void;
		onSave: () => void;
	}

	let {
		open = $bindable(),
		editServer = $bindable(),
		selectedServer,
		llmConfig,
		loading,
		onCancel,
		onSave
	}: Props = $props();
</script>

<Dialog bind:open>
	<DialogContent class="max-w-3xl max-h-[90vh] overflow-y-auto">
		<DialogHeader>
			<DialogTitle>Edit LLM Server</DialogTitle>
			<DialogDescription>Update server configuration.</DialogDescription>
		</DialogHeader>
		<div class="space-y-4 py-4">
			<div class="space-y-2">
				<Label for="edit-name">Server Name</Label>
				<Input id="edit-name" bind:value={editServer.name} placeholder="e.g., LLM Server 1" />
			</div>
			<div class="space-y-2">
				<Label for="edit-url">Server URL</Label>
				<Input id="edit-url" bind:value={editServer.url} placeholder="http://localhost:11434" />
			</div>
			<div class="space-y-2">
				<Label for="edit-serverType">Server Type</Label>
				<select
					id="edit-serverType"
					class="flex h-9 w-full rounded-md border border-input bg-transparent px-3 py-1 text-sm shadow-sm transition-colors focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
					bind:value={editServer.serverType}
				>
					<option value="OpenAICompatible">OpenAI Compatible (default)</option>
					<option value="Ollama">Ollama</option>
					<option value="LMStudio">LM Studio</option>
					<option value="VLLM">vLLM</option>
				</select>
				<p class="text-xs text-muted-foreground">Determines API payload format (Ollama uses options dict)</p>
			</div>
			<div class="grid grid-cols-3 gap-4">
				<div class="space-y-2">
					<Label for="edit-priority">Priority</Label>
					<Input id="edit-priority" type="number" min="1" max="100" bind:value={editServer.priority} />
					<p class="text-xs text-muted-foreground">Lower = higher priority (1-100)</p>
				</div>
				<div class="space-y-2">
					<Label for="edit-weight">Weight</Label>
					<Input id="edit-weight" type="number" min="1" max="1000" bind:value={editServer.weight} />
				</div>
				<div class="space-y-2">
					<Label for="edit-maxConcurrent">Max Concurrent</Label>
					<Input id="edit-maxConcurrent" type="number" min="1" max="100" bind:value={editServer.maxConcurrentRequests} />
				</div>
			</div>
			<div class="flex items-center justify-between">
				<div>
					<Label for="edit-enabled">Enabled</Label>
					<p class="text-xs text-muted-foreground">Server will receive requests when enabled</p>
				</div>
				<Switch id="edit-enabled" bind:checked={editServer.isEnabled} />
			</div>
			<div class="space-y-2">
				<Label for="edit-tags">Tags</Label>
				<Input id="edit-tags" bind:value={editServer.tags} placeholder="gpu, high-memory, local" />
			</div>
			<div class="space-y-2">
				<Label for="edit-notes">Notes</Label>
				<Textarea id="edit-notes" bind:value={editServer.notes} placeholder="Additional notes about this server..." rows={3} />
			</div>

			<div class="pt-4 border-t border-border/40 space-y-5">
				<section class="space-y-2">
					<h4 class="text-sm font-semibold">Capabilities</h4>
					<div class="rounded-lg border border-border/40 bg-muted/20 p-3 space-y-2">
						<div class="flex items-baseline justify-between gap-3">
							<div>
								<span class="text-xs font-medium text-foreground">{editServer.serverType}</span>
								<p class="text-[11px] text-muted-foreground mt-0.5">
									{#if editServer.serverType === 'Ollama'}
										Accepts per-request context window, sampling params, and output length.
									{:else}
										Context window is fixed at server launch. Sampling and output length are still tunable per-request.
									{/if}
								</p>
							</div>
						</div>
						<div class="flex items-baseline gap-2 text-xs">
							{#if editServer.serverType === 'Ollama'}
								<span class="text-muted-foreground">Context:</span>
								<span class="font-medium">Per-request</span>
								<span class="text-[10px] text-muted-foreground/70">— set per model via the Tune panel</span>
							{:else if selectedServer?.detectedContextWindow}
								<span class="text-muted-foreground">Launch context:</span>
								<span class="font-medium tabular-nums">{selectedServer.detectedContextWindow.toLocaleString()}</span>
								{#if selectedServer.contextWindowSource}
									<span class="text-[10px] text-muted-foreground/70">({selectedServer.contextWindowSource})</span>
								{/if}
							{:else}
								<span class="text-muted-foreground">Launch context:</span>
								<span class="text-muted-foreground/70 italic">not detected yet</span>
								<span class="text-[10px] text-muted-foreground/60">— health monitor probes <code class="text-[10px]">/props</code> every 30s</span>
							{/if}
						</div>
					</div>
				</section>

				<section class="space-y-3">
					<h4 class="text-sm font-semibold">Server Timeout</h4>
					<p class="text-xs text-muted-foreground -mt-1">
						Network / hardware latency is the only knob that's genuinely server-scoped. Model tuning
						(context window, temperature, sampling, token caps) lives on each model row below — open
						a model's <span class="font-medium">Tune</span> panel to edit.
					</p>

					<OverrideNumber
						label="Timeout (s)"
						min={1}
						max={3600}
						globalDefault={llmConfig?.timeoutSeconds ?? null}
						bind:value={editServer.timeoutSecondsOverride}
					/>
				</section>
			</div>
		</div>
		<DialogFooter>
			<Button variant="outline" onclick={onCancel}>Cancel</Button>
			<Button
				type="button"
				onclick={(e: MouseEvent) => {
					e.preventDefault();
					e.stopPropagation();
					onSave();
				}}
				disabled={!editServer.name || !editServer.url || loading}
			>
				{loading ? 'Saving...' : 'Save Changes'}
			</Button>
		</DialogFooter>
	</DialogContent>
</Dialog>
