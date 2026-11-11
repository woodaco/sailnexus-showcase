<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import { onPoll } from '$lib/utils/pollingManager';
	import { Card, CardContent } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import * as AlertDialog from '$lib/components/ui/alert-dialog';
	import { Plus, RefreshCw, Server, Search, Radar } from '@lucide/svelte';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('LocalServersDashboard');
	import type {
		LlmServer,
		CreateLlmServerRequest,
		UpdateLlmServerRequest,
		LlmServerTestResult,
		DiscoveredServer,
		DiscoverServersResponse,
		LlmServerModelConfig,
		LlmModelType,
		LlmModelTypeFlag,
		ModelSyncResult
	} from '$lib/types/llmServer';
	import type { LlmConfiguration } from '$lib/types/llmConfiguration';
	import {
		inferModelTypeFromName,
		parseModelTypeFlags,
		buildModelTypeString
	} from './local-servers/serverHelpers';
	import ServerSummaryCards from './local-servers/ServerSummaryCards.svelte';
	import ServerCard from './local-servers/ServerCard.svelte';
	import CreateServerDialog from './local-servers/CreateServerDialog.svelte';
	import EditServerDialog from './local-servers/EditServerDialog.svelte';
	import DiscoveryDialog from './local-servers/DiscoveryDialog.svelte';

	let servers = $state<LlmServer[]>([]);
	let loading = $state(false);
	let refreshing = $state(false);
	let llmConfig = $state<LlmConfiguration | null>(null);

	let openTuningKey = $state<string | null>(null);
	function toggleTuning(serverId: number, configId: number) {
		const key = `${serverId}:${configId}`;
		openTuningKey = openTuningKey === key ? null : key;
	}

	let showCreateDialog = $state(false);
	let showEditDialog = $state(false);
	let showDeleteDialog = $state(false);
	let selectedServer = $state<LlmServer | null>(null);

	let testingServerId = $state<number | null>(null);
	let togglingMaintenanceId = $state<number | null>(null);

	let discovering = $state(false);
	let showDiscoveryDialog = $state(false);
	let discoveredServers = $state<DiscoveredServer[]>([]);
	let selectedDiscoveredServers = $state<Set<string>>(new Set());
	let addingDiscovered = $state(false);

	let syncingModelsServerId = $state<number | null>(null);
	let deletingModelConfigId = $state<number | null>(null);
	let updatingListModeServerId = $state<number | null>(null);
	let addingModelName = $state<string | null>(null);
	let updatingModelConfigId = $state<number | null>(null);

	let newServer = $state<CreateLlmServerRequest>({
		name: '',
		url: '',
		priority: 1,
		weight: 100,
		maxConcurrentRequests: 4,
		isEnabled: true,
		tags: '',
		notes: '',
		serverType: 'OpenAICompatible'
	});

	let editServer = $state<UpdateLlmServerRequest & { id: number }>({
		id: 0,
		name: '',
		url: '',
		priority: 1,
		weight: 100,
		maxConcurrentRequests: 4,
		isEnabled: true,
		tags: '',
		notes: '',
		serverType: 'OpenAICompatible',
		timeoutSecondsOverride: null
	});

	let unsubscribePoll: (() => void) | undefined;

	function handleMetricsUpdate(event: CustomEvent) {
		const data = event.detail;
		if (data?.serverId && data?.metrics) {
			queueMicrotask(() => {
				const currentServers = servers;
				const index = currentServers.findIndex((s) => s.id === data.serverId);
				if (index !== -1) {
					servers = currentServers.map((s, i) => (i === index ? { ...s, ...data.metrics } : s));
				}
			});
		}
	}

	function handleHealthUpdated(event: CustomEvent) {
		if (loading || updatingListModeServerId !== null) return;
		const data = event.detail as
			| {
					id?: number;
					healthStatus?: string;
					lastResponseTimeMs?: number;
					loadedModels?: string[] | null;
					lastHealthCheck?: string;
			  }
			| undefined;
		if (!data?.id) return;
		queueMicrotask(() => {
			servers = servers.map((s) =>
				s.id === data.id
					? {
							...s,
							healthStatus: (data.healthStatus ?? s.healthStatus) as typeof s.healthStatus,
							lastResponseTimeMs: data.lastResponseTimeMs ?? s.lastResponseTimeMs,
							loadedModels:
								data.loadedModels !== undefined && data.loadedModels !== null
									? data.loadedModels.join(',')
									: s.loadedModels,
							lastHealthCheck: data.lastHealthCheck ?? s.lastHealthCheck
						}
					: s
			);
		});
	}

	function handleConfigChanged(event: CustomEvent) {
		if (
			loading ||
			updatingListModeServerId !== null ||
			addingModelName !== null ||
			syncingModelsServerId !== null ||
			deletingModelConfigId !== null ||
			updatingModelConfigId !== null
		) {
			return;
		}

		const data = event.detail;
		queueMicrotask(() => {
			if (data?.servers) {
				servers = data.servers;
			} else {
				softRefreshServers();
			}
		});
	}

	onMount(async () => {
		await Promise.all([loadServers(), loadLlmConfig()]);

		if (typeof window !== 'undefined') {
			window.addEventListener('llmServerMetricsUpdate', handleMetricsUpdate as EventListener);
			window.addEventListener('llmServersConfigChanged', handleConfigChanged as EventListener);
			window.addEventListener('llmServerHealthUpdated', handleHealthUpdated as EventListener);
		}

		unsubscribePoll = onPoll('medium', () => {
			const operationInProgress =
				loading ||
				showCreateDialog ||
				showEditDialog ||
				updatingListModeServerId !== null ||
				addingModelName !== null ||
				syncingModelsServerId !== null ||
				deletingModelConfigId !== null ||
				updatingModelConfigId !== null;
			if (!operationInProgress) {
				softRefreshServers();
			}
		});
	});

	onDestroy(() => {
		unsubscribePoll?.();
		if (typeof window !== 'undefined') {
			window.removeEventListener('llmServerMetricsUpdate', handleMetricsUpdate as EventListener);
			window.removeEventListener('llmServersConfigChanged', handleConfigChanged as EventListener);
			window.removeEventListener('llmServerHealthUpdated', handleHealthUpdated as EventListener);
		}
	});

	async function loadLlmConfig() {
		try {
			const response = await apiService.getLlmConfiguration();
			if (response.success && response.data) {
				llmConfig = response.data;
			}
		} catch (err) {
			log.warn('LLM configuration load failed (non-fatal)', { error: String(err) });
		}
	}

	async function loadServers() {
		try {
			loading = true;
			const paged = await apiService.getPaged<LlmServer>('/api/llmserver');
			servers = paged.items ?? [];
		} catch (err) {
			log.error('Failed to load LLM servers', err);
			notifications.add({ title: 'Error', message: 'Failed to load LLM servers', type: 'error' });
			servers = [];
		} finally {
			loading = false;
		}
	}

	async function softRefreshServers() {
		try {
			const paged = await apiService.getPaged<LlmServer>('/api/llmserver');
			servers = paged.items ?? [];
		} catch (err) {
			log.warn('Soft refresh failed', { error: String(err) });
		}
	}

	async function refreshServers() {
		try {
			refreshing = true;
			const response = await apiService.post<LlmServer[]>('/api/llmserver/refresh-health');
			if (response.success && response.data) {
				servers = Array.isArray(response.data) ? response.data : [];
			} else {
				await softRefreshServers();
			}
		} finally {
			refreshing = false;
		}
	}

	async function createServer() {
		try {
			loading = true;
			const response = await apiService.post<LlmServer>('/api/llmserver', newServer);
			if (response.success && response.data) {
				const currentServers = Array.isArray(servers) ? servers : [];
				servers = [...currentServers, response.data];
				notifications.add({ title: 'Success', message: 'Server created successfully', type: 'success' });
				resetNewServerForm();
				showCreateDialog = false;
			} else {
				notifications.add({ title: 'Error', message: response.error || 'Failed to create server', type: 'error' });
			}
		} catch (err) {
			log.error('Failed to create LLM server', err);
			notifications.add({ title: 'Error', message: 'Failed to create server', type: 'error' });
		} finally {
			loading = false;
		}
	}

	async function updateServer() {
		if (!editServer.id || loading) return;
		try {
			loading = true;
			const { id } = editServer;

			const updateRequest: Record<string, unknown> = {
				priority: Number(editServer.priority) ?? 10,
				weight: Number(editServer.weight) ?? 100,
				maxConcurrentRequests: Number(editServer.maxConcurrentRequests) ?? 5,
				isEnabled: editServer.isEnabled ?? true
			};

			if (editServer.name) updateRequest.name = editServer.name;
			if (editServer.url) updateRequest.url = editServer.url;
			if (editServer.tags !== undefined && editServer.tags !== null) updateRequest.tags = editServer.tags;
			if (editServer.notes !== undefined && editServer.notes !== null) updateRequest.notes = editServer.notes;
			if (editServer.serverType) updateRequest.serverType = editServer.serverType;
			if (editServer.timeoutSecondsOverride !== undefined) updateRequest.timeoutSecondsOverride = editServer.timeoutSecondsOverride;

			const response = await apiService.put<LlmServer>(`/api/llmserver/${id}`, updateRequest);
			if (response.success && response.data) {
				const updatedData = response.data;
				servers = servers.map((s) => (s.id === id ? updatedData : s));
				notifications.add({ title: 'Success', message: 'Server updated successfully', type: 'success' });
				showEditDialog = false;
				selectedServer = null;
			} else {
				notifications.add({ title: 'Error', message: response.error || 'Failed to update server', type: 'error' });
			}
		} catch (err) {
			log.error('Failed to update LLM server', err);
			notifications.add({ title: 'Error', message: 'Failed to update server', type: 'error' });
		} finally {
			loading = false;
		}
	}

	async function deleteServer() {
		if (!selectedServer) return;
		try {
			loading = true;
			const response = await apiService.delete(`/api/llmserver/${selectedServer.id}`);
			if (response.success) {
				const currentServers = Array.isArray(servers) ? servers : [];
				servers = currentServers.filter((s) => s.id !== selectedServer!.id);
				notifications.add({ title: 'Success', message: 'Server deleted successfully', type: 'success' });
				showDeleteDialog = false;
				selectedServer = null;
			} else {
				notifications.add({ title: 'Error', message: response.error || 'Failed to delete server', type: 'error' });
			}
		} catch (err) {
			log.error('Failed to delete LLM server', err);
			notifications.add({ title: 'Error', message: 'Failed to delete server', type: 'error' });
		} finally {
			loading = false;
		}
	}

	async function testConnection(server: LlmServer) {
		try {
			testingServerId = server.id;
			const response = await apiService.post<LlmServerTestResult>(`/api/llmserver/${server.id}/test`);
			if (response.success && response.data) {
				if (response.data.isHealthy) {
					notifications.add({
						title: 'Connection Successful',
						message: `Response time: ${response.data.responseTimeMs?.toFixed(0)}ms${response.data.loadedModels?.length ? `, Models: ${response.data.loadedModels.join(', ')}` : ''}${response.data.serverVersion ? `, Version: ${response.data.serverVersion}` : ''}`,
						type: 'success'
					});
					await softRefreshServers();
				} else {
					notifications.add({
						title: 'Connection Failed',
						message: response.data.errorMessage || 'Could not connect to server',
						type: 'error'
					});
					await softRefreshServers();
				}
			}
		} catch (err) {
			log.error('LLM server test connection failed', err);
			notifications.add({ title: 'Error', message: 'Failed to test connection', type: 'error' });
		} finally {
			testingServerId = null;
		}
	}

	async function toggleMaintenanceMode(server: LlmServer) {
		try {
			togglingMaintenanceId = server.id;
			const response = await apiService.post<LlmServer>(`/api/llmserver/${server.id}/maintenance`);
			if (response.success && response.data) {
				const updatedServer = response.data;
				servers = servers.map((s) => (s.id === server.id ? updatedServer : s));
				const isNowMaintenance = response.data.healthStatus === 'Maintenance';
				notifications.add({
					title: 'Success',
					message: isNowMaintenance ? 'Server is now in maintenance mode' : 'Server is back online',
					type: 'success'
				});
			}
		} catch (err) {
			log.error('Failed to toggle maintenance mode', err);
			notifications.add({ title: 'Error', message: 'Failed to toggle maintenance mode', type: 'error' });
		} finally {
			togglingMaintenanceId = null;
		}
	}

	async function discoverServers() {
		try {
			discovering = true;
			discoveredServers = [];
			selectedDiscoveredServers = new Set();

			const response = await apiService.post<DiscoverServersResponse>('/api/llmserver/discover', { includeLocalhost: true });

			if (response.success && response.data) {
				if (response.data.success) {
					const existingUrls = new Set(servers.map((s) => s.url.toLowerCase()));
					discoveredServers = response.data.servers.filter((s) => !existingUrls.has(s.url.toLowerCase()));

					if (discoveredServers.length > 0) {
						showDiscoveryDialog = true;
						notifications.add({
							title: 'Discovery Complete',
							message: `Found ${discoveredServers.length} new server(s) in ${(response.data.scanDurationMs / 1000).toFixed(1)}s`,
							type: 'success'
						});
					} else if (response.data.servers.length > 0) {
						notifications.add({
							title: 'Discovery Complete',
							message: `Found ${response.data.servers.length} server(s), but all are already configured`,
							type: 'info'
						});
					} else {
						notifications.add({ title: 'No Servers Found', message: 'No LLM servers were discovered on the network', type: 'info' });
					}
				} else {
					notifications.add({ title: 'Discovery Failed', message: response.data.error || 'Unknown error during discovery', type: 'error' });
				}
			}
		} catch (err) {
			log.error('Server discovery failed', err);
			notifications.add({ title: 'Error', message: 'Failed to discover servers', type: 'error' });
		} finally {
			discovering = false;
		}
	}

	function toggleDiscoveredServerSelection(url: string) {
		const newSet = new Set(selectedDiscoveredServers);
		if (newSet.has(url)) newSet.delete(url);
		else newSet.add(url);
		selectedDiscoveredServers = newSet;
	}

	function selectAllDiscovered() {
		selectedDiscoveredServers = new Set(discoveredServers.map((s) => s.url));
	}

	function deselectAllDiscovered() {
		selectedDiscoveredServers = new Set();
	}

	async function addSelectedDiscoveredServers() {
		if (selectedDiscoveredServers.size === 0) return;
		try {
			addingDiscovered = true;
			const serversToAdd = discoveredServers
				.filter((s) => selectedDiscoveredServers.has(s.url))
				.map((s) => ({
					name: s.name,
					url: s.url,
					serverVersion: s.serverVersion,
					availableModels: s.availableModels,
					priority: s.priority,
					weight: s.weight,
					tags: s.tags
				}));

			const response = await apiService.post<LlmServer[]>('/api/llmserver/add-discovered', serversToAdd);
			if (response.success && response.data) {
				servers = [...servers, ...response.data];
				notifications.add({ title: 'Success', message: `Added ${response.data.length} server(s)`, type: 'success' });
				showDiscoveryDialog = false;
				discoveredServers = [];
				selectedDiscoveredServers = new Set();
			} else {
				notifications.add({ title: 'Error', message: response.error || 'Failed to add servers', type: 'error' });
			}
		} catch (err) {
			log.error('Failed to add discovered servers', err);
			notifications.add({ title: 'Error', message: 'Failed to add discovered servers', type: 'error' });
		} finally {
			addingDiscovered = false;
		}
	}

	async function deleteModelConfig(serverId: number, configId: number) {
		try {
			deletingModelConfigId = configId;
			const response = await apiService.delete(`/api/llmserver/${serverId}/models/${configId}`);
			if (response.success) {
				servers = servers.map((server) =>
					server.id === serverId ? { ...server, modelConfigs: (server.modelConfigs || []).filter((c) => c.id !== configId) } : server
				);
				notifications.add({ title: 'Success', message: 'Model removed', type: 'success' });
				setTimeout(() => softRefreshServers(), 500);
			} else if (response.statusCode === 401) {
				notifications.add({ title: 'Error', message: 'Not authorized', type: 'error' });
			} else {
				notifications.add({ title: 'Error', message: response.error || 'Failed to remove model', type: 'error' });
			}
		} catch (err) {
			log.error('Failed to remove model configuration', err);
			notifications.add({ title: 'Error', message: 'Failed to remove model configuration', type: 'error' });
		} finally {
			deletingModelConfigId = null;
		}
	}

	async function quickAddModel(serverId: number, modelName: string) {
		try {
			addingModelName = modelName;
			const inferredType = inferModelTypeFromName(modelName);
			const response = await apiService.post<LlmServerModelConfig>(`/api/llmserver/${serverId}/models`, {
				modelName,
				modelType: inferredType,
				listMode: 'None',
				isEnabled: true,
				priority: 10
			});

			if (response.success && response.data) {
				const newConfig = response.data;
				servers = servers.map((server) =>
					server.id === serverId ? { ...server, modelConfigs: [...(server.modelConfigs || []), newConfig] } : server
				);
				notifications.add({ title: 'Added', message: `${modelName} configured`, type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: response.error || 'Failed to add model', type: 'error' });
			}
		} catch (err) {
			log.error('Failed to add model', err);
			notifications.add({ title: 'Error', message: 'Failed to add model', type: 'error' });
		} finally {
			addingModelName = null;
		}
	}

	function toggleModelTypeFlag(serverId: number, configId: number, currentTypeString: LlmModelType, flag: LlmModelTypeFlag) {
		if (updatingModelConfigId !== null) return;
		const flags = parseModelTypeFlags(currentTypeString);
		if (flags.has(flag)) flags.delete(flag);
		else flags.add(flag);
		const newType = buildModelTypeString(flags);

		// Optimistic local update
		servers = servers.map((server) => {
			if (server.id === serverId) {
				const modelConfigs = (server.modelConfigs || []).map((config) =>
					config.id === configId ? { ...config, modelType: newType as LlmModelType } : config
				);
				return { ...server, modelConfigs };
			}
			return server;
		});

		updateModelConfig(serverId, configId, { modelType: newType as LlmModelType });
	}

	async function syncModels(serverId: number) {
		try {
			syncingModelsServerId = serverId;
			const response = await apiService.post<ModelSyncResult>(`/api/llmserver/${serverId}/models/sync`);

			if (response.success && response.data) {
				if (response.data.success) {
					if (response.data?.models) {
						const models = response.data.models;
						servers = servers.map((server) => (server.id === serverId ? { ...server, modelConfigs: models } : server));
					}
					notifications.add({
						title: 'Sync Complete',
						message: `Added ${response.data.modelsAdded} models, updated ${response.data.modelsUpdated}`,
						type: 'success'
					});
				} else {
					notifications.add({ title: 'Sync Failed', message: response.data.error || 'Could not sync models from server', type: 'error' });
				}
			}
		} catch (err) {
			log.error('Failed to sync models', err);
			notifications.add({ title: 'Error', message: 'Failed to sync models', type: 'error' });
		} finally {
			syncingModelsServerId = null;
		}
	}

	async function updateListMode(serverId: number, useWhitelist: boolean, useBlacklist: boolean) {
		try {
			updatingListModeServerId = serverId;
			const response = await apiService.put<LlmServer>(`/api/llmserver/${serverId}/list-mode`, {
				useModelWhitelist: useWhitelist,
				useModelBlacklist: useBlacklist
			});

			if (response.success && response.data) {
				if (response.data) {
					servers = servers.map((server) => (server.id === serverId ? response.data! : server));
				}
			}
		} catch (err) {
			log.error('Failed to update list mode', err);
			notifications.add({ title: 'Error', message: 'Failed to update list mode', type: 'error' });
		} finally {
			updatingListModeServerId = null;
		}
	}

	async function updateModelConfig(serverId: number, configId: number, updates: Partial<LlmServerModelConfig>) {
		try {
			updatingModelConfigId = configId;
			const response = await apiService.put<LlmServerModelConfig>(`/api/llmserver/${serverId}/models/${configId}`, updates);

			if (response.success && response.data) {
				const updatedData = response.data;
				servers = servers.map((server) => {
					if (server.id === serverId) {
						const modelConfigs = (server.modelConfigs || []).map((config) =>
							config.id === configId ? { ...config, ...updatedData } : config
						);
						return { ...server, modelConfigs };
					}
					return server;
				});
			}
		} catch (err) {
			log.error('Failed to update model configuration', err);
			notifications.add({ title: 'Error', message: 'Failed to update model configuration', type: 'error' });
		} finally {
			updatingModelConfigId = null;
		}
	}

	function handleModelTuned(serverId: number, updated: LlmServerModelConfig) {
		servers = servers.map((s) =>
			s.id !== serverId
				? s
				: {
						...s,
						modelConfigs: (s.modelConfigs || []).map((c) => (c.id === updated.id ? updated : c))
					}
		);
	}

	function openEditDialog(server: LlmServer) {
		selectedServer = server;
		editServer = {
			id: server.id,
			name: server.name,
			url: server.url,
			priority: server.priority,
			weight: server.weight,
			maxConcurrentRequests: server.maxConcurrentRequests,
			isEnabled: server.operatorEnabled,
			tags: server.tags || '',
			notes: server.notes || '',
			serverType: server.serverType || 'OpenAICompatible',
			timeoutSecondsOverride: server.timeoutSecondsOverride ?? null
		};
		showEditDialog = true;
	}

	function openDeleteDialog(server: LlmServer) {
		selectedServer = server;
		showDeleteDialog = true;
	}

	function resetNewServerForm() {
		newServer = {
			name: '',
			url: '',
			priority: 1,
			weight: 100,
			maxConcurrentRequests: 4,
			isEnabled: true,
			tags: '',
			notes: '',
			serverType: 'OpenAICompatible'
		};
	}

	let totalServers = $derived(Array.isArray(servers) ? servers.length : 0);
	let healthyServers = $derived(Array.isArray(servers) ? servers.filter((s) => s.healthStatus === 'Healthy').length : 0);
	let enabledServers = $derived(Array.isArray(servers) ? servers.filter((s) => s.operatorEnabled).length : 0);
	let totalRequests = $derived(Array.isArray(servers) ? servers.reduce((sum, s) => sum + (s.totalRequestsProcessed || 0), 0) : 0);
