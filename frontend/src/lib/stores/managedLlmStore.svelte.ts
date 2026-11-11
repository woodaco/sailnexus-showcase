import { apiService, extractResponseData, type ManagedInstanceHealthDto } from '$lib/services/apiService';
import { notifications } from '$lib/stores/toastStore.svelte';
import { logger } from '$lib/utils/logger';
import { WindowEvents } from '$lib/constants/signalr';
import type {
	ManagedInstance,
	LlmModelFile,
	CatalogEntry,
	CreateInstanceRequest,
	UpdateInstanceRequest,
	DownloadFromUrlRequest,
	InstanceStatusChangedEvent,
	InstanceStatsUpdateEvent,
	ModelDownloadProgressEvent,
	DockerEngine,
	CreateDockerEngineRequest,
	UpdateDockerEngineRequest,
	EngineCapacity,
	EngineProbeState,
	EngineProbeStartedEvent,
	EngineProbeProgressEvent,
	EngineProbeCompletedEvent,
	PlanInstanceRequest,
	PlanInstanceResponse
} from '$lib/types/managedLlm';

function createManagedLlmStore() {
	let instances = $state<ManagedInstance[]>([]);
	let instancesTotalCount = $state<number>(0);
	let modelFiles = $state<LlmModelFile[]>([]);
	let modelFilesTotalCount = $state<number>(0);
	let catalog = $state<CatalogEntry[]>([]);
	let catalogTotalCount = $state<number>(0);
	let runtimeAvailable = $state<boolean | null>(null);
	let liveStats = $state<Record<number, { cpuPercent: number; memBytes: number; timestamp: string }>>({});
	let dockerEngines = $state<DockerEngine[]>([]);
	let dockerEnginesTotalCount = $state<number>(0);
	// Keyed by engineId — backend is the sole source of truth, populated
	// from /api/llm/docker-engines/capacity on mount and patched via the
	// EngineCapacityUpdated SignalR event.
	let engineCapacities = $state<Record<number, EngineCapacity>>({});
	let engineCapacityTotalCount = $state<number>(0);
	// Per-engine probe state populated by EngineProbe* SignalR events.
	let probeState = $state<Record<number, EngineProbeState>>({});
	let loading = $state(false);
	let eventHandlersRegistered = false;
	// Track registered window listeners so reset() can fully detach them.
	// Each entry stores the exact event name + handler reference passed to
	// addEventListener so removeEventListener succeeds.
	let registeredListeners: Array<{ event: string; handler: EventListener }> = [];

	function addTrackedListener(event: string, handler: EventListener): void {
		if (typeof window === 'undefined') return;
		window.addEventListener(event, handler);
		registeredListeners.push({ event, handler });
	}
	// Per-instance health snapshots, keyed by instance id. Populated by
	// pollInstanceHealth() called from the Runtime tab on a 5s tick.
	let instanceHealth = $state<Record<number, ManagedInstanceHealthDto>>({});

	async function loadAvailability() {
		const resp = await apiService.get<{ available: boolean }>('/api/llm/managed-instances/runtime-availability');
		if (resp.success) runtimeAvailable = !!resp.data?.available;
	}

	async function loadInstances() {
		try {
			const result = await apiService.getPaged<ManagedInstance>('/api/llm/managed-instances');
			instances = result.items ?? [];
			instancesTotalCount = result.totalCount ?? result.items?.length ?? 0;
		} catch (err) {
			logger.error('Failed to load managed instances', err);
		}
	}

	async function loadModelFiles() {
		try {
			const result = await apiService.getPaged<LlmModelFile>('/api/llm/model-files');
			modelFiles = result.items ?? [];
			modelFilesTotalCount = result.totalCount ?? result.items?.length ?? 0;
		} catch (err) {
			logger.error('Failed to load model files', err);
		}
	}

	async function loadCatalog() {
		try {
			const result = await apiService.getPaged<CatalogEntry>('/api/llm/model-catalog');
			catalog = result.items ?? [];
			catalogTotalCount = result.totalCount ?? result.items?.length ?? 0;
		} catch (err) {
			logger.error('Failed to load model catalog', err);
		}
	}

	async function refreshAll() {
		loading = true;
		try {
			await Promise.all([loadAvailability(), loadInstances(), loadModelFiles(), loadCatalog()]);
		} catch (err) {
			logger.error('Failed to refresh managed LLM state', err);
		} finally {
			loading = false;
		}
	}

	async function createInstance(payload: CreateInstanceRequest): Promise<{ instance: ManagedInstance; apiKey: string } | null> {
		const resp = await apiService.post<{ instance: ManagedInstance; apiKey: string }>(
			'/api/llm/managed-instances', payload,
		);
		if (resp.success) {
			const data = extractResponseData<{ instance: ManagedInstance; apiKey: string }>(resp);
			if (data?.instance) {
				instances = [...instances, data.instance];
				notifications.add({ title: 'Instance created', message: payload.name, type: 'success' });
				return data;
			}
		}
		notifications.add({ title: 'Create failed', message: resp.error ?? 'Unknown error', type: 'error' });
		return null;
	}

	async function rotateApiKey(id: number): Promise<string | null> {
		const resp = await apiService.post<{ instanceId: number; apiKey: string }>(
			`/api/llm/managed-instances/${id}/rotate-api-key`, {},
		);
		if (resp.success) {
			const data = extractResponseData<{ instanceId: number; apiKey: string }>(resp);
			if (data?.apiKey) {
				notifications.add({
					title: 'API key rotated',
					message: 'Container restarting — router picks up the new key on next poll.',
					type: 'success',
				});
				return data.apiKey;
			}
		}
		notifications.add({ title: 'Rotate failed', message: resp.error ?? 'Unknown error', type: 'error' });
		return null;
	}

	async function updateInstance(id: number, payload: UpdateInstanceRequest): Promise<ManagedInstance | null> {
		const resp = await apiService.put<ManagedInstance>(`/api/llm/managed-instances/${id}`, payload);
		if (resp.success) {
			const updated = extractResponseData<ManagedInstance>(resp);
			if (updated) instances = instances.map(i => i.id === id ? updated : i);
			notifications.add({ title: 'Updated', message: 'Config saved — restart to apply', type: 'success' });
			return updated;
		}
		notifications.add({ title: 'Update failed', message: resp.error ?? 'Unknown error', type: 'error' });
		return null;
	}

	async function startInstance(id: number) {
		const resp = await apiService.post(`/api/llm/managed-instances/${id}/start`);
		if (!resp.success) notifications.add({ title: 'Start failed', message: resp.error ?? '', type: 'error' });
	}

	async function stopInstance(id: number) {
		const resp = await apiService.post(`/api/llm/managed-instances/${id}/stop`);
		if (!resp.success) notifications.add({ title: 'Stop failed', message: resp.error ?? '', type: 'error' });
	}

	async function restartInstance(id: number) {
		const resp = await apiService.post(`/api/llm/managed-instances/${id}/restart`);
		if (!resp.success) notifications.add({ title: 'Restart failed', message: resp.error ?? '', type: 'error' });
	}

	async function deleteInstance(id: number) {
		const resp = await apiService.delete(`/api/llm/managed-instances/${id}`);
		if (resp.success) {
			instances = instances.filter(i => i.id !== id);
			notifications.add({ title: 'Instance deleted', message: '', type: 'success' });
		} else {
			notifications.add({ title: 'Delete failed', message: resp.error ?? '', type: 'error' });
		}
	}

	async function downloadFromCatalog(slug: string): Promise<LlmModelFile | null> {
		const resp = await apiService.post<LlmModelFile>('/api/llm/model-files/from-catalog', { slug });
		if (resp.success) {
			const file = extractResponseData<LlmModelFile>(resp);
			if (file) {
				modelFiles = [...modelFiles.filter(m => m.id !== file.id), file];
			}
			return file;
		}
		notifications.add({ title: 'Download failed', message: resp.error ?? '', type: 'error' });
		return null;
	}

	async function downloadFromUrl(request: DownloadFromUrlRequest): Promise<LlmModelFile | null> {
		const resp = await apiService.post<LlmModelFile>('/api/llm/model-files/from-url', request);
		if (resp.success) {
			const file = extractResponseData<LlmModelFile>(resp);
			if (file) modelFiles = [...modelFiles, file];
			return file;
		}
		notifications.add({ title: 'Download failed', message: resp.error ?? '', type: 'error' });
		return null;
	}

	async function quantizeModel(request: { sourceModelFileId: number; quantizationType: string; outputFileName?: string | null; allowRequantize?: boolean }): Promise<LlmModelFile | null> {
		const resp = await apiService.post<LlmModelFile>(
			`/api/llm/model-files/${request.sourceModelFileId}/quantize`,
			{
				quantizationType: request.quantizationType,
				outputFileName: request.outputFileName ?? null,
				allowRequantize: request.allowRequantize ?? false,
			}
		);
		if (resp.success) {
			const file = extractResponseData<LlmModelFile>(resp);
			if (file) modelFiles = [...modelFiles, file];
			notifications.add({ title: 'Quantization started', message: request.quantizationType.toUpperCase(), type: 'success' });
			return file;
		}
		notifications.add({ title: 'Quantization failed', message: resp.error ?? '', type: 'error' });
		return null;
	}

	async function cancelDownload(id: number) {
		await apiService.post(`/api/llm/model-files/${id}/cancel`);
	}

	async function deleteModelFile(id: number) {
		const resp = await apiService.delete(`/api/llm/model-files/${id}`);
		if (resp.success) {
			modelFiles = modelFiles.filter(f => f.id !== id);
		} else {
			notifications.add({ title: 'Delete failed', message: resp.error ?? '', type: 'error' });
		}
	}

	async function refreshModelFilesFromDisk() {
		const resp = await apiService.post<{ added: number }>('/api/llm/model-files/refresh');
		if (resp.success) {
			await loadModelFiles();
			const added = (resp.data as { added?: number } | undefined)?.added ?? 0;
			notifications.add({ title: 'Scan complete', message: `${added} new file(s) adopted`, type: 'info' });
		}
	}

	// ── Docker engines + GPU capacity (Infrastructure tab) ────────────────

	async function loadDockerEngines() {
		try {
			const result = await apiService.getPaged<DockerEngine>('/api/llm/docker-engines');
			dockerEngines = result.items ?? [];
			dockerEnginesTotalCount = result.totalCount ?? result.items?.length ?? 0;
		} catch (err) {
			logger.error('Failed to load docker engines', err);
		}
	}

	async function loadEngineCapacities() {
		try {
			const result = await apiService.getPaged<EngineCapacity>('/api/llm/docker-engines/capacity');
			const items = result.items ?? [];
			const next: Record<number, EngineCapacity> = {};
			for (const c of items) next[c.engineId] = c;
			engineCapacities = next;
			engineCapacityTotalCount = result.totalCount ?? items.length ?? 0;
		} catch (err) {
			logger.error('Failed to load engine capacities', err);
		}
	}

	async function createEngine(payload: CreateDockerEngineRequest): Promise<DockerEngine | null> {
		const resp = await apiService.post<DockerEngine>('/api/llm/docker-engines', payload);
		if (resp.success) {
			const created = extractResponseData<DockerEngine>(resp);
			if (created) dockerEngines = [...dockerEngines, created];
			notifications.add({ title: 'Engine added', message: payload.name, type: 'success' });
			return created;
		}
		notifications.add({ title: 'Add engine failed', message: resp.error ?? '', type: 'error' });
		return null;
	}

	async function updateEngine(id: number, payload: UpdateDockerEngineRequest): Promise<DockerEngine | null> {
		const resp = await apiService.put<DockerEngine>(`/api/llm/docker-engines/${id}`, payload);
		if (resp.success) {
			const updated = extractResponseData<DockerEngine>(resp);
			if (updated) dockerEngines = dockerEngines.map(e => e.id === id ? updated : e);
			return updated;
		}
		notifications.add({ title: 'Update engine failed', message: resp.error ?? '', type: 'error' });
		return null;
	}

	async function deleteEngine(id: number): Promise<boolean> {
		const resp = await apiService.delete(`/api/llm/docker-engines/${id}`);
		if (resp.success) {
			dockerEngines = dockerEngines.filter(e => e.id !== id);
			const next = { ...engineCapacities };
			delete next[id];
			engineCapacities = next;
			return true;
		}
		notifications.add({ title: 'Delete failed', message: resp.error ?? '', type: 'error' });
		return false;
	}

	async function syncModelToEngine(modelFileId: number, engineId: number): Promise<boolean> {
		const resp = await apiService.post(`/api/llm/model-files/${modelFileId}/sync-to-engine/${engineId}`, {});
		if (resp.success) {
			notifications.add({
				title: 'Sync started',
				message: 'Uploading model to engine volume — progress appears on the model card.',
				type: 'info',
			});
			return true;
		}
		notifications.add({ title: 'Sync failed', message: resp.error ?? '', type: 'error' });
		return false;
	}

	/**
	 * Kick off a non-blocking probe. The HTTP response is 202 + probeId;
	 * actual progress and completion arrive via the EngineProbe* SignalR
	 * events, which mutate `probeState[id]` in the handlers below.
	 */
	async function probeEngine(id: number): Promise<boolean> {
		probeState = { ...probeState, [id]: { status: 'running' } };
		const resp = await apiService.post<{ engineId: number; probeId: string; startedAt: string }>(
			`/api/llm/docker-engines/${id}/probe`, {},
		);
		if (!resp.success) {
			probeState = {
				...probeState,
				[id]: { status: 'error', error: resp.error ?? 'Probe enqueue failed' },
			};
			notifications.add({ title: 'Probe failed', message: resp.error ?? '', type: 'error' });
			return false;
		}
		return true;
	}

	async function planInstance(request: PlanInstanceRequest): Promise<PlanInstanceResponse | null> {
		const resp = await apiService.post<PlanInstanceResponse>('/api/llm/docker-engines/plan', request);
		if (!resp.success) return null;
		return extractResponseData<PlanInstanceResponse>(resp);
	}

	/**
	 * Probe one instance's liveness. Used by the Runtime tab's 5s tick to
	 * paint the per-row health badge. Failures are swallowed at the store
	 * layer — a missing/errored entry simply renders as the unknown state.
	 */
	async function refreshInstanceHealth(id: number): Promise<void> {
		const resp = await apiService.getManagedInstanceHealth(id);
		if (resp.success) {
			const data = extractResponseData<ManagedInstanceHealthDto>(resp);
			if (data) instanceHealth = { ...instanceHealth, [id]: data };
		}
	}

	/**
	 * Probe every currently-known instance in parallel. Cheap: each probe
	 * is a single HTTP GET that the backend short-circuits to a status read
	 * unless the instance is supposed to be live.
	 */
	async function refreshAllInstanceHealth(): Promise<void> {
		const ids = instances.map(i => i.id);
		if (ids.length === 0) return;
		await Promise.all(ids.map(refreshInstanceHealth));
	}

	function registerEventHandlers() {
		if (eventHandlersRegistered || typeof window === 'undefined') return;
		eventHandlersRegistered = true;

		addTrackedListener(WindowEvents.managedInstanceStatusChanged, (e) => {
			const ev = (e as CustomEvent<InstanceStatusChangedEvent>).detail;
			if (!ev) return;
			instances = instances.map(i => i.id === ev.id
				? { ...i, status: ev.status, containerId: ev.containerId, hostPort: ev.hostPort, lastError: ev.error, lastStartedAt: ev.lastStartedAt, lastStoppedAt: ev.lastStoppedAt, restartCount: ev.restartCount }
				: i);
		});
		addTrackedListener(WindowEvents.managedInstanceDeleted, (e) => {
			const ev = (e as CustomEvent<{ id: number }>).detail;
			if (!ev) return;
			instances = instances.filter(i => i.id !== ev.id);
		});
		addTrackedListener(WindowEvents.managedInstanceStatsUpdate, (e) => {
			const ev = (e as CustomEvent<InstanceStatsUpdateEvent>).detail;
			if (!ev) return;
			liveStats = { ...liveStats, [ev.id]: { cpuPercent: ev.cpuPercent, memBytes: ev.memBytes, timestamp: ev.timestamp } };
		});
		addTrackedListener(WindowEvents.modelDownloadProgress, (e) => {
			const ev = (e as CustomEvent<ModelDownloadProgressEvent>).detail;
			if (!ev) return;
			modelFiles = modelFiles.map(f => f.id === ev.id
				? { ...f, progressPercent: ev.percent, bytesDownloaded: ev.bytesDownloaded, status: 'Downloading' }
				: f);
		});
		addTrackedListener(WindowEvents.modelDownloadCompleted, (e) => {
			const ev = (e as CustomEvent<{ id: number; displayName: string }>).detail;
			if (!ev) return;
			modelFiles = modelFiles.map(f => f.id === ev.id ? { ...f, status: 'Complete', progressPercent: 100 } : f);
			notifications.add({ title: 'Download complete', message: ev.displayName, type: 'success' });
		});
		addTrackedListener(WindowEvents.modelDownloadFailed, (e) => {
			const ev = (e as CustomEvent<{ id: number; displayName: string; error: string }>).detail;
			if (!ev) return;
			modelFiles = modelFiles.map(f => f.id === ev.id ? { ...f, status: 'Failed', downloadError: ev.error } : f);
			notifications.add({ title: 'Download failed', message: `${ev.displayName}: ${ev.error}`, type: 'error' });
		});
		addTrackedListener(WindowEvents.modelFileDeleted, (e) => {
			const ev = (e as CustomEvent<{ id: number }>).detail;
			if (!ev) return;
			modelFiles = modelFiles.filter(f => f.id !== ev.id);
		});

		// Engine capacity: replace the engineCapacities[engineId] snapshot
		// wholesale — backend always sends a fresh complete snapshot.
		addTrackedListener(WindowEvents.engineCapacityUpdated, (e) => {
			const ev = (e as CustomEvent<EngineCapacity>).detail;
			if (!ev || typeof ev.engineId !== 'number') return;
			engineCapacities = { ...engineCapacities, [ev.engineId]: ev };
		});

		addTrackedListener(WindowEvents.engineProbeStarted, (e) => {
			const ev = (e as CustomEvent<EngineProbeStartedEvent>).detail;
			if (!ev) return;
			probeState = {
				...probeState,
				[ev.engineId]: { status: 'running', probeId: ev.probeId, startedAt: ev.startedAt },
			};
		});
		addTrackedListener(WindowEvents.engineProbeProgress, (e) => {
			const ev = (e as CustomEvent<EngineProbeProgressEvent>).detail;
			if (!ev) return;
			const prev = probeState[ev.engineId] ?? { status: 'running' };
			probeState = {
				...probeState,
				[ev.engineId]: { ...prev, status: 'running', probeId: ev.probeId, stage: ev.stage },
			};
		});
		addTrackedListener(WindowEvents.engineProbeCompleted, (e) => {
			const ev = (e as CustomEvent<EngineProbeCompletedEvent>).detail;
			if (!ev) return;
			probeState = {
				...probeState,
				[ev.engineId]: {
					status: ev.ok ? 'ok' : 'error',
					probeId: ev.probeId,
					error: ev.error ?? undefined,
					gpuCount: ev.gpuCount,
				},
			};
			// The engine row itself just changed (isReachable / lastError /
			// gpusJson). Pull the fresh DTO so the list reflects reality.
			void loadDockerEngines();
			notifications.add({
				title: ev.ok ? 'Engine probed' : 'Engine probe failed',
				message: ev.ok
					? `${ev.gpuCount} GPU(s) detected`
					: (ev.error ?? 'see error'),
				type: ev.ok ? 'success' : 'error',
			});
		});
	}

	/**
	 * Reset all cached managed-LLM data. Idempotent — safe to call when
	 * already empty (e.g. on logout).
	 */
	function reset() {
		// Idempotent teardown of every tracked window listener so a logout
		// fully detaches us from the global event bus. registerEventHandlers()
		// will reattach next time the admin tab mounts.
		if (typeof window !== 'undefined') {
			for (const { event, handler } of registeredListeners) {
				window.removeEventListener(event, handler);
			}
		}
		registeredListeners = [];
		eventHandlersRegistered = false;
		instances = [];
		instancesTotalCount = 0;
		modelFiles = [];
		modelFilesTotalCount = 0;
		catalog = [];
		catalogTotalCount = 0;
		runtimeAvailable = null;
		liveStats = {};
		dockerEngines = [];
		dockerEnginesTotalCount = 0;
		engineCapacities = {};
		engineCapacityTotalCount = 0;
		probeState = {};
		instanceHealth = {};
		loading = false;
	}

	return {
		get instances() { return instances; },
		get instancesTotalCount() { return instancesTotalCount; },
		get modelFiles() { return modelFiles; },
		get modelFilesTotalCount() { return modelFilesTotalCount; },
		get catalog() { return catalog; },
		get catalogTotalCount() { return catalogTotalCount; },
		get runtimeAvailable() { return runtimeAvailable; },
		get liveStats() { return liveStats; },
		get dockerEngines() { return dockerEngines; },
		get dockerEnginesTotalCount() { return dockerEnginesTotalCount; },
		get engineCapacities() { return engineCapacities; },
		get engineCapacityTotalCount() { return engineCapacityTotalCount; },
		get probeState() { return probeState; },
		get instanceHealth() { return instanceHealth; },
		get loading() { return loading; },
		reset,
		loadAvailability,
		loadInstances,
		loadModelFiles,
		loadCatalog,
		refreshAll,
		createInstance,
		rotateApiKey,
		updateInstance,
		startInstance,
		stopInstance,
		restartInstance,
		deleteInstance,
		downloadFromCatalog,
		downloadFromUrl,
		quantizeModel,
		cancelDownload,
		deleteModelFile,
		refreshModelFilesFromDisk,
		loadDockerEngines,
		loadEngineCapacities,
		createEngine,
		updateEngine,
		deleteEngine,
		probeEngine,
		planInstance,
		syncModelToEngine,
		refreshInstanceHealth,
		refreshAllInstanceHealth,
		registerEventHandlers
	};
}

export const managedLlmStore = createManagedLlmStore();
