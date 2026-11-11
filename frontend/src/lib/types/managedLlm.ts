export type ManagedInstanceStatus =
	| 'Stopped'
	| 'Starting'
	| 'Running'
	| 'Stopping'
	| 'Failed'
	| 'Crashed';

export type LlmRuntimeVariant = 'Cpu' | 'Cuda';

// DockerEngine row shape on the wire. TLS PEM material is never returned
// to the client; the three `has*` bools surface whether each cert is set
// so the edit dialog can show "(set)" vs "(not set)" instead of loading
// secret material into the browser.
export interface DockerEngine {
	id: number;
	name: string;
	uri: string;
	isDefault: boolean;
	isReachable: boolean;
	lastChecked: string | null;
	lastError: string | null;
	// JSON-serialized array of GpusJson rows (see GpuCapacitySlot on
	// capacity endpoints for the parsed shape with allocations joined).
	gpusJson: string;
	hasTlsCaCert: boolean;
	hasTlsClientCert: boolean;
	hasTlsClientKey: boolean;
	createdAt: string;
	updatedAt: string;
}

export interface CreateDockerEngineRequest {
	name: string;
	uri: string;
	tlsCaCertPem?: string;
	tlsClientCertPem?: string;
	tlsClientKeyPem?: string;
	isDefault: boolean;
}

// PEM fields: null/undefined = leave alone in edit mode, "" = clear the
// existing value, non-empty = replace. Name/Uri/IsDefault follow the
// same pattern.
export interface UpdateDockerEngineRequest {
	name?: string;
	uri?: string;
	tlsCaCertPem?: string | null;
	tlsClientCertPem?: string | null;
	tlsClientKeyPem?: string | null;
	isDefault?: boolean;
}

// Capacity snapshot endpoint (GET /api/llm/docker-engines/{id}/capacity).
// One row per GPU / MIG slice on the engine; `allocations` is joined from
// ManagedGpuAllocations so the UI never re-derives VRAM math.
export interface EngineCapacity {
	engineId: number;
	gpus: GpuCapacitySlot[];
	sampledAt: string;
}

export interface GpuCapacitySlot {
	ref: string;
	name: string;
	totalMemoryMB: number;
	reservedMemoryMB: number;
	freeMemoryMB: number;
	allocations: EngineGpuAllocation[];
}

export interface EngineGpuAllocation {
	managedInstanceId: number;
	instanceName: string;
	reservedMemoryMB: number;
	createdAt: string;
}

export type EngineProbeStage = 'connect' | 'tls' | 'nvidia-smi' | 'parse';
export type EngineProbeStatus = 'idle' | 'running' | 'ok' | 'error';

export interface EngineProbeState {
	status: EngineProbeStatus;
	stage?: EngineProbeStage;
	probeId?: string;
	startedAt?: string;
	error?: string;
	gpuCount?: number;
}

// Scheduling preview (POST /api/llm/docker-engines/plan). Never writes;
// the create/edit dialogs call this on every form change to show
// admins where an instance would land before they click Create.
export interface PlanInstanceRequest {
	engineId: number | null;
	variant: 'Cpu' | 'Cuda';
	modelSizeBytes: number;
	contextSize: number;
	parallel: number;
	mainGpuIndex: number | null;
	tensorSplit: string | null;
	tensorSplitGpuRefs: string | null;
	excludeInstanceId?: number | null;
}

export interface PlanInstanceResponse {
	feasible: boolean;
	reason: string | null;
	engineId: number;
	slots: PlannedSlot[];
}

export interface PlannedSlot {
	gpuRef: string;
	gpuName: string;
	reservedMemoryMB: number;
	freeAfterMB: number;
}

// SignalR payloads from the EngineProbe* family.
export interface EngineProbeStartedEvent {
	engineId: number;
	probeId: string;
	startedAt: string;
}

export interface EngineProbeProgressEvent {
	engineId: number;
	probeId: string;
	stage: EngineProbeStage;
	timestamp: string;
}

export interface EngineProbeCompletedEvent {
	engineId: number;
	probeId: string;
	ok: boolean;
	error: string | null;
	gpuCount: number;
	completedAt: string;
}

export type KvCacheType = 'F16' | 'Q8_0' | 'Q4_0' | 'Iq4Nl' | 'F32';

export type ModelDownloadStatus =
	| 'NotStarted'
	| 'Downloading'
	| 'Complete'
	| 'Failed'
	| 'Deleted'
	| 'Queued';

export interface ManagedInstanceModel {
	id: number;
	displayName: string;
	fileName: string;
	architecture: string;
	quantization: string;
	sizeBytes: number;
	recommendedContextSize: number | null;
}

