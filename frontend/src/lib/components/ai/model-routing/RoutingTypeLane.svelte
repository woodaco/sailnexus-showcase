<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Info, RefreshCw, Save } from '@lucide/svelte';
	import type { LlmServer, DiscoveredModel } from '$lib/types/llmServer';
	import type { LlmProvider } from '$lib/types/llmProvider';
	import type { DragState, EditableRoute, ModelTypeMeta } from './modelRoutingTypes';
	import {
		getModelsForProvider,
		getModelsForRoute,
		isServerBlacklistedForType
	} from './modelRoutingHelpers';
	import RoutingChainEntry from './RoutingChainEntry.svelte';
	import RoutingAddMenu from './RoutingAddMenu.svelte';
	import RoutingTypeSettings from './RoutingTypeSettings.svelte';

	interface Props {
		mt: ModelTypeMeta;
		typeRoutes: EditableRoute[];
		isDirty: boolean;
		isSaving: boolean;
		showDetails: boolean;
		servers: LlmServer[];
		cloudProviders: LlmProvider[];
		discoveredModels: DiscoveredModel[];
		availServers: LlmServer[];
		availProviders: LlmProvider[];
		dragState: DragState | null;
		dragOverIndex: number | null;
		menuOpen: boolean;
		hasTextGenerationRoutes: boolean;
		// Settings
		embeddingEnabled: boolean;
		embeddingDimension: number;
		embeddingTimeoutSeconds: number;
		visionEnabled: boolean;
		// Callbacks
		onSave: () => void;
		onCloneFromText: () => void;
		onToggleMenu: () => void;
		onCloseMenu: () => void;
		onAddServer: (server: LlmServer) => void;
		onAddProvider: (provider: LlmProvider) => void;
		onSetModel: (index: number, modelId: string | undefined) => void;
		onRefreshDiscovery: () => void;
		onToggleEnabled: (index: number) => void;
		onRemove: (index: number) => void;
		onDragStart: (e: DragEvent, index: number) => void;
		onDragEnd: (e: DragEvent) => void;
		onDragOver: (e: DragEvent, index: number) => void;
		onDragLeave: () => void;
		onDrop: (e: DragEvent, index: number) => void;
		onTypeSettingsChange: (field: string, value: boolean | number) => void;
	}

	let {
		mt,
		typeRoutes,
		isDirty,
		isSaving,
		showDetails,
		servers,
		cloudProviders,
		discoveredModels,
		availServers,
		availProviders,
		dragState,
		dragOverIndex,
		menuOpen,
		hasTextGenerationRoutes,
		embeddingEnabled,
		embeddingDimension,
		embeddingTimeoutSeconds,
		visionEnabled,
		onSave,
		onCloneFromText,
		onToggleMenu,
		onCloseMenu,
		onAddServer,
		onAddProvider,
		onSetModel,
		onRefreshDiscovery,
		onToggleEnabled,
		onRemove,
		onDragStart,
		onDragEnd,
		onDragOver,
		onDragLeave,
		onDrop,
		onTypeSettingsChange
	}: Props = $props();

	const TypeIcon = $derived(mt.icon);
</script>

