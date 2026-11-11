// Tests for modelLabStore — module-level rune store wrapping the
// modelLabService client.

import { describe, it, expect, beforeEach, vi } from 'vitest';
import type {
  ModelLabRun,
  ModelLabRunListItem,
  ModelLabLeaderboardRow,
  ModelLabSourceCapture,
  ModelLabSourceFixture,
  ModelLabModelOption,
  ModelLabRunRequest
} from '$lib/types/modelLab';

vi.mock('$lib/services/modelLabService', () => ({
  startRun: vi.fn(),
  getRun: vi.fn(),
  cancelRun: vi.fn(),
  listRuns: vi.fn(),
  getLeaderboard: vi.fn(),
  listCaptureSources: vi.fn(),
  listFixtureSources: vi.fn(),
  listModelOptions: vi.fn()
}));

import * as svc from '$lib/services/modelLabService';
import {
  startRun,
  loadRun,
  cancelCurrentRun,
  loadHistory,
  loadLeaderboard,
  loadCaptureSources,
  loadFixtureSources,
  loadModelOptions,
  handleModelLabRunStarted,
  handleModelLabModelProgress,
  handleModelLabRunComplete,
  clearCurrentRun,
  reset,
  getCurrentRun,
  getRunProgress,
  getHistory,
  getHistoryTotal,
  getLeaderboard,
  getCaptureSources,
  getCaptureSourcesTotal,
  getFixtureSources,
  getModelOptions,
  getLoading,
  getError
} from '../modelLabStore.svelte';

const mockedSvc = vi.mocked(svc);

function makeRun(overrides: Partial<ModelLabRun> = {}): ModelLabRun {
  return {
    id: 1,
    runGuid: 'guid-1',
    createdAt: '2026-04-01T00:00:00Z',
    createdByUserId: null,
    sourceType: 'capture',
    domReplayCaptureId: null,
    fixtureKey: null,
    templateKey: 'boat-listing-v1',
    sourceUrl: null,
    sourceHash: null,
    groundTruth: null,
    status: 'pending',
    durationMs: null,
    notes: null,
    warnings: [],
    winners: null,
    results: [],
    batchId: null,
    ...overrides
  };
}

function makeRunListItem(overrides: Partial<ModelLabRunListItem> = {}): ModelLabRunListItem {
  return {
    id: 1,
    runGuid: 'guid-1',
    createdAt: '2026-04-01T00:00:00Z',
    sourceType: 'capture',
    sourceLabel: null,
    templateKey: 'boat-listing-v1',
    status: 'completed',
    durationMs: 1234,
    modelCount: 3,
    bestAccuracyPct: 85,
    bestModelId: 'gpt-4o',
    ...overrides
  };
}

function makeLeaderboardRow(overrides: Partial<ModelLabLeaderboardRow> = {}): ModelLabLeaderboardRow {
  return {
    modelId: 'gpt-4o',
    providerId: 1,
    providerName: 'OpenAI',
    runCount: 5,
    avgAccuracyPct: 92,
    avgCriticalAccuracyPct: 95,
    avgCompletenessPct: 88,
    avgLatencyMs: 800,
    avgCostUsd: 0.01,
    weightedScore: 0.9,
    ...overrides
  };
}

function makeCapture(overrides: Partial<ModelLabSourceCapture> = {}): ModelLabSourceCapture {
  return {
    captureId: 1,
    url: 'https://example.com/boat',
    domain: 'example.com',
    pageTitle: 'Boat',
    capturedAt: '2026-04-01T00:00:00Z',
    thumbnailBase64: null,
    sizeBytes: 1024,
    hasPromotedFixture: false,
    ...overrides
  };
}

function makeFixture(overrides: Partial<ModelLabSourceFixture> = {}): ModelLabSourceFixture {
  return {
    site: 'yachtworld',
    name: 'fixture-1',
    key: 'yachtworld/fixture-1',
    url: null,
    hasGroundTruth: true,
    notes: null,
    ...overrides
  };
}