export interface ManagedInstance {
	id: number;
	name: string;
	variant: LlmRuntimeVariant;
	status: ManagedInstanceStatus;
	hostPort: number;
	containerId: string | null;
	contextSize: number;
	parallel: number;
	gpuLayers: number;
	embeddingMode: boolean;
	rerankerMode: boolean;
	mainGpuIndex: number | null;
	additionalArgs: string | null;
	memoryLimitBytes: number;
	cpuLimit: number;
	capabilities: string;
	cacheTypeK: KvCacheType;
	cacheTypeV: KvCacheType;
	flashAttention: boolean;
	threads: number;
	threadsBatch: number;
	batchSize: number;
	uBatchSize: number;
	tensorSplit: string | null;
	useMlock: boolean;
	noMmap: boolean;
	lastStartedAt: string | null;
	lastStoppedAt: string | null;
	lastError: string | null;
	restartCount: number;
	createdAt: string;
	updatedAt: string;
	modelFile: ManagedInstanceModel | null;
	mmprojModelFile: ManagedInstanceModel | null;
	mmprojReady: string;
	engineId: number | null;
	tensorSplitGpuRefs: string | null;
	llmServerId: number;
}

export interface CreateInstanceRequest {
	name: string;
	modelFileId: number;
	variant: LlmRuntimeVariant;
	contextSize: number;
	parallel: number;
	gpuLayers: number;
	embeddingMode: boolean;
	rerankerMode: boolean;
	mainGpuIndex: number | null;
	additionalArgs: string | null;
	memoryLimitBytes: number;
	cpuLimit: number;
	capabilities: string[];
	hostPortRangeOverride: number | null;
	cacheTypeK: KvCacheType;
	cacheTypeV: KvCacheType;
	flashAttention: boolean;
	threads: number;
	threadsBatch: number;
	batchSize: number;
	uBatchSize: number;
	tensorSplit: string | null;
	useMlock: boolean;
	noMmap: boolean;
}

export interface UpdateInstanceRequest {
	contextSize: number;
	parallel: number;
	gpuLayers: number;
	embeddingMode: boolean;
	rerankerMode: boolean;
	mainGpuIndex: number | null;
	additionalArgs: string | null;
	memoryLimitBytes: number;
	cpuLimit: number;
	capabilities: string[];
	cacheTypeK: KvCacheType;
	cacheTypeV: KvCacheType;
	flashAttention: boolean;
	threads: number;
	threadsBatch: number;
	batchSize: number;
	uBatchSize: number;
	tensorSplit: string | null;
	useMlock: boolean;
	noMmap: boolean;
}

export interface LlmModelFile {
	id: number;
	displayName: string;
	fileName: string;
	localPath: string;
	sourceUrl: string;
	sha256: string | null;
	sizeBytes: number;
	architecture: string;
	quantization: string;
	recommendedContextSize: number | null;
	supportedCapabilities: string;
	license: string;
	catalogSlug: string | null;
	status: ModelDownloadStatus;
	progressPercent: number;
	bytesDownloaded: number;
	downloadError: string | null;
	createdAt: string;
	updatedAt: string;
}

export interface CatalogEntry {
	slug: string;
	displayName: string;
	architecture: string;
	quantization: string;
	capabilities: string;
	license: string;
	sizeBytes: number;
	recommendedContextSize: number | null;
	sourceUrl: string;
	fileName: string;
	description: string | null;
	existingModelFileId: number | null;
	downloadStatus: ModelDownloadStatus | null;
}

export interface DownloadFromUrlRequest {
	displayName: string;
	sourceUrl: string;
	fileName: string;
	architecture: string | null;
	quantization: string | null;
	capabilities: string[];
	license: string | null;
	recommendedContextSize: number | null;
	sha256: string | null;
}

// SignalR event payloads
export interface InstanceStatusChangedEvent {
	id: number;
	name: string;
	status: ManagedInstanceStatus;
	containerId: string | null;
	hostPort: number;
	error: string | null;
	lastStartedAt: string | null;
	lastStoppedAt: string | null;
	restartCount: number;
}

export interface InstanceStatsUpdateEvent {
	id: number;
	cpuPercent: number;
	memBytes: number;
	timestamp: string;
}

export interface InstanceLogLineEvent {
	id: number;
	line: string;
	stream: 'stdout' | 'stderr';
	timestamp: string;
}

export interface ModelDownloadProgressEvent {
	id: number;
	displayName: string;
	percent: number;
	bytesDownloaded: number;
	totalBytes: number;
	bytesPerSec: number | null;
	etaSeconds: number | null;
}
