<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle, CardDescription } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import { Switch } from '$lib/components/ui/switch';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as Collapsible from '$lib/components/ui/collapsible';
	import {
		Plus,
		RefreshCw,
		Cloud,
		Trash2,
		Edit,
		Play,
		CheckCircle,
		XCircle,
		Star,
		ChevronDown,
		Boxes,
		Download
	} from '@lucide/svelte';
	import { formatDate as formatDateUtil } from '$lib/utils/dateUtils';
	import type { LlmProvider, LlmProviderModel, LlmProviderTestResult } from '$lib/types/llmProvider';
	import { PROVIDER_TYPE_LABELS, type LlmProviderType, parseCapabilities } from '$lib/types/llmProvider';
	import { getExpectedEnvVar, getProviderTypeColor, getCapabilityColor } from './modelInference';

	interface Props {
		provider: LlmProvider;
		apiModels: string[];
		testResult: LlmProviderTestResult | undefined;
		testingProviderId: number | null;
		fetchingModelsProviderId: number | null;
		savingModelId: string | null;
		deletingModelId: number | null;
		isExpanded: boolean;
		loading: boolean;
		onToggleExpanded: (open: boolean) => void;
		onTestConnection: (provider: LlmProvider) => void;
		onSetAsDefault: (provider: LlmProvider) => void;
		onOpenEdit: (provider: LlmProvider) => void;
		onOpenDelete: (provider: LlmProvider) => void;
		onFetchModels: (provider: LlmProvider) => void;
		onAddModel: (providerId: number, providerType: string) => void;
		onImportModel: (providerId: number, modelId: string, providerType: string) => void;
		onEditModel: (providerId: number, providerType: string, model: LlmProviderModel) => void;
		onDeleteModel: (providerId: number, model: LlmProviderModel) => void;
		onToggleModelEnabled: (providerId: number, model: LlmProviderModel) => void;
		onToggleModelDefault: (providerId: number, model: LlmProviderModel, role: 'text' | 'vision' | 'embedding') => void;
	}

	let {
		provider,
		apiModels,
		testResult,
		testingProviderId,
		fetchingModelsProviderId,
		savingModelId,
		deletingModelId,
		isExpanded,
		loading,
		onToggleExpanded,
		onTestConnection,
		onSetAsDefault,
		onOpenEdit,
		onOpenDelete,
		onFetchModels,
		onAddModel,
		onImportModel,
		onEditModel,
		onDeleteModel,
		onToggleModelEnabled,
		onToggleModelDefault
	}: Props = $props();

	const formatDate = (dateString?: string) =>
		dateString
			? formatDateUtil(dateString, { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' })
			: 'Never';

	let registeredModels = $derived(provider.availableModels || []);
	let registeredModelIds = $derived(new Set(registeredModels.map((m) => m.modelId.toLowerCase())));
	let unregisteredModels = $derived(apiModels.filter((m) => !registeredModelIds.has(m.toLowerCase())));
</script>

<Card class="relative">
	<CardHeader class="pb-2">
		<div class="flex items-start justify-between">
			<div class="flex items-center gap-3">
				<div class="p-2 rounded-lg {provider.isEnabled ? 'bg-primary/10' : 'bg-muted'}">
					<Cloud class="h-5 w-5 {provider.isEnabled ? 'text-primary' : 'text-muted-foreground'}" />
				</div>
				<div>
					<CardTitle class="text-lg flex items-center gap-2">
						{provider.name}
						{#if provider.isDefault}
							<Badge variant="default" class="bg-yellow-500 text-yellow-900">
								<Star class="h-3 w-3 mr-1" />
								Default
							</Badge>
						{/if}
						{#if !provider.isEnabled}
							<Badge variant="outline" class="text-xs">Disabled</Badge>
						{/if}
					</CardTitle>
					<CardDescription class="font-mono text-xs">{provider.baseUrl || 'No URL configured'}</CardDescription>
				</div>
			</div>
			<div class="flex items-center gap-2">
				<Badge class={getProviderTypeColor(provider.providerType)}>
					{PROVIDER_TYPE_LABELS[provider.providerType as LlmProviderType] || provider.providerType}
				</Badge>
				<Badge variant={provider.isEnabled ? 'default' : 'secondary'} class={provider.isEnabled ? 'bg-green-600' : ''}>
					{provider.isEnabled ? 'Enabled' : 'Disabled'}
				</Badge>
			</div>
		</div>
	</CardHeader>
	<CardContent>
		<div class="grid grid-cols-2 md:grid-cols-4 lg:grid-cols-6 gap-4 mb-4">
			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Priority</p>
				<p class="text-sm font-medium">{provider.priority}</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">API Key Status</p>
				<p class="text-sm font-medium">
					{#if provider.providerType === 'Local'}
						<span class="text-muted-foreground">Not required</span>
					{:else if provider.hasApiKey}
						<span class="text-green-600 dark:text-green-400">Configured</span>
					{:else}
						<span class="text-yellow-600 dark:text-yellow-400">Set {getExpectedEnvVar(provider.providerType)} in .env</span>
					{/if}
				</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Models</p>
				<p class="text-sm font-medium">{registeredModels.length}</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Timeout</p>
				<p class="text-sm font-medium">{provider.timeoutSeconds}s</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Max Retries</p>
				<p class="text-sm font-medium">{provider.maxRetries}</p>
			</div>

			{#if provider.defaultInputCostPer1k || provider.defaultOutputCostPer1k}
				<div class="space-y-1">
					<p class="text-xs text-muted-foreground">Cost ($/1k tokens)</p>
					<p class="text-sm font-medium">
						In: ${provider.defaultInputCostPer1k?.toFixed(4) || '0'} / Out: ${provider.defaultOutputCostPer1k?.toFixed(4) || '0'}
					</p>
				</div>
			{/if}
		</div>

		{#if provider.providerType === 'AzureOpenAI' && provider.azureDeploymentName}
			<div class="pt-4 border-t mb-4">
				<div class="grid grid-cols-2 gap-4">
					<div class="space-y-1">
						<p class="text-xs text-muted-foreground">Azure Deployment</p>
						<p class="text-sm font-medium">{provider.azureDeploymentName}</p>
					</div>
					{#if provider.azureApiVersion}
						<div class="space-y-1">
							<p class="text-xs text-muted-foreground">API Version</p>
							<p class="text-sm font-medium">{provider.azureApiVersion}</p>
						</div>
					{/if}
				</div>
			</div>
		{/if}

		{#if provider.providerType === 'OpenAI' && provider.organizationId}
			<div class="pt-4 border-t mb-4">
				<div class="space-y-1">
					<p class="text-xs text-muted-foreground">Organization ID</p>
					<p class="text-sm font-medium font-mono">{provider.organizationId}</p>
				</div>
			</div>
		{/if}

		<!-- Model Management Section -->
		<div class="pt-4 border-t mb-4">
			<Collapsible.Root open={isExpanded} onOpenChange={onToggleExpanded}>
				<div class="flex items-center justify-between mb-3">
					<Collapsible.Trigger class="flex items-center gap-2 text-sm font-medium hover:text-primary transition-colors cursor-pointer">
						<ChevronDown class="h-4 w-4 transition-transform {isExpanded ? 'rotate-0' : '-rotate-90'}" />
						<Boxes class="h-4 w-4 text-muted-foreground" />
						Models
						{#if registeredModels.length > 0}
							<Badge variant="secondary" class="text-xs">{registeredModels.length} registered</Badge>
						{/if}
					</Collapsible.Trigger>
					<div class="flex items-center gap-2">
						<button
							type="button"
							class="inline-flex items-center gap-1 px-2 py-0.5 text-xs rounded-md border border-border hover:bg-muted/50 transition-colors text-muted-foreground hover:text-foreground"
							onclick={() => onFetchModels(provider)}
							disabled={fetchingModelsProviderId === provider.id}
						>
							{#if fetchingModelsProviderId === provider.id}
								<RefreshCw class="h-3 w-3 animate-spin" />
								Fetching...
							{:else}
								<Download class="h-3 w-3" />
								Fetch Models
							{/if}
						</button>
						<button
							type="button"
							class="inline-flex items-center gap-1 px-2 py-0.5 text-xs rounded-md border border-border hover:bg-muted/50 transition-colors text-muted-foreground hover:text-foreground"
							onclick={() => onAddModel(provider.id, provider.providerType)}
						>
							<Plus class="h-3 w-3" />
							Add
						</button>
					</div>
				</div>

				<Collapsible.Content>
					{#if unregisteredModels.length > 0}
						<div class="mb-3 p-3 bg-primary/5 dark:bg-primary/10 border border-primary/20 rounded-lg">
							<p class="text-xs text-primary dark:text-primary mb-2 font-medium">Click a discovered model to import:</p>
							<div class="flex flex-wrap gap-1.5">
								{#each unregisteredModels as modelId}
									<button
										type="button"
										class="inline-flex items-center gap-1 px-2 py-1 text-xs rounded-md bg-background border border-primary/30 hover:bg-primary/10 hover:border-primary/50 transition-colors cursor-pointer"
										onclick={() => onImportModel(provider.id, modelId, provider.providerType)}
										disabled={savingModelId === modelId}
									>
										{#if savingModelId === modelId}
											<RefreshCw class="h-3 w-3 animate-spin" />
										{:else}
											<Plus class="h-3 w-3 text-primary" />
										{/if}
										{modelId}
									</button>
								{/each}
							</div>
						</div>
					{/if}

					{#if registeredModels.length > 0}
						<div class="space-y-1.5">
							{#each registeredModels as model (model.id)}
								{@const caps = parseCapabilities(model.capabilities)}
								<div class="flex items-center justify-between p-2 border rounded-lg hover:bg-muted/30 transition-colors {!model.isEnabled ? 'opacity-60' : ''}">
									<div class="flex items-center gap-2 min-w-0 flex-1">
										<div class="flex gap-0.5 flex-shrink-0">
											{#each caps as cap}
												<span class="px-1 py-0.5 rounded text-[10px] font-medium {getCapabilityColor(cap)}">
													{cap === 'FunctionCalling' ? 'Fn' : cap === 'Streaming' ? 'Str' : cap === 'JsonMode' ? 'JSON' : cap}
												</span>
											{/each}
										</div>
										<div class="min-w-0">
											<span class="text-sm font-medium">{model.displayName}</span>
											{#if model.displayName !== model.modelId}
												<span class="text-xs text-muted-foreground ml-1">({model.modelId})</span>
											{/if}
										</div>
										{#if model.isDefaultText}
											<button
												type="button"
												class="px-1.5 py-0.5 rounded text-[10px] font-bold bg-blue-600 text-white cursor-pointer hover:bg-blue-700"
												onclick={() => onToggleModelDefault(provider.id, model, 'text')}
												title="Click to unset as default text model">Default Text</button>
										{/if}
										{#if model.isDefaultVision}
											<button
												type="button"
												class="px-1.5 py-0.5 rounded text-[10px] font-bold bg-green-600 text-white cursor-pointer hover:bg-green-700"
												onclick={() => onToggleModelDefault(provider.id, model, 'vision')}
												title="Click to unset as default vision model">Default Vision</button>
										{/if}
										{#if model.isDefaultEmbedding}
											<button
												type="button"
												class="px-1.5 py-0.5 rounded text-[10px] font-bold bg-purple-600 text-white cursor-pointer hover:bg-purple-700"
												onclick={() => onToggleModelDefault(provider.id, model, 'embedding')}
												title="Click to unset as default embedding model">Default Embed</button>
										{/if}
									</div>
									<div class="flex items-center gap-1.5 flex-shrink-0">
										<span class="text-[10px] text-muted-foreground">P{model.priority}</span>
										{#if model.contextWindowSize}
											<span class="text-[10px] text-muted-foreground">{(model.contextWindowSize / 1000).toFixed(0)}k ctx</span>
										{/if}
										{#if model.inputCostPer1k != null}
											<span class="text-[10px] text-muted-foreground">${model.inputCostPer1k}/{model.outputCostPer1k ?? '—'}</span>
										{/if}
										<Switch
											checked={model.isEnabled}
											onCheckedChange={() => onToggleModelEnabled(provider.id, model)}
											class="scale-75"
										/>
										<Button
											variant="ghost"
											size="sm"
											class="h-6 w-6 p-0"
											onclick={() => onEditModel(provider.id, provider.providerType, model)}
										>
											<Edit class="h-3 w-3 text-muted-foreground hover:text-foreground" />
										</Button>
										<Button
											variant="ghost"
											size="sm"
											class="h-6 w-6 p-0"
											onclick={() => onDeleteModel(provider.id, model)}
											disabled={deletingModelId === model.id}
										>
											{#if deletingModelId === model.id}
												<RefreshCw class="h-3 w-3 animate-spin" />
											{:else}
												<Trash2 class="h-3 w-3 text-muted-foreground hover:text-destructive" />
											{/if}
										</Button>
									</div>
								</div>
							{/each}
						</div>
					{:else if apiModels.length === 0}
						<p class="text-xs text-muted-foreground text-center py-4">
							Click "Fetch Models" to discover available models, or "Add" to register one manually.
						</p>
					{/if}
				</Collapsible.Content>
			</Collapsible.Root>
		</div>

		{#if testResult}
			<div class="mt-4 p-3 rounded-lg {testResult.success ? 'bg-green-50 dark:bg-green-900/20 border border-green-200 dark:border-green-800' : 'bg-red-50 dark:bg-red-900/20 border border-red-200 dark:border-red-800'}">
				{#if testResult.success}
					<div class="flex items-center gap-2">
						<CheckCircle class="h-4 w-4 text-green-600" />
						<span class="text-sm text-green-700 dark:text-green-300">
							Connected ({testResult.responseTimeMs.toFixed(0)}ms)
							{#if testResult.availableModels?.length}
								- {testResult.availableModels.length} models available
							{/if}
						</span>
					</div>
					{#if testResult.availableModels && testResult.availableModels.length > 0}
						<div class="mt-2 flex flex-wrap gap-1">
							{#each testResult.availableModels.slice(0, 10) as model}
								<Badge variant="secondary" class="text-xs">{model}</Badge>
							{/each}
							{#if testResult.availableModels.length > 10}
								<Badge variant="outline" class="text-xs">+{testResult.availableModels.length - 10} more</Badge>
							{/if}
						</div>
					{/if}
				{:else}
					<div class="flex items-center gap-2">
						<XCircle class="h-4 w-4 text-red-600" />
						<span class="text-sm text-red-700 dark:text-red-300">{testResult.error || 'Connection failed'}</span>
					</div>
				{/if}
			</div>
		{/if}

		<div class="flex items-center justify-between pt-4 border-t">
			<div class="text-xs text-muted-foreground">
				Created: {formatDate(provider.createdAt)}
				{#if provider.updatedAt}
					| Updated: {formatDate(provider.updatedAt)}
				{/if}
			</div>
			<div class="flex gap-2">
				<Button variant="outline" size="sm" onclick={() => onTestConnection(provider)} disabled={testingProviderId === provider.id}>
					{#if testingProviderId === provider.id}
						<RefreshCw class="h-4 w-4 mr-1 animate-spin" />
						Testing...
					{:else}
						<Play class="h-4 w-4 mr-1" />
						Test
					{/if}
				</Button>
				{#if !provider.isDefault}
					<Button variant="outline" size="sm" onclick={() => onSetAsDefault(provider)} disabled={loading}>
						<Star class="h-4 w-4 mr-1" />
						Set Default
					</Button>
				{/if}
				<Button variant="outline" size="sm" onclick={() => onOpenEdit(provider)}>
					<Edit class="h-4 w-4 mr-1" />
					Edit
				</Button>
				<Button variant="destructive" size="sm" onclick={() => onOpenDelete(provider)}>
					<Trash2 class="h-4 w-4" />
				</Button>
			</div>
		</div>
	</CardContent>
</Card>
