<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Switch } from '$lib/components/ui/switch';
	import { Label } from '$lib/components/ui/label';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as Popover from '$lib/components/ui/popover';
	import { Checkbox } from '$lib/components/ui/checkbox';
	import {
		Plus,
		RefreshCw,
		Trash2,
		Boxes,
		SlidersHorizontal,
		ShieldCheck,
		ShieldX
	} from '@lucide/svelte';
	import type {
		LlmServer,
		LlmServerModelConfig,
		LlmModelType,
		LlmModelTypeFlag
	} from '$lib/types/llmServer';
	import type { LlmConfiguration } from '$lib/types/llmConfiguration';
	import ModelTuningPanel from '../overrides/ModelTuningPanel.svelte';
	import {
		MODEL_TYPE_FLAGS,
		inferModelTypeFromName,
		parseModelTypeFlags,
		getModelTypeBadgeLabel,
		getModelTypeBadgeColor,
		getModelTypeBadgeIcons
	} from './serverHelpers';

	interface Props {
		server: LlmServer;
		llmConfig: LlmConfiguration | null;
		syncingModelsServerId: number | null;
		updatingListModeServerId: number | null;
		updatingModelConfigId: number | null;
		deletingModelConfigId: number | null;
		addingModelName: string | null;
		openTuningKey: string | null;
		onSyncModels: (serverId: number) => void;
		onUpdateListMode: (serverId: number, useWhitelist: boolean, useBlacklist: boolean) => void;
		onQuickAddModel: (serverId: number, modelName: string) => void;
		onToggleModelTypeFlag: (serverId: number, configId: number, currentTypeString: LlmModelType, flag: LlmModelTypeFlag) => void;
		onUpdateModelConfig: (serverId: number, configId: number, updates: Partial<LlmServerModelConfig>) => void;
		onDeleteModelConfig: (serverId: number, configId: number) => void;
		onToggleTuning: (serverId: number, configId: number) => void;
		onCloseTuning: () => void;
		onModelTuned: (serverId: number, updated: LlmServerModelConfig) => void;
	}

	let {
		server,
		llmConfig,
		syncingModelsServerId,
		updatingListModeServerId,
		updatingModelConfigId,
		deletingModelConfigId,
		addingModelName,
		openTuningKey,
		onSyncModels,
		onUpdateListMode,
		onQuickAddModel,
		onToggleModelTypeFlag,
		onUpdateModelConfig,
		onDeleteModelConfig,
		onToggleTuning,
		onCloseTuning,
		onModelTuned
	}: Props = $props();

	let loadedModelsList = $derived(
		server.loadedModels ? server.loadedModels.split(',').map((m) => m.trim()).filter((m) => m) : []
	);
	let configuredModelNames = $derived(
		new Set((server.modelConfigs || []).map((c) => c.modelName.toLowerCase()))
	);
	let unconfiguredModels = $derived(
		loadedModelsList.filter((m) => !configuredModelNames.has(m.toLowerCase()))
	);
</script>

