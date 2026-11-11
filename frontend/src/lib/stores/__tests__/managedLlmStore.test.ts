// Tests for managedLlmStore — managed LLM instance and model-file lifecycle.

import { describe, it, expect, beforeEach, vi } from 'vitest';
import type {
  ManagedInstance,
  LlmModelFile,
  CreateInstanceRequest,
  UpdateInstanceRequest,
  CatalogEntry,
  DockerEngine,
  EngineCapacity
} from '$lib/types/managedLlm';

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn(),
    getPaged: vi.fn(),
    post: vi.fn(),
    put: vi.fn(),
    delete: vi.fn()
  },
  extractResponseData: <T,>(response: { success?: boolean; data?: unknown }): T | null => {
    if (!response?.success || !response.data) return null;
    return response.data as T;
  }
}));

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: {
    success: vi.fn(),
    error: vi.fn(),
    warning: vi.fn(),
    info: vi.fn(),
    boat: vi.fn(),
    clear: vi.fn(),
    add: vi.fn()
  },
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
  boat: vi.fn(),
  clear: vi.fn()
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    info: vi.fn(),
    warn: vi.fn(),
    error: vi.fn(),
    debug: vi.fn(),
    scoped: vi.fn(() => ({
      info: vi.fn(),
      warn: vi.fn(),
      error: vi.fn(),
      debug: vi.fn()
    }))
  }
}));

import { apiService } from '$lib/services/apiService';
import { notifications } from '$lib/stores/toastStore.svelte';
import { managedLlmStore } from '../managedLlmStore.svelte';

const mockedApi = vi.mocked(apiService);
const mockedNotifications = vi.mocked(notifications);

function makeInstance(overrides: Partial<ManagedInstance> = {}): ManagedInstance {
  return {
    id: 1,
    name: 'qwen-7b',
    variant: 'Cuda',
    status: 'Stopped',
    hostPort: 18080,
    containerId: null,
    contextSize: 4096,
    parallel: 1,
    gpuLayers: 32,
    embeddingMode: false,
    rerankerMode: false,
    mainGpuIndex: null,
    additionalArgs: null,
    memoryLimitBytes: 0,
    cpuLimit: 0,
    capabilities: 'text',
    cacheTypeK: 'F16',
    cacheTypeV: 'F16',
    flashAttention: true,
    threads: 4,
    threadsBatch: 4,
    batchSize: 512,
    uBatchSize: 512,
    tensorSplit: null,
    useMlock: false,
    noMmap: false,
    lastStartedAt: null,
    lastStoppedAt: null,
    lastError: null,
    restartCount: 0,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
    modelFile: null,
    mmprojModelFile: null,
    mmprojReady: 'NotConfigured',
    engineId: null,
    tensorSplitGpuRefs: null,
    llmServerId: 99,
    ...overrides
  } as ManagedInstance;
}

function makeModelFile(overrides: Partial<LlmModelFile> = {}): LlmModelFile {
  return {
    id: 1,
    fileName: 'qwen-7b-Q4_K_M.gguf',
    sizeBytes: 4_000_000_000,
    sha256: 'abc',
    quantization: 'Q4_K_M',
    sourceUrl: 'https://example.com/file',
    downloadStatus: 'Completed',
    downloadProgress: 100,
    createdAt: '2026-01-01T00:00:00Z',
    ...overrides
  } as unknown as LlmModelFile;
}

