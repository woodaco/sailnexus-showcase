<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Switch } from '$lib/components/ui/switch';
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription } from '$lib/components/ui/dialog';
	import * as Collapsible from '$lib/components/ui/collapsible';
	import { ChevronDown, Settings2 } from '@lucide/svelte';
	import type { LlmProvider, UpdateLlmProviderRequest } from '$lib/types/llmProvider';
	import { getExpectedEnvVar } from './modelInference';

	interface Props {
		open: boolean;
		editProvider: UpdateLlmProviderRequest & { id: number };
		selectedProvider: LlmProvider | null;
		loading: boolean;
		onCancel: () => void;
		onSave: () => void;
	}

	let { open = $bindable(), editProvider = $bindable(), selectedProvider, loading, onCancel, onSave }: Props = $props();
</script>

<Dialog bind:open>
	<DialogContent class="max-w-lg max-h-[90vh] overflow-y-auto">
		<DialogHeader>
			<DialogTitle>Edit LLM Provider</DialogTitle>
			<DialogDescription>Update provider configuration. Leave API key empty to keep current value.</DialogDescription>
		</DialogHeader>
		<div class="space-y-4 py-4">
			<div class="space-y-2">
				<Label for="edit-name">Provider Name</Label>
				<Input id="edit-name" bind:value={editProvider.name} placeholder="e.g., My OpenAI" />
			</div>

			<div class="space-y-2">
				<Label for="edit-baseUrl">Base URL</Label>
				<Input id="edit-baseUrl" bind:value={editProvider.baseUrl} placeholder="https://api.openai.com/v1" />
			</div>

			{#if selectedProvider?.providerType !== 'Local'}
				<div class="p-3 rounded-lg {selectedProvider?.hasApiKey ? 'bg-green-50 dark:bg-green-900/20 border border-green-200 dark:border-green-800' : 'bg-yellow-50 dark:bg-yellow-900/20 border border-yellow-200 dark:border-yellow-800'}">
					{#if selectedProvider?.hasApiKey}
						<p class="text-sm text-green-800 dark:text-green-200">
							<strong>API Key:</strong> Configured via environment variable
						</p>
					{:else}
						<p class="text-sm text-yellow-800 dark:text-yellow-200">
							<strong>API Key:</strong> Set <code class="bg-yellow-100 dark:bg-yellow-900 px-1 rounded">{getExpectedEnvVar(selectedProvider?.providerType || '')}</code> in your <code class="bg-yellow-100 dark:bg-yellow-900 px-1 rounded">.env</code> file.
						</p>
					{/if}
					<p class="text-xs text-muted-foreground mt-1">
						Secrets are stored securely in environment variables, not in the database.
					</p>
				</div>
			{/if}

			{#if selectedProvider?.providerType === 'AzureOpenAI'}
				<div class="space-y-2">
					<Label for="edit-azureDeploymentName">Deployment Name</Label>
					<Input id="edit-azureDeploymentName" bind:value={editProvider.azureDeploymentName} placeholder="gpt-4" />
				</div>
				<div class="space-y-2">
					<Label for="edit-azureApiVersion">API Version</Label>
					<Input id="edit-azureApiVersion" bind:value={editProvider.azureApiVersion} placeholder="2024-02-01" />
				</div>
			{/if}

			{#if selectedProvider?.providerType === 'OpenAI'}
				<div class="space-y-2">
					<Label for="edit-organizationId">Organization ID (optional)</Label>
					<Input id="edit-organizationId" bind:value={editProvider.organizationId} placeholder="org-..." />
				</div>
			{/if}

			<div class="grid grid-cols-2 gap-4">
				<div class="space-y-2">
					<Label for="edit-priority">Priority</Label>
					<Input id="edit-priority" type="number" bind:value={editProvider.priority} min="1" max="100" />
				</div>
				<div class="space-y-2">
					<Label for="edit-timeoutSeconds">Timeout (seconds)</Label>
					<Input id="edit-timeoutSeconds" type="number" bind:value={editProvider.timeoutSeconds} min="10" max="600" />
				</div>
			</div>

			<Collapsible.Root>
				<Collapsible.Trigger class="flex items-center gap-2 text-sm font-medium hover:text-primary transition-colors">
					<ChevronDown class="h-4 w-4" />
					<Settings2 class="h-4 w-4" />
					Advanced Settings
				</Collapsible.Trigger>
				<Collapsible.Content class="space-y-4 pt-4">
					<div class="grid grid-cols-2 gap-4">
						<div class="space-y-2">
							<Label for="edit-maxRetries">Max Retries</Label>
							<Input id="edit-maxRetries" type="number" bind:value={editProvider.maxRetries} min="0" max="10" />
						</div>
						<div class="space-y-2">
							<Label for="edit-defaultModelId">Default Model ID</Label>
							<Input id="edit-defaultModelId" bind:value={editProvider.defaultModelId} placeholder="gpt-4o" />
						</div>
					</div>
					<div class="grid grid-cols-2 gap-4">
						<div class="space-y-2">
							<Label for="edit-rateLimitRpm">Rate Limit (RPM)</Label>
							<Input id="edit-rateLimitRpm" type="number" bind:value={editProvider.rateLimitRequestsPerMinute} placeholder="500" />
						</div>
						<div class="space-y-2">
							<Label for="edit-rateLimitTpm">Rate Limit (TPM)</Label>
							<Input id="edit-rateLimitTpm" type="number" bind:value={editProvider.rateLimitTokensPerMinute} placeholder="150000" />
						</div>
					</div>
					<div class="grid grid-cols-2 gap-4">
						<div class="space-y-2">
							<Label for="edit-inputCost">Input Cost ($/1k tokens)</Label>
							<Input id="edit-inputCost" type="number" step="0.0001" bind:value={editProvider.defaultInputCostPer1k} placeholder="0.0025" />
						</div>
						<div class="space-y-2">
							<Label for="edit-outputCost">Output Cost ($/1k tokens)</Label>
							<Input id="edit-outputCost" type="number" step="0.0001" bind:value={editProvider.defaultOutputCostPer1k} placeholder="0.01" />
						</div>
					</div>
					<div class="space-y-2">
						<Label for="edit-notes">Notes</Label>
						<Textarea id="edit-notes" bind:value={editProvider.notes} placeholder="Additional notes..." rows={2} />
					</div>
				</Collapsible.Content>
			</Collapsible.Root>

			<div class="flex items-center gap-6 pt-4 border-t">
				<div class="flex items-center gap-2">
					<Switch id="edit-isEnabled" bind:checked={editProvider.isEnabled} />
					<Label for="edit-isEnabled">Enabled</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="edit-isDefault" bind:checked={editProvider.isDefault} />
					<Label for="edit-isDefault">Set as Default</Label>
				</div>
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
				disabled={!editProvider.name || loading}
			>
				{loading ? 'Saving...' : 'Save Changes'}
			</Button>
		</DialogFooter>
	</DialogContent>
</Dialog>