<div class="pt-4 border-t mb-4">
	<div class="flex items-center justify-between mb-3">
		<div class="flex items-center gap-2">
			<Boxes class="h-4 w-4 text-muted-foreground" />
			<p class="text-sm font-medium">Model Configuration</p>
			{#if server.modelConfigs && server.modelConfigs.length > 0}
				<Badge variant="secondary" class="text-xs">{server.modelConfigs.length} configured</Badge>
			{/if}
			<button
				type="button"
				class="inline-flex items-center gap-1 px-2 py-0.5 text-xs rounded-md border border-border hover:bg-muted/50 transition-colors text-muted-foreground hover:text-foreground"
				onclick={() => onSyncModels(server.id)}
				disabled={syncingModelsServerId === server.id}
			>
				{#if syncingModelsServerId === server.id}
					<RefreshCw class="h-3 w-3 animate-spin" />
					Syncing...
				{:else}
					<RefreshCw class="h-3 w-3" />
					Sync
				{/if}
			</button>
		</div>
		<div class="flex items-center gap-3">
			<div class="flex items-center gap-1.5">
				<Switch
					id={`whitelist-${server.id}`}
					checked={server.useModelWhitelist}
					onCheckedChange={(checked) => onUpdateListMode(server.id, checked, server.useModelBlacklist)}
					disabled={updatingListModeServerId === server.id}
					class="scale-75"
				/>
				<Label for={`whitelist-${server.id}`} class="text-xs flex items-center gap-1 cursor-pointer">
					<ShieldCheck class="h-3 w-3" />
					Whitelist
				</Label>
			</div>
			<div class="flex items-center gap-1.5">
				<Switch
					id={`blacklist-${server.id}`}
					checked={server.useModelBlacklist}
					onCheckedChange={(checked) => onUpdateListMode(server.id, server.useModelWhitelist, checked)}
					disabled={updatingListModeServerId === server.id}
					class="scale-75"
				/>
				<Label for={`blacklist-${server.id}`} class="text-xs flex items-center gap-1 cursor-pointer">
					<ShieldX class="h-3 w-3" />
					Blacklist
				</Label>
			</div>
		</div>
	</div>

	{#if unconfiguredModels.length > 0}
		<div class="mb-3 p-3 bg-primary/5 dark:bg-primary/10 border border-primary/20 rounded-lg">
			<p class="text-xs text-primary dark:text-primary mb-2 font-medium">Click a loaded model to configure it:</p>
			<div class="flex flex-wrap gap-1.5">
				{#each unconfiguredModels as modelName}
					{@const inferredType = inferModelTypeFromName(modelName)}
					{@const inferredIcons = getModelTypeBadgeIcons(inferredType)}
					<button
						type="button"
						class="inline-flex items-center gap-1 px-2 py-1 text-xs rounded-md bg-background border border-primary/30 hover:bg-primary/10 hover:border-primary/50 transition-colors cursor-pointer"
						onclick={() => onQuickAddModel(server.id, modelName)}
						disabled={addingModelName === modelName}
					>
						{#if addingModelName === modelName}
							<RefreshCw class="h-3 w-3 animate-spin" />
						{:else}
							<Plus class="h-3 w-3 text-primary" />
							{#each inferredIcons as Icon}
								<Icon class="h-3 w-3" />
							{/each}
						{/if}
						{modelName}
					</button>
				{/each}
			</div>
		</div>
	{/if}

	{#if server.modelConfigs && server.modelConfigs.length > 0}
		<div class="space-y-1.5">
			{#each server.modelConfigs as modelConfig (modelConfig.id)}
				{@const badgeIcons = getModelTypeBadgeIcons(modelConfig.modelType)}
				{@const activeFlags = parseModelTypeFlags(modelConfig.modelType)}
				{@const isOnServer = loadedModelsList.some((m) => m.toLowerCase() === modelConfig.modelName.toLowerCase())}
				{@const tuningKey = `${server.id}:${modelConfig.id}`}
				{@const tuningOpen = openTuningKey === tuningKey}
				{@const overrideCount = [
					modelConfig.contextWindowOverride,
					modelConfig.numPredictOverride,
					modelConfig.maxTokensOverride,
					modelConfig.temperatureOverride,
					modelConfig.topKOverride,
					modelConfig.topPOverride
				].filter((v) => v != null).length}
				<div class="flex items-center justify-between p-2 border rounded-lg hover:bg-muted/30 transition-colors {!isOnServer ? 'border-orange-500/30 dark:border-orange-400/30 bg-orange-500/5 dark:bg-orange-400/5' : ''}">
					<div class="flex items-center gap-2">
						{#if !isOnServer}
							<Badge variant="outline" class="text-xs text-orange-600 dark:text-orange-400 border-orange-400/50">Not on server</Badge>
						{/if}
						<Popover.Root>
							<Popover.Trigger>
								{#snippet child({ props })}
									<button
										type="button"
										{...props}
										class="inline-flex items-center gap-0.5 px-1.5 py-0.5 rounded text-xs border {getModelTypeBadgeColor(modelConfig.modelType)} cursor-pointer hover:opacity-80 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
										disabled={updatingModelConfigId === modelConfig.id}
									>
										{#each badgeIcons as Icon}
											<Icon class="h-3 w-3" />
										{/each}
										<span class="ml-0.5">{getModelTypeBadgeLabel(modelConfig.modelType)}</span>
									</button>
								{/snippet}
							</Popover.Trigger>
							<Popover.Content class="w-48 p-2" align="start" sideOffset={4}>
								<p class="text-xs font-medium text-muted-foreground mb-2">Capabilities</p>
								<div class="space-y-1.5">
									{#each MODEL_TYPE_FLAGS as flag}
										{@const FlagIcon = flag.icon}
										{@const isActive = activeFlags.has(flag.key)}
										<button
											type="button"
											class="flex items-center gap-2 w-full rounded-md px-2 py-1.5 text-xs transition-colors
												{isActive ? 'bg-accent text-accent-foreground' : 'hover:bg-muted/60 text-muted-foreground'}"
											onclick={() => onToggleModelTypeFlag(server.id, modelConfig.id, modelConfig.modelType, flag.key)}
											disabled={updatingModelConfigId === modelConfig.id}
										>
											<Checkbox checked={isActive} class="pointer-events-none" />
											<FlagIcon class="h-3.5 w-3.5 {flag.color}" />
											<span class="font-medium">{flag.label}</span>
										</button>
									{/each}
								</div>
							</Popover.Content>
						</Popover.Root>
						<span class="text-sm font-medium">{modelConfig.modelName}</span>
					</div>
					<div class="flex items-center gap-1.5">
						<div class="flex rounded-md border border-border overflow-hidden">
							<button
								type="button"
								class="px-2 py-1 text-xs {modelConfig.listMode === 'None' ? 'bg-muted font-medium' : 'hover:bg-muted/50'}"
								onclick={() => onUpdateModelConfig(server.id, modelConfig.id, { listMode: 'None' })}
							>
								Allow
							</button>
							<button
								type="button"
								class="px-2 py-1 text-xs border-l border-border {modelConfig.listMode === 'Whitelist' ? 'bg-green-600/20 text-green-700 dark:text-green-300 font-medium' : 'hover:bg-muted/50'}"
								onclick={() => onUpdateModelConfig(server.id, modelConfig.id, { listMode: 'Whitelist' })}
							>
								<ShieldCheck class="h-3 w-3 inline" />
							</button>
							<button
								type="button"
								class="px-2 py-1 text-xs border-l border-border {modelConfig.listMode === 'Blacklist' ? 'bg-red-600/20 text-red-700 dark:text-red-300 font-medium' : 'hover:bg-muted/50'}"
								onclick={() => onUpdateModelConfig(server.id, modelConfig.id, { listMode: 'Blacklist' })}
							>
								<ShieldX class="h-3 w-3 inline" />
							</button>
						</div>
						<Button
							variant={tuningOpen ? 'secondary' : 'ghost'}
							size="sm"
							class="h-6 gap-1 px-2 text-xs"
							onclick={() => onToggleTuning(server.id, modelConfig.id)}
							title="Edit per-model tuning (context window, temperature, sampling)"
						>
							<SlidersHorizontal class="h-3 w-3" />
							<span>Tune</span>
							{#if overrideCount > 0}
								<span class="ml-0.5 inline-flex h-4 min-w-[1rem] items-center justify-center rounded-full bg-primary/15 px-1 text-[10px] font-medium text-primary">{overrideCount}</span>
							{/if}
						</Button>
						<Button
							variant="ghost"
							size="sm"
							class="h-6 w-6 p-0"
							onclick={() => onDeleteModelConfig(server.id, modelConfig.id)}
							disabled={deletingModelConfigId === modelConfig.id}
						>
							{#if deletingModelConfigId === modelConfig.id}
								<RefreshCw class="h-3 w-3 animate-spin" />
							{:else}
								<Trash2 class="h-3 w-3 text-muted-foreground hover:text-destructive" />
							{/if}
						</Button>
					</div>
				</div>
				{#if tuningOpen}
					<div class="pl-2 pr-2 pb-2">
						<ModelTuningPanel
							{server}
							{modelConfig}
							{llmConfig}
							onSaved={(updated) => onModelTuned(server.id, updated)}
							onClose={onCloseTuning}
						/>
					</div>
				{/if}
			{/each}
		</div>
	{:else if loadedModelsList.length === 0}
		<p class="text-xs text-muted-foreground text-center py-4">
			Test the connection to discover available models.
		</p>
	{/if}
</div>
