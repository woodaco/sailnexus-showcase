<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Switch } from '$lib/components/ui/switch';
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription } from '$lib/components/ui/dialog';
	import type { CreateLlmServerRequest } from '$lib/types/llmServer';

	interface Props {
		open: boolean;
		newServer: CreateLlmServerRequest;
		loading: boolean;
		onCancel: () => void;
		onCreate: () => void;
	}

	let { open = $bindable(), newServer = $bindable(), loading, onCancel, onCreate }: Props = $props();
</script>

<Dialog bind:open>
	<DialogContent class="max-w-lg">
		<DialogHeader>
			<DialogTitle>Add Local LLM Server</DialogTitle>
			<DialogDescription>Configure a new local LLM server (any OpenAI-compatible server).</DialogDescription>
		</DialogHeader>
		<div class="space-y-4 py-4">
			<div class="space-y-2">
				<Label for="name">Server Name</Label>
				<Input id="name" bind:value={newServer.name} placeholder="e.g., My Local LLM" />
			</div>
			<div class="space-y-2">
				<Label for="url">Server URL</Label>
				<Input id="url" bind:value={newServer.url} placeholder="http://localhost:11434" />
				<p class="text-xs text-muted-foreground">The base URL of the LLM API endpoint</p>
			</div>
			<div class="space-y-2">
				<Label for="serverType">Server Type</Label>
				<select
					id="serverType"
					class="flex h-9 w-full rounded-md border border-input bg-transparent px-3 py-1 text-sm shadow-sm transition-colors focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
					bind:value={newServer.serverType}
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
					<Label for="priority">Priority</Label>
					<Input id="priority" type="number" min="1" max="10" bind:value={newServer.priority} />
					<p class="text-xs text-muted-foreground">Lower = higher priority</p>
				</div>
				<div class="space-y-2">
					<Label for="weight">Weight</Label>
					<Input id="weight" type="number" min="1" max="1000" bind:value={newServer.weight} />
					<p class="text-xs text-muted-foreground">Load balancing weight</p>
				</div>
				<div class="space-y-2">
					<Label for="maxConcurrent">Max Concurrent</Label>
					<Input id="maxConcurrent" type="number" min="1" max="100" bind:value={newServer.maxConcurrentRequests} />
					<p class="text-xs text-muted-foreground">Max parallel requests</p>
				</div>
			</div>
			<div class="flex items-center justify-between">
				<div>
					<Label for="enabled">Enabled</Label>
					<p class="text-xs text-muted-foreground">Server will receive requests when enabled</p>
				</div>
				<Switch id="enabled" bind:checked={newServer.isEnabled} />
			</div>
			<div class="space-y-2">
				<Label for="tags">Tags</Label>
				<Input id="tags" bind:value={newServer.tags} placeholder="gpu, high-memory, local" />
				<p class="text-xs text-muted-foreground">Comma-separated tags for organization</p>
			</div>
			<div class="space-y-2">
				<Label for="notes">Notes</Label>
				<Textarea id="notes" bind:value={newServer.notes} placeholder="Additional notes about this server..." rows={3} />
			</div>
		</div>
		<DialogFooter>
			<Button variant="outline" onclick={onCancel}>Cancel</Button>
			<Button onclick={onCreate} disabled={!newServer.name || !newServer.url || loading}>
				{loading ? 'Creating...' : 'Create Server'}
			</Button>
		</DialogFooter>
	</DialogContent>
</Dialog>
