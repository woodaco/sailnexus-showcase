<script lang="ts">
	import { onMount } from 'svelte';
	import { Card, CardContent } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import * as AlertDialog from '$lib/components/ui/alert-dialog';
	import { Plus, RefreshCw, Cloud } from '@lucide/svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import * as ops from './cloud-providers/cloudProviderOperations';
	import type {
		LlmProvider,
		LlmProviderTestResult,
		LlmProviderModel,
		CreateLlmProviderRequest,
		UpdateLlmProviderRequest,
		UpsertLlmProviderModelRequest
	} from '$lib/types/llmProvider';
	import {
		inferCloudModelCapabilities,
		inferCloudModelDisplayName,
		inferContextWindow,
		inferModelCosts,
		inferEmbeddingDimension
	} from './cloud-providers/modelInference';
	import ProviderSummaryCards from './cloud-providers/ProviderSummaryCards.svelte';
	import ProviderCard from './cloud-providers/ProviderCard.svelte';
	import CreateProviderDialog from './cloud-providers/CreateProviderDialog.svelte';
	import EditProviderDialog from './cloud-providers/EditProviderDialog.svelte';
	import ModelEditDialog from './cloud-providers/ModelEditDialog.svelte';

	let providers = $state<LlmProvider[]>([]);
	let loading = $state(false);
	let refreshing = $state(false);

	let showCreateDialog = $state(false);
	let showEditDialog = $state(false);
	let showDeleteDialog = $state(false);
	let selectedProvider = $state<LlmProvider | null>(null);

	let testingProviderId = $state<number | null>(null);
	let testResults = $state<Record<number, LlmProviderTestResult>>({});

	let fetchingModelsProviderId = $state<number | null>(null);
	let availableApiModels = $state<Record<number, string[]>>({});
	let savingModelId = $state<string | null>(null);
	let deletingModelId = $state<number | null>(null);
	let showModelDialog = $state(false);
	let modelDialogProviderId = $state<number>(0);
	let editingModelExistingId = $state<number | undefined>(undefined);
	let editingModel = $state<UpsertLlmProviderModelRequest>({
		modelId: '',
		displayName: '',
		capabilities: 'Text,Streaming',
		contextWindowSize: undefined,
		maxOutputTokens: undefined,
		inputCostPer1k: undefined,
		outputCostPer1k: undefined,
		isEnabled: true,
		isDefaultText: false,
		isDefaultVision: false,
		isDefaultEmbedding: false,
		priority: 10,
		embeddingDimension: undefined,
		notes: ''
	});

	let expandedModelSections = $state<Record<number, boolean>>({});

	let newProvider = $state<CreateLlmProviderRequest>({
		name: '',
		providerType: 'OpenAI',
		baseUrl: 'https://api.openai.com/v1',
		isEnabled: true,
		isDefault: false,
		priority: 1,
		maxRetries: 3,
		timeoutSeconds: 60
	});

	let editProvider = $state<UpdateLlmProviderRequest & { id: number }>({
		id: 0,
		name: '',
		baseUrl: '',
		isEnabled: true,
		isDefault: false,
		priority: 1,
		maxRetries: 3,
		timeoutSeconds: 60
	});

	onMount(async () => {
		await loadProviders();
	});

	function errMsg(e: unknown, fallback: string): string {
		return e instanceof Error ? e.message : fallback;
	}

	async function loadProviders() {
		try {
			loading = true;
			providers = await ops.listProviders();
		} catch (e) {
			notifications.add({ title: 'Error', message: errMsg(e, 'Failed to load LLM providers'), type: 'error' });
			providers = [];
		} finally {
			loading = false;
		}
	}

	async function refreshProviders() {
		try {
			refreshing = true;
			providers = await ops.listProviders();
		} finally {
			refreshing = false;
		}
	}

	async function createProvider() {
		try {
			loading = true;
			const created = await ops.createProvider(newProvider);
			providers = [...(Array.isArray(providers) ? providers : []), created];
			notifications.add({ title: 'Success', message: 'Provider created successfully', type: 'success' });
			resetNewProviderForm();
			showCreateDialog = false;
		} catch (e) {
			notifications.add({ title: 'Error', message: errMsg(e, 'Failed to create provider'), type: 'error' });
		} finally {
			loading = false;
		}
	}

	async function updateProvider() {
		if (!editProvider.id || loading) return;
		try {
			loading = true;
			const { id, ...updateData } = editProvider;
			const updatedData = await ops.updateProvider(id, updateData);
			providers = providers.map((p) => (p.id === id ? updatedData : p));
			notifications.add({ title: 'Success', message: 'Provider updated successfully', type: 'success' });
			showEditDialog = false;
			selectedProvider = null;
		} catch (e) {
			notifications.add({ title: 'Error', message: errMsg(e, 'Failed to update provider'), type: 'error' });
		} finally {
			loading = false;
		}
	}

	async function deleteProvider() {
		if (!selectedProvider) return;
		try {
			loading = true;
			await ops.deleteProvider(selectedProvider.id);
			providers = (Array.isArray(providers) ? providers : []).filter((p) => p.id !== selectedProvider!.id);
			notifications.add({ title: 'Success', message: 'Provider deleted successfully', type: 'success' });
			showDeleteDialog = false;
			selectedProvider = null;
		} catch (e) {
			notifications.add({ title: 'Error', message: errMsg(e, 'Failed to delete provider'), type: 'error' });
		} finally {
			loading = false;
		}
	}

	async function testConnection(provider: LlmProvider) {
		try {
			testingProviderId = provider.id;
			const result = await ops.testConnection(provider.id);
			testResults[provider.id] = result;
			if (result.success) {
				notifications.add({
					title: 'Connection Successful',
					message: `Response time: ${result.responseTimeMs.toFixed(0)}ms${result.availableModels?.length ? `, ${result.availableModels.length} models available` : ''}`,
					type: 'success'
				});
			} else {
				notifications.add({ title: 'Connection Failed', message: result.error || 'Could not connect to provider', type: 'error' });
			}
		} catch (e) {
			notifications.add({ title: 'Error', message: errMsg(e, 'Failed to test connection'), type: 'error' });
		} finally {
			testingProviderId = null;
		}
	}

	async function setAsDefault(provider: LlmProvider) {
		try {
			loading = true;
			await ops.setAsDefault(provider.id);
			providers = providers.map((p) => ({ ...p, isDefault: p.id === provider.id }));
			notifications.add({ title: 'Success', message: `${provider.name} is now the default provider`, type: 'success' });
		} catch (e) {
			notifications.add({ title: 'Error', message: errMsg(e, 'Failed to set default provider'), type: 'error' });
		} finally {
			loading = false;
		}
	}

	async function fetchAvailableModels(provider: LlmProvider) {
		try {
			fetchingModelsProviderId = provider.id;
			availableApiModels[provider.id] = await ops.fetchAvailableModels(provider.id);
			expandedModelSections[provider.id] = true;
		} catch (e) {
			notifications.add({ title: 'Error', message: errMsg(e, 'Failed to fetch available models'), type: 'error' });
		} finally {
			fetchingModelsProviderId = null;
		}
	}

	async function importModel(providerId: number, modelId: string, providerType: string) {
		try {
			savingModelId = modelId;
			const caps = inferCloudModelCapabilities(modelId, providerType);
			const displayName = inferCloudModelDisplayName(modelId);
			const contextWindow = inferContextWindow(modelId, providerType);
			const costs = inferModelCosts(modelId, providerType);
			const dimension = inferEmbeddingDimension(modelId);

			const request: UpsertLlmProviderModelRequest = {
				modelId,
				displayName,
				capabilities: caps.join(','),
				contextWindowSize: contextWindow,
				inputCostPer1k: costs.input,
				outputCostPer1k: costs.output,
				isEnabled: true,
				isDefaultText: false,
				isDefaultVision: false,
				isDefaultEmbedding: false,
				priority: 10,
				embeddingDimension: dimension
			};

			const created = await ops.upsertModel(providerId, request);
			providers = providers.map((p) => {
				if (p.id === providerId) {
					return {
						...p,
						availableModels: [...(p.availableModels || []), created],
						modelCount: (p.modelCount || 0) + 1
					};
				}
				return p;
			});
			notifications.add({ title: 'Imported', message: `${displayName} added`, type: 'success' });
		} catch (e) {
			notifications.add({ title: 'Error', message: errMsg(e, 'Failed to import model'), type: 'error' });
		} finally {
			savingModelId = null;
		}
	}

	async function saveModel() {
		try {
			savingModelId = editingModel.modelId;
			const updatedModel = await ops.upsertModel(modelDialogProviderId, editingModel);
			providers = providers.map((p) => {
				if (p.id === modelDialogProviderId) {
					const models = p.availableModels || [];
					const existingIdx = models.findIndex((m) => m.id === updatedModel.id);
					const newModels: LlmProviderModel[] = existingIdx >= 0
						? models.map((m) => (m.id === updatedModel.id ? updatedModel : m))
						: [...models, updatedModel];
					return { ...p, availableModels: newModels, modelCount: newModels.length };
				}
				return p;
			});
			notifications.add({ title: 'Saved', message: `${updatedModel.displayName} saved`, type: 'success' });
			showModelDialog = false;
		} catch (e) {
			notifications.add({ title: 'Error', message: errMsg(e, 'Failed to save model'), type: 'error' });
		} finally {
			savingModelId = null;
		}
	}

	async function deleteModel(providerId: number, model: LlmProviderModel) {
		try {
			deletingModelId = model.id;
			await ops.deleteModel(providerId, model.id);
			providers = providers.map((p) => {
				if (p.id === providerId) {
					const newModels = (p.availableModels || []).filter((m) => m.id !== model.id);
					return { ...p, availableModels: newModels, modelCount: newModels.length };
				}
				return p;
			});
			notifications.add({ title: 'Deleted', message: `${model.displayName} removed`, type: 'success' });
		} catch (e) {
			notifications.add({ title: 'Error', message: errMsg(e, 'Failed to delete model'), type: 'error' });
		} finally {
			deletingModelId = null;
		}
	}

	async function toggleModelEnabled(providerId: number, model: LlmProviderModel) {
		const request: UpsertLlmProviderModelRequest = {
			modelId: model.modelId,
			displayName: model.displayName,
			capabilities: model.capabilities,
			contextWindowSize: model.contextWindowSize,
			maxOutputTokens: model.maxOutputTokens,
			inputCostPer1k: model.inputCostPer1k,
			outputCostPer1k: model.outputCostPer1k,
			isEnabled: !model.isEnabled,
			isDefaultText: model.isDefaultText,
			isDefaultVision: model.isDefaultVision,
			isDefaultEmbedding: model.isDefaultEmbedding,
			priority: model.priority,
			embeddingDimension: model.embeddingDimension,
			notes: model.notes
		};
		try {
			const updated = await ops.upsertModel(providerId, request);
			providers = providers.map((p) => {
				if (p.id === providerId) {
					return { ...p, availableModels: (p.availableModels || []).map((m) => (m.id === updated.id ? updated : m)) };
				}
				return p;
			});
		} catch (e) {
			notifications.add({ title: 'Error', message: errMsg(e, 'Failed to toggle model'), type: 'error' });
		}
	}

	async function toggleModelDefault(providerId: number, model: LlmProviderModel, role: 'text' | 'vision' | 'embedding') {
		const request: UpsertLlmProviderModelRequest = {
			modelId: model.modelId,
			displayName: model.displayName,
			capabilities: model.capabilities,
			contextWindowSize: model.contextWindowSize,
			maxOutputTokens: model.maxOutputTokens,
			inputCostPer1k: model.inputCostPer1k,
			outputCostPer1k: model.outputCostPer1k,
			isEnabled: model.isEnabled,
			isDefaultText: role === 'text' ? !model.isDefaultText : model.isDefaultText,
			isDefaultVision: role === 'vision' ? !model.isDefaultVision : model.isDefaultVision,
			isDefaultEmbedding: role === 'embedding' ? !model.isDefaultEmbedding : model.isDefaultEmbedding,
			priority: model.priority,
			embeddingDimension: model.embeddingDimension,
			notes: model.notes
		};
		try {
			const updated = await ops.upsertModel(providerId, request);
			providers = providers.map((p) => {
				if (p.id === providerId) {
					return { ...p, availableModels: (p.availableModels || []).map((m) => (m.id === updated.id ? updated : m)) };
				}
				return p;
			});
		} catch (e) {
			notifications.add({ title: 'Error', message: errMsg(e, 'Failed to update default role'), type: 'error' });
		}
	}

	function openModelEditDialog(providerId: number, _providerType: string, model?: LlmProviderModel) {
		modelDialogProviderId = providerId;
		if (model) {
			editingModelExistingId = model.id;
			editingModel = {
				modelId: model.modelId,
				displayName: model.displayName,
				capabilities: model.capabilities,
				contextWindowSize: model.contextWindowSize,
				maxOutputTokens: model.maxOutputTokens,
				inputCostPer1k: model.inputCostPer1k,
				outputCostPer1k: model.outputCostPer1k,
				isEnabled: model.isEnabled,
				isDefaultText: model.isDefaultText,
				isDefaultVision: model.isDefaultVision,
				isDefaultEmbedding: model.isDefaultEmbedding,
				priority: model.priority,
				embeddingDimension: model.embeddingDimension,
				notes: model.notes
			};
		} else {
			editingModelExistingId = undefined;
			editingModel = {
				modelId: '',
				displayName: '',
				capabilities: 'Text,Streaming',
				contextWindowSize: undefined,
				maxOutputTokens: undefined,
				inputCostPer1k: undefined,
				outputCostPer1k: undefined,
				isEnabled: true,
				isDefaultText: false,
				isDefaultVision: false,
				isDefaultEmbedding: false,
				priority: 10,
				embeddingDimension: undefined,
				notes: ''
			};
		}
		showModelDialog = true;
	}

	function openEditDialog(provider: LlmProvider) {
		selectedProvider = provider;
		editProvider = {
			id: provider.id,
			name: provider.name,
			baseUrl: provider.baseUrl || '',
			isEnabled: provider.isEnabled,
			isDefault: provider.isDefault,
			priority: provider.priority,
			defaultModelId: provider.defaultModelId,
			organizationId: provider.organizationId,
			azureDeploymentName: provider.azureDeploymentName,
			azureApiVersion: provider.azureApiVersion,
			rateLimitRequestsPerMinute: provider.rateLimitRequestsPerMinute,
			rateLimitTokensPerMinute: provider.rateLimitTokensPerMinute,
			defaultInputCostPer1k: provider.defaultInputCostPer1k,
			defaultOutputCostPer1k: provider.defaultOutputCostPer1k,
			maxRetries: provider.maxRetries,
			timeoutSeconds: provider.timeoutSeconds,
			notes: provider.notes
		};
		showEditDialog = true;
	}

	function openDeleteDialog(provider: LlmProvider) {
		selectedProvider = provider;
		showDeleteDialog = true;
	}

	function resetNewProviderForm() {
		newProvider = {
			name: '',
			providerType: 'OpenAI',
			baseUrl: 'https://api.openai.com/v1',
			isEnabled: true,
			isDefault: false,
			priority: 1,
			maxRetries: 3,
			timeoutSeconds: 60
		};
	}

	let totalProviders = $derived(Array.isArray(providers) ? providers.length : 0);
	let enabledProviders = $derived(Array.isArray(providers) ? providers.filter((p) => p.isEnabled).length : 0);
	let defaultProvider = $derived(providers.find((p) => p.isDefault)?.name || 'None');
