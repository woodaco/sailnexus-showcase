<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Switch } from '$lib/components/ui/switch';
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription } from '$lib/components/ui/dialog';
	import * as Select from '$lib/components/ui/select';
	import * as Collapsible from '$lib/components/ui/collapsible';
	import { ChevronDown, Settings2 } from '@lucide/svelte';
	import type { CreateLlmProviderRequest } from '$lib/types/llmProvider';
	import { DEFAULT_BASE_URLS, PROVIDER_TYPE_LABELS, type LlmProviderType } from '$lib/types/llmProvider';
	import { getExpectedEnvVar } from './modelInference';

	interface Props {
		open: boolean;
		newProvider: CreateLlmProviderRequest;
		loading: boolean;
		onCancel: () => void;
		onCreate: () => void;
	}

	let { open = $bindable(), newProvider = $bindable(), loading, onCancel, onCreate }: Props = $props();

	const providerTypes: { value: LlmProviderType; label: string }[] = [
		{ value: 'OpenAI', label: 'OpenAI' },
		{ value: 'Anthropic', label: 'Anthropic' },
		{ value: 'AzureOpenAI', label: 'Azure OpenAI' },
		{ value: 'OpenAICompatible', label: 'OpenAI Compatible' },
		{ value: 'Local', label: 'Local' }
	];

	function handleProviderTypeChange(value: string | undefined) {
		if (value) {
			newProvider.providerType = value;
			newProvider.baseUrl = DEFAULT_BASE_URLS[value as LlmProviderType] || '';
		}
	}
</script>

<Dialog bind:open>
	<DialogContent class="max-w-lg max-h-[90vh] overflow-y-auto">
		<DialogHeader>
			<DialogTitle>Add Cloud LLM Provider</DialogTitle>
			<DialogDescription>Configure a new cloud LLM provider (OpenAI, Anthropic, Azure, etc.).</DialogDescription>
		</DialogHeader>
		<div class="space-y-4 py-4">
			<div class="space-y-2">
				<Label for="name">Provider Name</Label>
				<Input id="name" bind:value={newProvider.name} placeholder="e.g., My OpenAI" />
			</div>

			<div class="space-y-2">
				<Label for="providerType">Provider Type</Label>
				<Select.Root type="single" value={newProvider.providerType} onValueChange={handleProviderTypeChange}>
					<Select.Trigger class="w-full">
						{PROVIDER_TYPE_LABELS[newProvider.providerType as LlmProviderType] || 'Select provider type'}
					</Select.Trigger>
					<Select.Content>
						{#each providerTypes as pt}
							<Select.Item value={pt.value}>{pt.label}</Select.Item>
						{/each}
					</Select.Content>
				</Select.Root>
			</div>

			<div class="space-y-2">
				<Label for="baseUrl">Base URL</Label>
				<Input id="baseUrl" bind:value={newProvider.baseUrl} placeholder="https://api.openai.com/v1" />
			</div>

			{#if newProvider.providerType !== 'Local'}
				<div class="p-3 bg-blue-50 dark:bg-blue-900/20 border border-blue-200 dark:border-blue-800 rounded-lg">
					<p class="text-sm text-blue-800 dark:text-blue-200">
						<strong>API Key:</strong> Set <code class="bg-blue-100 dark:bg-blue-900 px-1 rounded">{getExpectedEnvVar(newProvider.providerType)}</code> in your <code class="bg-blue-100 dark:bg-blue-900 px-1 rounded">.env</code> file.
					</p>
					<p class="text-xs text-blue-600 dark:text-blue-400 mt-1">
						Secrets are stored securely in environment variables, not in the database.
					</p>
				</div>
			{/if}

			{#if newProvider.providerType === 'AzureOpenAI'}
				<div class="space-y-2">
					<Label for="azureDeploymentName">Deployment Name</Label>
					<Input id="azureDeploymentName" bind:value={newProvider.azureDeploymentName} placeholder="gpt-4" />
				</div>
				<div class="space-y-2">
					<Label for="azureApiVersion">API Version</Label>
					<Input id="azureApiVersion" bind:value={newProvider.azureApiVersion} placeholder="2024-02-01" />
				</div>
			{/if}

			{#if newProvider.providerType === 'OpenAI'}
				<div class="space-y-2">
					<Label for="organizationId">Organization ID (optional)</Label>
					<Input id="organizationId" bind:value={newProvider.organizationId} placeholder="org-..." />
				</div>
			{/if}

			<div class="grid grid-cols-2 gap-4">
				<div class="space-y-2">
					<Label for="priority">Priority</Label>
					<Input id="priority" type="number" bind:value={newProvider.priority} min="1" max="100" />
					<p class="text-xs text-muted-foreground">Lower = higher priority</p>
				</div>
				<div class="space-y-2">
					<Label for="timeoutSeconds">Timeout (seconds)</Label>
					<Input id="timeoutSeconds" type="number" bind:value={newProvider.timeoutSeconds} min="10" max="600" />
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
							<Label for="maxRetries">Max Retries</Label>
							<Input id="maxRetries" type="number" bind:value={newProvider.maxRetries} min="0" max="10" />
						</div>
						<div class="space-y-2">
							<Label for="defaultModelId">Default Model ID</Label>
							<Input id="defaultModelId" bind:value={newProvider.defaultModelId} placeholder="gpt-4o" />
						</div>
					</div>
					<div class="grid grid-cols-2 gap-4">
						<div class="space-y-2">
							<Label for="rateLimitRpm">Rate Limit (RPM)</Label>
							<Input id="rateLimitRpm" type="number" bind:value={newProvider.rateLimitRequestsPerMinute} placeholder="500" />
						</div>
						<div class="space-y-2">
							<Label for="rateLimitTpm">Rate Limit (TPM)</Label>
							<Input id="rateLimitTpm" type="number" bind:value={newProvider.rateLimitTokensPerMinute} placeholder="150000" />
						</div>
					</div>
					<div class="grid grid-cols-2 gap-4">
						<div class="space-y-2">
							<Label for="inputCost">Input Cost ($/1k tokens)</Label>
							<Input id="inputCost" type="number" step="0.0001" bind:value={newProvider.defaultInputCostPer1k} placeholder="0.0025" />
						</div>
						<div class="space-y-2">
							<Label for="outputCost">Output Cost ($/1k tokens)</Label>
							<Input id="outputCost" type="number" step="0.0001" bind:value={newProvider.defaultOutputCostPer1k} placeholder="0.01" />
						</div>
					</div>
					<div class="space-y-2">
						<Label for="notes">Notes</Label>
						<Textarea id="notes" bind:value={newProvider.notes} placeholder="Additional notes..." rows={2} />
					</div>
				</Collapsible.Content>
			</Collapsible.Root>

			<div class="flex items-center gap-6 pt-4 border-t">
				<div class="flex items-center gap-2">
					<Switch id="isEnabled" bind:checked={newProvider.isEnabled} />
					<Label for="isEnabled">Enabled</Label>
				</div>
				<div class="flex items-center gap-2">
					<Switch id="isDefault" bind:checked={newProvider.isDefault} />
					<Label for="isDefault">Set as Default</Label>
				</div>
			</div>
		</div>
		<DialogFooter>
			<Button variant="outline" onclick={onCancel}>Cancel</Button>
			<Button onclick={onCreate} disabled={!newProvider.name || loading}>
				{loading ? 'Creating...' : 'Create Provider'}
			</Button>
		</DialogFooter>
	</DialogContent>
</Dialog>