</script>

<div class="space-y-6">
	<div class="flex justify-end gap-2">
		<Button variant="outline" onclick={discoverServers} disabled={discovering}>
			{#if discovering}
				<Radar class="h-4 w-4 mr-2 animate-pulse" />
				Scanning...
			{:else}
				<Search class="h-4 w-4 mr-2" />
				Discover
			{/if}
		</Button>
		<Button variant="outline" onclick={refreshServers} disabled={refreshing}>
			<RefreshCw class="h-4 w-4 mr-2 {refreshing ? 'animate-spin' : ''}" />
			Refresh
		</Button>
		<Button onclick={() => (showCreateDialog = true)}>
			<Plus class="h-4 w-4 mr-2" />
			Add Server
		</Button>
	</div>

	<ServerSummaryCards {totalServers} {healthyServers} {enabledServers} {totalRequests} />

	{#if loading && servers.length === 0}
		<Card>
			<CardContent class="py-12 text-center">
				<RefreshCw class="h-8 w-8 animate-spin mx-auto text-muted-foreground" />
				<p class="mt-4 text-muted-foreground">Loading servers...</p>
			</CardContent>
		</Card>
	{:else if servers.length === 0}
		<Card>
			<CardContent class="py-12 text-center">
				<Server class="h-12 w-12 mx-auto text-muted-foreground" />
				<h3 class="mt-4 text-lg font-medium">No local LLM servers configured</h3>
				<p class="mt-2 text-muted-foreground">Add your first local LLM server to get started. Any OpenAI-compatible server works.</p>
				<Button class="mt-4" onclick={() => (showCreateDialog = true)}>
					<Plus class="h-4 w-4 mr-2" />
					Add Server
				</Button>
			</CardContent>
		</Card>
	{:else}
		<div class="grid gap-4">
			{#each servers as server (server.id)}
				<ServerCard
					{server}
					{llmConfig}
					{testingServerId}
					{togglingMaintenanceId}
					{syncingModelsServerId}
					{updatingListModeServerId}
					{updatingModelConfigId}
					{deletingModelConfigId}
					{addingModelName}
					{openTuningKey}
					onTestConnection={testConnection}
					onToggleMaintenance={toggleMaintenanceMode}
					onOpenEdit={openEditDialog}
					onOpenDelete={openDeleteDialog}
					onSyncModels={syncModels}
					onUpdateListMode={updateListMode}
					onQuickAddModel={quickAddModel}
					onToggleModelTypeFlag={toggleModelTypeFlag}
					onUpdateModelConfig={updateModelConfig}
					onDeleteModelConfig={deleteModelConfig}
					onToggleTuning={toggleTuning}
					onCloseTuning={() => (openTuningKey = null)}
					onModelTuned={handleModelTuned}
				/>
			{/each}
		</div>
	{/if}
</div>

<CreateServerDialog
	bind:open={showCreateDialog}
	bind:newServer
	{loading}
	onCancel={() => {
		resetNewServerForm();
		showCreateDialog = false;
	}}
	onCreate={createServer}
/>

<EditServerDialog
	bind:open={showEditDialog}
	bind:editServer
	{selectedServer}
	{llmConfig}
	{loading}
	onCancel={() => {
		showEditDialog = false;
		selectedServer = null;
	}}
	onSave={updateServer}
/>

<DiscoveryDialog
	bind:open={showDiscoveryDialog}
	{discoveredServers}
	{selectedDiscoveredServers}
	{addingDiscovered}
	onCancel={() => {
		showDiscoveryDialog = false;
		discoveredServers = [];
		selectedDiscoveredServers = new Set();
	}}
	onSelectAll={selectAllDiscovered}
	onDeselectAll={deselectAllDiscovered}
	onToggle={toggleDiscoveredServerSelection}
	onAdd={addSelectedDiscoveredServers}
/>

<AlertDialog.Root bind:open={showDeleteDialog}>
	<AlertDialog.Content>
		<AlertDialog.Header>
			<AlertDialog.Title>Delete LLM Server</AlertDialog.Title>
			<AlertDialog.Description>
				Are you sure you want to delete <strong>{selectedServer?.name}</strong>? This action cannot be undone. All
				statistics and configuration for this server will be permanently removed.
			</AlertDialog.Description>
		</AlertDialog.Header>
		<AlertDialog.Footer>
			<AlertDialog.Cancel
				onclick={() => {
					showDeleteDialog = false;
					selectedServer = null;
				}}
			>
				Cancel
			</AlertDialog.Cancel>
			<AlertDialog.Action onclick={() => deleteServer()}>
				{loading ? 'Deleting...' : 'Delete Server'}
			</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