</script>

<div class="space-y-6">
	<div class="flex justify-end gap-2">
		<Button variant="outline" onclick={refreshProviders} disabled={refreshing}>
			<RefreshCw class="h-4 w-4 mr-2 {refreshing ? 'animate-spin' : ''}" />
			Refresh
		</Button>
		<Button onclick={() => (showCreateDialog = true)}>
			<Plus class="h-4 w-4 mr-2" />
			Add Provider
		</Button>
	</div>

	<ProviderSummaryCards {totalProviders} {enabledProviders} {defaultProvider} />

	{#if loading && providers.length === 0}
		<Card>
			<CardContent class="py-12 text-center">
				<RefreshCw class="h-8 w-8 animate-spin mx-auto text-muted-foreground" />
				<p class="mt-4 text-muted-foreground">Loading providers...</p>
			</CardContent>
		</Card>
	{:else if providers.length === 0}
		<Card>
			<CardContent class="py-12 text-center">
				<Cloud class="h-12 w-12 mx-auto text-muted-foreground" />
				<h3 class="mt-4 text-lg font-medium">No cloud LLM providers configured</h3>
				<p class="mt-2 text-muted-foreground">Add your first cloud LLM provider (OpenAI, Anthropic, etc.) to get started.</p>
				<Button class="mt-4" onclick={() => (showCreateDialog = true)}>
					<Plus class="h-4 w-4 mr-2" />
					Add Provider
				</Button>
			</CardContent>
		</Card>
	{:else}
		<div class="grid gap-4">
			{#each providers as provider (provider.id)}
				<ProviderCard
					{provider}
					apiModels={availableApiModels[provider.id] || []}
					testResult={testResults[provider.id]}
					{testingProviderId}
					{fetchingModelsProviderId}
					{savingModelId}
					{deletingModelId}
					isExpanded={expandedModelSections[provider.id] ?? false}
					{loading}
					onToggleExpanded={(open) => (expandedModelSections[provider.id] = open)}
					onTestConnection={testConnection}
					onSetAsDefault={setAsDefault}
					onOpenEdit={openEditDialog}
					onOpenDelete={openDeleteDialog}
					onFetchModels={fetchAvailableModels}
					onAddModel={openModelEditDialog}
					onImportModel={importModel}
					onEditModel={openModelEditDialog}
					onDeleteModel={deleteModel}
					onToggleModelEnabled={toggleModelEnabled}
					onToggleModelDefault={toggleModelDefault}
				/>
			{/each}
		</div>
	{/if}
</div>

<CreateProviderDialog
	bind:open={showCreateDialog}
	bind:newProvider
	{loading}
	onCancel={() => {
		resetNewProviderForm();
		showCreateDialog = false;
	}}
	onCreate={createProvider}
/>

<EditProviderDialog
	bind:open={showEditDialog}
	bind:editProvider
	{selectedProvider}
	{loading}
	onCancel={() => {
		showEditDialog = false;
		selectedProvider = null;
	}}
	onSave={updateProvider}
/>

<ModelEditDialog
	bind:open={showModelDialog}
	bind:editingModel
	editingExisting={!!editingModelExistingId}
	{savingModelId}
	onCancel={() => (showModelDialog = false)}
	onSave={saveModel}
/>

<AlertDialog.Root bind:open={showDeleteDialog}>
	<AlertDialog.Content>
		<AlertDialog.Header>
			<AlertDialog.Title>Delete LLM Provider</AlertDialog.Title>
			<AlertDialog.Description>
				Are you sure you want to delete <strong>{selectedProvider?.name}</strong>? This action cannot be undone. All
				configuration and API keys for this provider will be permanently removed.
			</AlertDialog.Description>
		</AlertDialog.Header>
		<AlertDialog.Footer>
			<AlertDialog.Cancel onclick={() => { showDeleteDialog = false; selectedProvider = null; }}>
				Cancel
			</AlertDialog.Cancel>
			<AlertDialog.Action onclick={() => deleteProvider()}>
				{loading ? 'Deleting...' : 'Delete Provider'}
			</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