<div class="rounded-xl border {mt.border} transition-all flex flex-col {isDirty ? 'ring-1 ring-amber-500/40' : ''}">
	<!-- Lane Header -->
	<div class="px-4 py-3 {mt.headerBg} border-b {mt.border} rounded-t-xl">
		<div class="flex items-center justify-between">
			<div class="flex items-center gap-2.5">
				<div class="p-1.5 rounded-lg {mt.bg}">
					<TypeIcon class="h-4 w-4 {mt.iconColor}" />
				</div>
				<div>
					<h3 class="text-sm font-semibold {mt.text}">{mt.label}</h3>
					{#if showDetails}
						<p class="text-[10px] text-muted-foreground mt-0.5">{mt.description}</p>
					{/if}
				</div>
			</div>
			<div class="flex items-center gap-1.5">
				{#if typeRoutes.length > 0}
					<Badge variant="outline" class="text-[10px] px-1.5 py-0 h-5 {mt.badgeBg}">
						{typeRoutes.length}
					</Badge>
				{/if}
				{#if isDirty}
					<Button
						size="sm"
						variant="ghost"
						onclick={onSave}
						disabled={isSaving}
						class="h-6 w-6 p-0"
						title="Save {mt.label} routing"
					>
						{#if isSaving}
							<RefreshCw class="h-3 w-3 animate-spin" />
						{:else}
							<Save class="h-3 w-3 text-amber-600 dark:text-amber-400" />
						{/if}
					</Button>
				{/if}
			</div>
		</div>
	</div>

	<!-- Route Entries List -->
	<div class="p-2 flex-1 min-h-[60px] {mt.bg}">
		{#if typeRoutes.length === 0}
			<div class="flex flex-col items-center justify-center py-4 text-center gap-2">
				<div class="p-2 rounded-full bg-muted/40">
					<Info class="h-4 w-4 text-muted-foreground/60" />
				</div>
				<p class="text-xs text-muted-foreground">No routing chain configured</p>
				{#if mt.key === 'ToolCalling' && hasTextGenerationRoutes}
					<Button
						size="sm"
						variant="outline"
						class="h-6 px-2 text-[10px]"
						onclick={onCloneFromText}
					>
						Copy from Text / LLM
					</Button>
					<p class="text-[10px] text-muted-foreground/60">
						or add servers/providers below to build a custom chain
					</p>
				{:else}
					<p class="text-[10px] text-muted-foreground/60">
						Add servers or providers below
					</p>
				{/if}
			</div>
		{:else}
			<div class="space-y-1">
				{#each typeRoutes as route, idx}
					{@const isBlacklisted = route.targetType === 'LocalServer' && isServerBlacklistedForType(servers, route.serverId, mt.key)}
					{@const isDragOver = dragState?.modelType === mt.key && dragOverIndex === idx}
					{@const serverModels = route.targetType === 'LocalServer' ? getModelsForRoute(servers, discoveredModels, route.serverId, mt.key) : []}
					{@const serverHealthy = route.targetType === 'LocalServer' && (route.serverHealthStatus === 'Healthy' || route.serverHealthStatus === 'Degraded')}
					{@const providerModels = route.targetType === 'CloudProvider' ? getModelsForProvider(cloudProviders, route.providerId, mt.key) : []}

					<!-- Drop indicator above -->
					{#if isDragOver && dragState && dragState.sourceIndex > idx}
						<div class="h-0.5 mx-1 rounded-full {mt.dragIndicator} opacity-80"></div>
					{/if}

					<RoutingChainEntry
						{mt}
						{route}
						{idx}
						{isBlacklisted}
						{isDragOver}
						{serverModels}
						{serverHealthy}
						{providerModels}
						{onDragStart}
						{onDragEnd}
						{onDragOver}
						{onDragLeave}
						{onDrop}
						{onSetModel}
						{onRefreshDiscovery}
						{onToggleEnabled}
						{onRemove}
					/>

					<!-- Drop indicator below -->
					{#if isDragOver && dragState && dragState.sourceIndex < idx}
						<div class="h-0.5 mx-1 rounded-full {mt.dragIndicator} opacity-80"></div>
					{/if}
				{/each}
			</div>
		{/if}
	</div>

	<RoutingTypeSettings
		{mt}
		{embeddingEnabled}
		{embeddingDimension}
		{embeddingTimeoutSeconds}
		{visionEnabled}
		{onTypeSettingsChange}
	/>

	<RoutingAddMenu
		{mt}
		typeRouteCount={typeRoutes.length}
		{availServers}
		{availProviders}
		{menuOpen}
		{onToggleMenu}
		{onCloseMenu}
		{onAddServer}
		{onAddProvider}
	/>
</div>
