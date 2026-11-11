<script lang="ts">
	import { onMount } from 'svelte';
	import { RefreshCw } from '@lucide/svelte';
	import type { LlmServer, DiscoveredModel } from '$lib/types/llmServer';
	import type { LlmProvider } from '$lib/types/llmProvider';
	import type { ModelTypeRouteDto, ModelTypeRouteEntry } from '$lib/types/modelTypeRoute';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('ModelTypeRoutingPanel');

	import {
		MODEL_TYPES,
		type DragState,
		type EditableRoute,
		type ModelTypeKey
	} from './model-routing/modelRoutingTypes';
	import {
		getDefaultCloudModel,
		getModelForServerType
	} from './model-routing/modelRoutingHelpers';
	import RoutingHeader from './model-routing/RoutingHeader.svelte';
	import RoutingTypeLane from './model-routing/RoutingTypeLane.svelte';
	import RoutingHowItWorks from './model-routing/RoutingHowItWorks.svelte';

	interface Props {
		servers: LlmServer[];
		embeddingEnabled: boolean;
		embeddingDimension: number;
		embeddingTimeoutSeconds: number;
		visionEnabled: boolean;
		onTypeSettingsChange: (field: string, value: boolean | number) => void;
	}

	let {
		servers,
		embeddingEnabled,
		embeddingDimension,
		embeddingTimeoutSeconds,
		visionEnabled,
		onTypeSettingsChange
	}: Props = $props();

	// Route chains per model type
	let routes = $state<ModelTypeRouteDto[]>([]);
	let editableRoutes = $state<Map<string, EditableRoute[]>>(new Map());
	let cloudProviders = $state<LlmProvider[]>([]);
	let discoveredModels = $state<DiscoveredModel[]>([]);

	// UI state
	let loading = $state(true);
	let saving = $state<string | null>(null);
	let showAddMenu = $state<string | null>(null);
	let showDetails = $state(false);

	// Drag state
	let dragState = $state<DragState | null>(null);
	let dragOverIndex = $state<number | null>(null);

	let dirtyTypes = $state<Set<string>>(new Set());

	// Lifecycle

	onMount(() => {
		Promise.all([loadRoutes(), loadCloudProviders()]).then(() => {
			loading = false;
		});
		// Model discovery can take 30-60s — don't block the UI
		loadDiscoveredModels();

		function handleClickOutside(e: MouseEvent) {
			if (showAddMenu && !(e.target as Element)?.closest?.('[data-add-menu]')) {
				showAddMenu = null;
			}
		}
		document.addEventListener('click', handleClickOutside);

		return () => {
			document.removeEventListener('click', handleClickOutside);
		};
	});

	// Refresh enrichment data when the server list grows.
	let prevServerIds = '';
	$effect(() => {
		const ids = (servers ?? []).map((s) => s.id).sort().join(',');
		if (ids && ids !== prevServerIds) {
			prevServerIds = ids;
			loadDiscoveredModels();
		}
	});

	// Keep editable routes in sync with live server health/enabled status
	$effect(() => {
		if (!servers?.length || loading) return;
		const serverMap = new Map(servers.map((s) => [s.id, s]));
		let changed = false;

		for (const [, entries] of editableRoutes) {
			for (let i = 0; i < entries.length; i++) {
				const entry = entries[i];
				if (entry.targetType !== 'LocalServer' || !entry.serverId) continue;
				const liveServer = serverMap.get(entry.serverId);
				if (!liveServer) continue;

				if (
					entry.serverHealthStatus !== liveServer.healthStatus ||
					entry.serverIsEnabled !== liveServer.isEnabled ||
					entry.serverName !== liveServer.name ||
					entry.serverUrl !== liveServer.url
				) {
					entries[i] = {
						...entry,
						serverHealthStatus: liveServer.healthStatus,
						serverIsEnabled: liveServer.isEnabled,
						serverName: liveServer.name,
						serverUrl: liveServer.url
					};
					changed = true;
				}
			}
		}

		if (changed) {
			editableRoutes = new Map(editableRoutes);
		}
	});

	// Data Loading

	async function loadRoutes() {
		try {
			const response = await apiService.get<ModelTypeRouteDto[]>('/api/modeltyperoute');
			if (response.success && response.data) {
				routes = response.data;
				syncEditableRoutes();
			}
		} catch (err) {
			log.warn('Model type routes load failed (may not exist yet)', { error: String(err) });
		}
	}

	async function loadCloudProviders() {
		try {
			const response = await apiService.get<LlmProvider[]>('/api/llmprovider');
			if (response.success && response.data) {
				cloudProviders = Array.isArray(response.data) ? response.data : [];
			}
		} catch (err) {
			log.warn('Cloud providers load failed', { error: String(err) });
			cloudProviders = [];
		}
	}

	let discoveryInFlight: Promise<void> | null = null;
	let discoveryCachedUntil = 0;

	async function loadDiscoveredModels(force = false): Promise<void> {
		if (!force && Date.now() < discoveryCachedUntil) return;
		if (discoveryInFlight) return discoveryInFlight;
		discoveryInFlight = (async () => {
			try {
				const response = await apiService.get<DiscoveredModel[]>('/api/llmserver/discover-models');
				if (response.success && response.data) {
					discoveredModels = response.data;
					discoveryCachedUntil = Date.now() + 10_000;
				}
			} catch (err) {
				log.warn('Model discovery failed; dropdown will use cached entries', { error: String(err) });
			} finally {
				discoveryInFlight = null;
			}
		})();
		return discoveryInFlight;
	}

	function syncEditableRoutes() {
		const map = new Map<string, EditableRoute[]>();
		for (const mt of MODEL_TYPES) {
			const typeRoutes = routes
				.filter((r) => r.modelType === mt.key)
				.sort((a, b) => a.priority - b.priority)
				.map((r): EditableRoute => ({
					id: r.id,
					targetType: r.targetType,
					serverId: r.serverId,
					serverName: r.serverName,
					serverUrl: r.serverUrl,
					serverHealthStatus: r.serverHealthStatus,
					serverIsEnabled: r.serverIsEnabled,
					providerId: r.providerId,
					providerName: r.providerName,
					providerType: r.providerType,
					providerIsEnabled: r.providerIsEnabled,
					isEnabled: r.isEnabled,
					modelId: r.modelId
				}));
			map.set(mt.key, typeRoutes);
		}
		editableRoutes = map;
		dirtyTypes = new Set();
	}

	function getRoutesForType(modelType: string): EditableRoute[] {
		return editableRoutes.get(modelType) ?? [];
	}

	function getAvailableServers(modelType: string): LlmServer[] {
		const currentRoutes = getRoutesForType(modelType);
		const usedServerIds = new Set(
			currentRoutes.filter((r) => r.targetType === 'LocalServer').map((r) => r.serverId)
		);
		return (servers ?? []).filter((s) => !usedServerIds.has(s.id));
	}

	function getAvailableProviders(modelType: string): LlmProvider[] {
		const currentRoutes = getRoutesForType(modelType);
		const usedProviderIds = new Set(
			currentRoutes.filter((r) => r.targetType === 'CloudProvider').map((r) => r.providerId)
		);
		return cloudProviders.filter(
			(p) => p.providerType?.toLowerCase() !== 'local' && !usedProviderIds.has(p.id)
		);
	}

	// Chain mutations

	function markDirty(modelType: string) {
		dirtyTypes.add(modelType);
		dirtyTypes = new Set(dirtyTypes);
	}

	function addServerToChain(modelType: string, server: LlmServer) {
		const current = getRoutesForType(modelType);
		const autoModel = getModelForServerType(discoveredModels, server.id, modelType);
		const newEntry: EditableRoute = {
			targetType: 'LocalServer',
			serverId: server.id,
			serverName: server.name,
			serverUrl: server.url,
			serverHealthStatus: server.healthStatus,
			serverIsEnabled: server.isEnabled,
			isEnabled: true,
			modelId: autoModel ?? undefined
		};
		editableRoutes.set(modelType, [...current, newEntry]);
		editableRoutes = new Map(editableRoutes);
		markDirty(modelType);
		showAddMenu = null;
	}

	function addProviderToChain(modelType: string, provider: LlmProvider) {
		const current = getRoutesForType(modelType);
		const autoModel = getDefaultCloudModel(cloudProviders, provider.id, modelType);
		const newEntry: EditableRoute = {
			targetType: 'CloudProvider',
			providerId: provider.id,
			providerName: provider.name,
			providerType: provider.providerType,
			providerIsEnabled: provider.isEnabled,
			isEnabled: true,
			modelId: autoModel ?? undefined
		};
		editableRoutes.set(modelType, [...current, newEntry]);
		editableRoutes = new Map(editableRoutes);
		markDirty(modelType);
		showAddMenu = null;
	}

	function removeFromChain(modelType: string, index: number) {
		const current = getRoutesForType(modelType);
		editableRoutes.set(modelType, current.filter((_, i) => i !== index));
		editableRoutes = new Map(editableRoutes);
		markDirty(modelType);
	}

	function toggleRouteEnabled(modelType: string, index: number) {
		const current = getRoutesForType(modelType);
		current[index] = { ...current[index], isEnabled: !current[index].isEnabled };
		editableRoutes.set(modelType, [...current]);
		editableRoutes = new Map(editableRoutes);
		markDirty(modelType);
	}

	function setRouteModel(modelType: string, index: number, modelId: string | undefined) {
		const current = getRoutesForType(modelType);
		current[index] = { ...current[index], modelId: modelId || undefined };
		editableRoutes.set(modelType, [...current]);
		editableRoutes = new Map(editableRoutes);
		markDirty(modelType);
	}

	function cloneRoutesFromTextGeneration(targetKey: string) {
		const source = editableRoutes.get('TextGeneration') ?? [];
		if (source.length === 0) return;
		const cloned: EditableRoute[] = source.map((r) => ({ ...r, id: undefined }));
		editableRoutes.set(targetKey, cloned);
		editableRoutes = new Map(editableRoutes);
		markDirty(targetKey);
	}

	// Drag & Drop

	function handleDragStart(e: DragEvent, modelType: string, index: number) {
		if (!e.dataTransfer) return;
		dragState = { modelType, sourceIndex: index };
		e.dataTransfer.effectAllowed = 'move';
		e.dataTransfer.setData('text/plain', `${modelType}:${index}`);
		const el = e.target as HTMLElement;
		el.style.opacity = '0.4';
	}

	function handleDragEnd(e: DragEvent) {
		const el = e.target as HTMLElement;
		el.style.opacity = '1';
		dragState = null;
		dragOverIndex = null;
	}

	function handleDragOver(e: DragEvent, modelType: string, index: number) {
		if (!dragState || dragState.modelType !== modelType) return;
		e.preventDefault();
		if (e.dataTransfer) e.dataTransfer.dropEffect = 'move';
		dragOverIndex = index;
	}

	function handleDragLeave() {
		dragOverIndex = null;
	}

	function handleDrop(e: DragEvent, modelType: string, targetIndex: number) {
		e.preventDefault();
		if (!dragState || dragState.modelType !== modelType) return;

		const current = [...getRoutesForType(modelType)];
		const sourceIndex = dragState.sourceIndex;
		if (sourceIndex === targetIndex) {
			dragState = null;
			dragOverIndex = null;
			return;
		}

		const [item] = current.splice(sourceIndex, 1);
		current.splice(targetIndex, 0, item);

		editableRoutes.set(modelType, current);
		editableRoutes = new Map(editableRoutes);
		markDirty(modelType);
		dragState = null;
		dragOverIndex = null;
	}

	// Save

	async function saveRoutes(modelType: string) {
		saving = modelType;
		try {
			const current = getRoutesForType(modelType);
			const entries: ModelTypeRouteEntry[] = current.map((r) => ({
				targetType: r.targetType,
				serverId: r.serverId,
				providerId: r.providerId,
				isEnabled: r.isEnabled,
				modelId: r.modelId ?? ''
			}));

			const response = await apiService.put<ModelTypeRouteDto[]>(
				`/api/modeltyperoute/${modelType}`,
				{ routes: entries }
			);

			if (response.success && response.data) {
				routes = [...routes.filter((r) => r.modelType !== modelType), ...response.data];
				const typeRoutes = response.data
					.sort((a, b) => a.priority - b.priority)
					.map((r): EditableRoute => ({
						id: r.id,
						targetType: r.targetType,
						serverId: r.serverId,
						serverName: r.serverName,
						serverUrl: r.serverUrl,
						serverHealthStatus: r.serverHealthStatus,
						serverIsEnabled: r.serverIsEnabled,
						providerId: r.providerId,
						providerName: r.providerName,
						providerType: r.providerType,
						providerIsEnabled: r.providerIsEnabled,
						isEnabled: r.isEnabled,
						modelId: r.modelId
					}));
				editableRoutes.set(modelType, typeRoutes);
				editableRoutes = new Map(editableRoutes);
				dirtyTypes.delete(modelType);
				dirtyTypes = new Set(dirtyTypes);

				const mtLabel = MODEL_TYPES.find((m) => m.key === modelType)?.label ?? modelType;
				notifications.add({
					title: 'Saved',
					message: `${mtLabel} routing chain updated`,
					type: 'success'
				});
			} else {
				notifications.add({
					title: 'Error',
					message: response.error || 'Failed to save routing',
					type: 'error'
				});
			}
		} catch (err) {
			log.error('Failed to save model routing', err);
			notifications.add({ title: 'Error', message: 'Failed to save routing', type: 'error' });
		} finally {
			saving = null;
		}
	}

	async function saveAllDirty() {
		for (const modelType of dirtyTypes) {
			await saveRoutes(modelType);
		}
	}

	// Derived

	let totalRouteCount = $derived(
		MODEL_TYPES.reduce((sum, mt) => sum + getRoutesForType(mt.key).length, 0)
	);

	let hasAnyChanges = $derived(dirtyTypes.size > 0);

	let hasTextGenerationRoutes = $derived(
		(editableRoutes.get('TextGeneration') ?? []).length > 0
	);

	function buildLaneCallbacks(modelTypeKey: ModelTypeKey) {
		return {
			onSave: () => saveRoutes(modelTypeKey),
			onCloneFromText: () => cloneRoutesFromTextGeneration(modelTypeKey),
			onToggleMenu: () => (showAddMenu = showAddMenu === modelTypeKey ? null : modelTypeKey),
			onCloseMenu: () => (showAddMenu = null),
			onAddServer: (server: LlmServer) => addServerToChain(modelTypeKey, server),
			onAddProvider: (provider: LlmProvider) => addProviderToChain(modelTypeKey, provider),
			onSetModel: (index: number, modelId: string | undefined) =>
				setRouteModel(modelTypeKey, index, modelId),
			onRefreshDiscovery: () => loadDiscoveredModels(true),
			onToggleEnabled: (index: number) => toggleRouteEnabled(modelTypeKey, index),
			onRemove: (index: number) => removeFromChain(modelTypeKey, index),
			onDragStart: (e: DragEvent, index: number) => handleDragStart(e, modelTypeKey, index),
			onDragEnd: handleDragEnd,
			onDragOver: (e: DragEvent, index: number) => handleDragOver(e, modelTypeKey, index),
			onDragLeave: handleDragLeave,
			onDrop: (e: DragEvent, index: number) => handleDrop(e, modelTypeKey, index)
		};
	}