function makeModelOption(overrides: Partial<ModelLabModelOption> = {}): ModelLabModelOption {
  return {
    providerId: 1,
    providerName: 'OpenAI',
    providerType: 'openai',
    serverId: null,
    serverName: null,
    modelTag: null,
    modelId: 'gpt-4o',
    displayName: 'GPT-4o',
    contextWindow: 128000,
    inputCostPer1k: 0.005,
    outputCostPer1k: 0.015,
    ...overrides
  } as ModelLabModelOption;
}

describe('modelLabStore', () => {
  beforeEach(() => {
    reset();
    vi.clearAllMocks();
  });

  describe('initial state', () => {
    it('starts empty', () => {
      expect(getCurrentRun()).toBeNull();
      expect(getRunProgress()).toEqual({});
      expect(getHistory()).toEqual([]);
      expect(getHistoryTotal()).toBe(0);
      expect(getLeaderboard()).toEqual([]);
      expect(getCaptureSources()).toEqual([]);
      expect(getCaptureSourcesTotal()).toBe(0);
      expect(getFixtureSources()).toEqual([]);
      expect(getModelOptions()).toEqual([]);
      expect(getLoading()).toBe(false);
      expect(getError()).toBeNull();
    });
  });

  describe('startRun()', () => {
    it('returns the runId from the service on success', async () => {
      mockedSvc.startRun.mockResolvedValueOnce({
        runId: 99,
        runGuid: 'g-99',
        models: []
      } as never);

      const id = await startRun({ templateKey: 't' } as unknown as ModelLabRunRequest);

      expect(id).toBe(99);
      expect(getError()).toBeNull();
      expect(getLoading()).toBe(false);
    });

    it('records the error message and rethrows when service throws', async () => {
      mockedSvc.startRun.mockRejectedValueOnce(new Error('quota exceeded'));

      await expect(
        startRun({ templateKey: 't' } as unknown as ModelLabRunRequest)
      ).rejects.toThrow('quota exceeded');

      expect(getError()).toBe('quota exceeded');
      expect(getLoading()).toBe(false);
    });
  });

  describe('loadRun()', () => {
    it('populates currentRun on success', async () => {
      mockedSvc.getRun.mockResolvedValueOnce(makeRun({ id: 12, status: 'running' }));

      await loadRun(12);

      expect(getCurrentRun()?.id).toBe(12);
      expect(getCurrentRun()?.status).toBe('running');
      expect(getError()).toBeNull();
    });

    it('records error and leaves currentRun null when service throws', async () => {
      mockedSvc.getRun.mockRejectedValueOnce(new Error('not found'));

      await loadRun(404);

      expect(getCurrentRun()).toBeNull();
      expect(getError()).toBe('not found');
    });
  });

  describe('cancelCurrentRun()', () => {
    it('no-ops when there is no current run', async () => {
      await cancelCurrentRun();
      expect(mockedSvc.cancelRun).not.toHaveBeenCalled();
    });

    it('calls service.cancelRun and reloads the run', async () => {
      mockedSvc.getRun.mockResolvedValueOnce(makeRun({ id: 7, status: 'running' }));
      await loadRun(7);

      mockedSvc.cancelRun.mockResolvedValueOnce(undefined);
      mockedSvc.getRun.mockResolvedValueOnce(makeRun({ id: 7, status: 'cancelled' }));

      await cancelCurrentRun();

      expect(mockedSvc.cancelRun).toHaveBeenCalledWith(7);
      expect(getCurrentRun()?.status).toBe('cancelled');
    });
  });

  describe('loadHistory()', () => {
    it('populates history and total on success', async () => {
      mockedSvc.listRuns.mockResolvedValueOnce({
        items: [makeRunListItem({ id: 1 }), makeRunListItem({ id: 2 })],
        totalCount: 42,
        page: 1,
        pageSize: 25,
        totalPages: 2,
        hasMore: true
      });

      await loadHistory({ page: 1 });

      expect(getHistory()).toHaveLength(2);
      expect(getHistoryTotal()).toBe(42);
    });

    it('records error on service failure', async () => {
      mockedSvc.listRuns.mockRejectedValueOnce(new Error('list failed'));

      await loadHistory();

      expect(getError()).toBe('list failed');
      expect(getLoading()).toBe(false);
    });
  });

  describe('loadLeaderboard()', () => {
    it('populates leaderboard on success', async () => {
      mockedSvc.getLeaderboard.mockResolvedValueOnce([
        makeLeaderboardRow({ modelId: 'a' }),
        makeLeaderboardRow({ modelId: 'b' })
      ]);

      await loadLeaderboard();

      expect(getLeaderboard()).toHaveLength(2);
    });
  });

  describe('loadCaptureSources()', () => {
    it('populates captureSources and total on success', async () => {
      mockedSvc.listCaptureSources.mockResolvedValueOnce({
        items: [makeCapture()],
        totalCount: 1,
        page: 1,
        pageSize: 25,
        totalPages: 1,
        hasMore: false
      });

      await loadCaptureSources();

      expect(getCaptureSources()).toHaveLength(1);
      expect(getCaptureSourcesTotal()).toBe(1);
    });
  });

  describe('loadFixtureSources() / loadModelOptions()', () => {
    it('loadFixtureSources populates fixtures', async () => {
      mockedSvc.listFixtureSources.mockResolvedValueOnce([makeFixture()]);
      await loadFixtureSources('boat');
      expect(getFixtureSources()).toHaveLength(1);
    });

    it('loadModelOptions defaults to text capability', async () => {
      mockedSvc.listModelOptions.mockResolvedValueOnce([makeModelOption()]);
      await loadModelOptions();
      expect(mockedSvc.listModelOptions).toHaveBeenCalledWith('text');
      expect(getModelOptions()).toHaveLength(1);
    });
  });

  describe('SignalR handlers', () => {
    it('handleModelLabRunStarted clears progress', () => {
      handleModelLabModelProgress({
        runId: 1,
        modelId: 'gpt-4o',
        status: 'running',
        completed: 1,
        total: 5
      });
      expect(Object.keys(getRunProgress())).toHaveLength(1);

      handleModelLabRunStarted({ runId: 2, runGuid: 'g', models: [] });
      expect(getRunProgress()).toEqual({});
    });

    it('handleModelLabModelProgress updates the keyed entry', () => {
      handleModelLabModelProgress({
        runId: 1,
        modelId: 'm1',
        status: 'running',
        completed: 3,
        total: 10
      });

      expect(getRunProgress()['m1']).toEqual({
        status: 'running',
        completed: 3,
        total: 10
      });
    });

    it('handleModelLabRunComplete reloads the matching current run', async () => {
      mockedSvc.getRun.mockResolvedValueOnce(makeRun({ id: 5, status: 'running' }));
      await loadRun(5);

      mockedSvc.getRun.mockResolvedValueOnce(makeRun({ id: 5, status: 'completed' }));

      handleModelLabRunComplete({ runId: 5, status: 'completed' });

      // Wait for the void-promise reload chain.
      await Promise.resolve();
      await Promise.resolve();
      await Promise.resolve();

      expect(mockedSvc.getRun).toHaveBeenCalledTimes(2);
    });

    it('handleModelLabRunComplete is a no-op for a non-matching runId', () => {
      handleModelLabRunComplete({ runId: 999, status: 'completed' });
      expect(mockedSvc.getRun).not.toHaveBeenCalled();
    });
  });

  describe('clearCurrentRun() / reset()', () => {
    it('clearCurrentRun nulls the current run and clears progress', async () => {
      mockedSvc.getRun.mockResolvedValueOnce(makeRun({ id: 1 }));
      await loadRun(1);
      handleModelLabModelProgress({
        runId: 1,
        modelId: 'm1',
        status: 'running',
        completed: 1,
        total: 1
      });

      clearCurrentRun();

      expect(getCurrentRun()).toBeNull();
      expect(getRunProgress()).toEqual({});
    });

    it('reset wipes all collections', async () => {
      mockedSvc.listRuns.mockResolvedValueOnce({
        items: [makeRunListItem()],
        totalCount: 1,
        page: 1,
        pageSize: 25,
        totalPages: 1,
        hasMore: false
      });
      await loadHistory();
      expect(getHistory().length).toBeGreaterThan(0);

      reset();

      expect(getHistory()).toEqual([]);
      expect(getHistoryTotal()).toBe(0);
      expect(getLeaderboard()).toEqual([]);
      expect(getModelOptions()).toEqual([]);
    });
  });
});