describe('managedLlmStore', () => {
  beforeEach(() => {
    managedLlmStore.reset();
    vi.clearAllMocks();
  });

  describe('initial state', () => {
    it('starts empty', () => {
      expect(managedLlmStore.instances).toEqual([]);
      expect(managedLlmStore.instancesTotalCount).toBe(0);
      expect(managedLlmStore.modelFiles).toEqual([]);
      expect(managedLlmStore.modelFilesTotalCount).toBe(0);
      expect(managedLlmStore.catalog).toEqual([]);
      expect(managedLlmStore.catalogTotalCount).toBe(0);
      expect(managedLlmStore.runtimeAvailable).toBeNull();
      expect(managedLlmStore.loading).toBe(false);
      expect(managedLlmStore.dockerEngines).toEqual([]);
    });
  });

  describe('loadInstances()', () => {
    it('populates instances on success', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [makeInstance({ id: 1 }), makeInstance({ id: 2, name: 'llama-13b' })],
        totalCount: 2, totalPages: 1, page: 1, pageSize: 20
      } as never);

      await managedLlmStore.loadInstances();

      expect(managedLlmStore.instances).toHaveLength(2);
      expect(managedLlmStore.instances[1].name).toBe('llama-13b');
    });

    it('leaves instances empty when getPaged returns no items', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: null as never,
        totalCount: 0, totalPages: 1, page: 1, pageSize: 20
      } as never);

      await managedLlmStore.loadInstances();
      expect(managedLlmStore.instances).toEqual([]);
    });

    it('records the backend totalCount for instances (paginated subset)', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [makeInstance({ id: 1 }), makeInstance({ id: 2 })],
        totalCount: 37, totalPages: 2, page: 1, pageSize: 20
      } as never);

      await managedLlmStore.loadInstances();
      expect(managedLlmStore.instances).toHaveLength(2);
      expect(managedLlmStore.instancesTotalCount).toBe(37);
    });

    it('falls back to items length when totalCount is absent', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [makeInstance({ id: 1 }), makeInstance({ id: 2, name: 'b' }), makeInstance({ id: 3, name: 'c' })],
        totalPages: 1, page: 1, pageSize: 20
      } as never);

      await managedLlmStore.loadInstances();
      expect(managedLlmStore.instancesTotalCount).toBe(3);
    });
  });

  describe('loadModelFiles()', () => {
    it('records the backend totalCount for model files (paginated subset)', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [makeModelFile({ id: 1 }), makeModelFile({ id: 2, fileName: 'b.gguf' })],
        totalCount: 37, totalPages: 2, page: 1, pageSize: 20
      } as never);

      await managedLlmStore.loadModelFiles();
      expect(managedLlmStore.modelFiles).toHaveLength(2);
      expect(managedLlmStore.modelFilesTotalCount).toBe(37);
    });
  });

  describe('loadCatalog()', () => {
    it('records the backend totalCount for the model catalog (paginated subset)', async () => {
      const entry = (id: number): CatalogEntry => ({
        id,
        model: 'qwen-7b',
        quantization: 'Q4_K_M',
        fileName: `qwen-7b-${id}.gguf`,
        sizeBytes: 4_000_000_000,
        sourceUrl: 'https://example.com/file'
      } as unknown as CatalogEntry);
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [entry(1), entry(2)],
        totalCount: 37, totalPages: 2, page: 1, pageSize: 20
      } as never);

      await managedLlmStore.loadCatalog();
      expect(managedLlmStore.catalog).toHaveLength(2);
      expect(managedLlmStore.catalogTotalCount).toBe(37);
    });
  });

  describe('loadDockerEngines()', () => {
    it('records the backend totalCount for docker engines (paginated subset)', async () => {
      const engine = (id: number): DockerEngine => ({
        id,
        name: `engine-${id}`,
        host: '10.0.0.1',
        hostPort: 2375,
        isReachable: true,
        lastError: null,
        gpusJson: '[]',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z'
      } as unknown as DockerEngine);
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [engine(1), engine(2)],
        totalCount: 14, totalPages: 1, page: 1, pageSize: 20
      } as never);

      await managedLlmStore.loadDockerEngines();
      expect(managedLlmStore.dockerEngines).toHaveLength(2);
      expect(managedLlmStore.dockerEnginesTotalCount).toBe(14);
    });

    it('falls back to items length when totalCount is absent', async () => {
      const engine = (id: number): DockerEngine => ({
        id,
        name: `engine-${id}`,
        host: '10.0.0.1',
        hostPort: 2375,
        isReachable: true,
        lastError: null,
        gpusJson: '[]',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z'
      } as unknown as DockerEngine);
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [engine(1), engine(2), engine(3)],
        totalPages: 1, page: 1, pageSize: 20
      } as never);

      await managedLlmStore.loadDockerEngines();
      expect(managedLlmStore.dockerEnginesTotalCount).toBe(3);
    });
  });

  describe('loadEngineCapacities()', () => {
    it('records the backend totalCount for engine capacities (paginated subset)', async () => {
      const capacity = (id: number): EngineCapacity => ({
        id,
        engineId: id,
        totalGpuCount: 4,
        availableGpuCount: 2,
        totalVramBytes: 16_000_000_000,
        availableVramBytes: 8_000_000_000,
        lastUpdated: '2026-01-01T00:00:00Z'
      } as unknown as EngineCapacity);
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [capacity(1), capacity(2)],
        totalCount: 14, totalPages: 1, page: 1, pageSize: 20
      } as never);

      await managedLlmStore.loadEngineCapacities();
      expect(managedLlmStore.engineCapacityTotalCount).toBe(14);
    });

    it('falls back to items length when totalCount is absent', async () => {
      const capacity = (id: number): EngineCapacity => ({
        id,
        engineId: id,
        totalGpuCount: 4,
        availableGpuCount: 2,
        totalVramBytes: 16_000_000_000,
        availableVramBytes: 8_000_000_000,
        lastUpdated: '2026-01-01T00:00:00Z'
      } as unknown as EngineCapacity);
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [capacity(1), capacity(2), capacity(3)],
        totalPages: 1, page: 1, pageSize: 20
      } as never);

      await managedLlmStore.loadEngineCapacities();
      expect(managedLlmStore.engineCapacityTotalCount).toBe(3);
    });
  });

  describe('createInstance()', () => {
    it('appends the new instance and returns the API key on success', async () => {
      const created = makeInstance({ id: 42, name: 'fresh' });
      mockedApi.post.mockResolvedValueOnce({
        success: true,
        data: { instance: created, apiKey: 'sk-fresh-1234' }
      });

      const payload = { name: 'fresh' } as unknown as CreateInstanceRequest;
      const result = await managedLlmStore.createInstance(payload);

      expect(result?.apiKey).toBe('sk-fresh-1234');
      expect(managedLlmStore.instances).toHaveLength(1);
      expect(managedLlmStore.instances[0].id).toBe(42);
      expect(mockedNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success' })
      );
    });

    it('returns null and adds error notification on failure', async () => {
      mockedApi.post.mockResolvedValueOnce({
        success: false,
        error: 'port in use'
      });

      const result = await managedLlmStore.createInstance(
        { name: 'bad' } as unknown as CreateInstanceRequest
      );

      expect(result).toBeNull();
      expect(managedLlmStore.instances).toHaveLength(0);
      expect(mockedNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', message: 'port in use' })
      );
    });
  });

  describe('updateInstance()', () => {
    it('replaces the matching instance in place', async () => {
      // Seed
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [makeInstance({ id: 1, name: 'old' })],
        totalCount: 1, totalPages: 1, page: 1, pageSize: 20
      } as never);
      await managedLlmStore.loadInstances();

      const updated = makeInstance({ id: 1, name: 'renamed' });
      mockedApi.put.mockResolvedValueOnce({
        success: true,
        data: updated
      });

      const result = await managedLlmStore.updateInstance(
        1,
        { name: 'renamed' } as unknown as UpdateInstanceRequest
      );

      expect(result?.name).toBe('renamed');
      expect(managedLlmStore.instances[0].name).toBe('renamed');
    });
  });

  describe('deleteInstance()', () => {
    it('removes the instance from local state on success', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [makeInstance({ id: 1 }), makeInstance({ id: 2 })],
        totalCount: 2, totalPages: 1, page: 1, pageSize: 20
      } as never);
      await managedLlmStore.loadInstances();

      mockedApi.delete.mockResolvedValueOnce({ success: true, data: null });

      await managedLlmStore.deleteInstance(1);

      expect(managedLlmStore.instances).toHaveLength(1);
      expect(managedLlmStore.instances[0].id).toBe(2);
    });

    it('keeps instance and adds error notification on failure', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [makeInstance({ id: 1 })],
        totalCount: 1, totalPages: 1, page: 1, pageSize: 20
      } as never);
      await managedLlmStore.loadInstances();

      mockedApi.delete.mockResolvedValueOnce({
        success: false,
        error: 'still running'
      });

      await managedLlmStore.deleteInstance(1);

      expect(managedLlmStore.instances).toHaveLength(1);
      expect(mockedNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error' })
      );
    });
  });

  describe('startInstance() / stopInstance()', () => {
    it('startInstance fires error toast when API fails', async () => {
      mockedApi.post.mockResolvedValueOnce({
        success: false,
        error: 'docker not running'
      });

      await managedLlmStore.startInstance(1);

      expect(mockedNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Start failed' })
      );
    });

    it('stopInstance is silent on success', async () => {
      mockedApi.post.mockResolvedValueOnce({ success: true, data: null });

      await managedLlmStore.stopInstance(1);

      expect(mockedNotifications.add).not.toHaveBeenCalled();
    });
  });

  describe('downloadFromCatalog()', () => {
    it('upserts the new model file in modelFiles on success', async () => {
      const file = makeModelFile({ id: 7 });
      mockedApi.post.mockResolvedValueOnce({
        success: true,
        data: file
      });

      const result = await managedLlmStore.downloadFromCatalog('qwen-7b');

      expect(result?.id).toBe(7);
      expect(managedLlmStore.modelFiles).toHaveLength(1);
      expect(managedLlmStore.modelFiles[0].id).toBe(7);
    });
  });

  describe('reset()', () => {
    it('returns all collections to their initial empty state', async () => {
      mockedApi.getPaged.mockResolvedValueOnce({
        items: [makeInstance({ id: 99 })],
        totalCount: 1, totalPages: 1, page: 1, pageSize: 20
      } as never);
      await managedLlmStore.loadInstances();
      expect(managedLlmStore.instances.length).toBe(1);

      managedLlmStore.reset();

      expect(managedLlmStore.instances).toEqual([]);
      expect(managedLlmStore.instancesTotalCount).toBe(0);
      expect(managedLlmStore.modelFiles).toEqual([]);
      expect(managedLlmStore.modelFilesTotalCount).toBe(0);
      expect(managedLlmStore.catalog).toEqual([]);
      expect(managedLlmStore.catalogTotalCount).toBe(0);
      expect(managedLlmStore.runtimeAvailable).toBeNull();
    });
  });
});