</script>

<div class="space-y-4">
	<RoutingHeader
		{totalRouteCount}
		{hasAnyChanges}
		{saving}
		{showDetails}
		onSaveAll={saveAllDirty}
		onToggleDetails={() => (showDetails = !showDetails)}
	/>

	{#if loading}
		<div class="flex items-center justify-center py-8">
			<RefreshCw class="h-5 w-5 animate-spin text-muted-foreground" />
			<span class="ml-2 text-sm text-muted-foreground">Loading routing configuration...</span>
		</div>
	{:else}
		<div class="grid grid-cols-1 2xl:grid-cols-2 gap-4">
			{#each MODEL_TYPES as mt}
				{@const cbs = buildLaneCallbacks(mt.key)}
				<RoutingTypeLane
					{mt}
					typeRoutes={getRoutesForType(mt.key)}
					isDirty={dirtyTypes.has(mt.key)}
					isSaving={saving === mt.key}
					{showDetails}
					{servers}
					{cloudProviders}
					{discoveredModels}
					availServers={getAvailableServers(mt.key)}
					availProviders={getAvailableProviders(mt.key)}
					{dragState}
					{dragOverIndex}
					menuOpen={showAddMenu === mt.key}
					{hasTextGenerationRoutes}
					{embeddingEnabled}
					{embeddingDimension}
					{embeddingTimeoutSeconds}
					{visionEnabled}
					{onTypeSettingsChange}
					onSave={cbs.onSave}
					onCloneFromText={cbs.onCloneFromText}
					onToggleMenu={cbs.onToggleMenu}
					onCloseMenu={cbs.onCloseMenu}
					onAddServer={cbs.onAddServer}
					onAddProvider={cbs.onAddProvider}
					onSetModel={cbs.onSetModel}
					onRefreshDiscovery={cbs.onRefreshDiscovery}
					onToggleEnabled={cbs.onToggleEnabled}
					onRemove={cbs.onRemove}
					onDragStart={cbs.onDragStart}
					onDragEnd={cbs.onDragEnd}
					onDragOver={cbs.onDragOver}
					onDragLeave={cbs.onDragLeave}
					onDrop={cbs.onDrop}
				/>
			{/each}
		</div>

		{#if showDetails}
			<RoutingHowItWorks />
		{/if}
	{/if}
</div>
