// Tests for extractionCaptureStore

import * as captureStore from '../extractionCaptureStore.svelte';

// Mock the capture service
vi.mock('$lib/services/extractionCaptureService', () => ({
  getCaptures: vi.fn(),
  getCaptureById: vi.fn(),
  getCapturesByRunId: vi.fn(),
  getCaptureStats: vi.fn(),
  compareCaptures: vi.fn(),
  deleteCapture: vi.fn()
}));

import * as captureService from '$lib/services/extractionCaptureService';

const mockedService = vi.mocked(captureService);

// Helper to reset store state between tests
function resetStoreState() {
  captureStore.clearError();
  captureStore.clearSelectedCapture();
  captureStore.clearComparison();
}

describe('extractionCaptureStore', () => {
  beforeEach(() => {
    resetStoreState();
  });

  describe('initial state', () => {
    it('has empty captures array', () => {
      expect(captureStore.getCaptures()).toEqual([]);
    });

    it('has no selected capture', () => {
      expect(captureStore.getSelectedCapture()).toBeNull();
    });

    it('has no stats', () => {
      expect(captureStore.getStats()).toBeNull();
    });

    it('has no comparison', () => {
      expect(captureStore.getComparison()).toBeNull();
    });

    it('is not loading', () => {
      expect(captureStore.isLoading()).toBe(false);
    });

    it('has no error', () => {
      expect(captureStore.getError()).toBeNull();
    });

    it('has totalCount of 0', () => {
      expect(captureStore.getTotalCount()).toBe(0);
    });
  });

  describe('loadCaptures', () => {
    it('sets loading to true during fetch and false after', async () => {
      mockedService.getCaptures.mockResolvedValue({
        items: [],
        totalCount: 0,
        page: 1,
        pageSize: 20
      } as any);

      const promise = captureStore.loadCaptures();
      expect(captureStore.isLoading()).toBe(true);
      await promise;
      expect(captureStore.isLoading()).toBe(false);
    });

    it('populates captures from successful response', async () => {
      const mockItems = [
        { id: 1, url: 'http://example.com/boat1' },
        { id: 2, url: 'http://example.com/boat2' }
      ];
      mockedService.getCaptures.mockResolvedValue({
        items: mockItems,
        totalCount: 2,
        page: 1,
        pageSize: 20
      } as any);

      await captureStore.loadCaptures();

      expect(captureStore.getCaptures()).toEqual(mockItems);
      expect(captureStore.getTotalCount()).toBe(2);
    });

    it('passes filter to service', async () => {
      mockedService.getCaptures.mockResolvedValue({
        items: [],
        totalCount: 0,
        page: 1,
        pageSize: 20
      } as any);

      const filter = { domain: 'yachtworld.com', page: 2, pageSize: 10 };
      await captureStore.loadCaptures(filter);

      expect(mockedService.getCaptures).toHaveBeenCalledWith(
        expect.objectContaining({ domain: 'yachtworld.com', page: 2, pageSize: 10 })
      );
    });

    it('handles errors and sets error state', async () => {
      mockedService.getCaptures.mockRejectedValue(new Error('Network error'));

      await captureStore.loadCaptures();

      expect(captureStore.getError()).toBe('Network error');
      expect(captureStore.getCaptures()).toEqual([]);
      expect(captureStore.isLoading()).toBe(false);
    });

    it('handles non-Error rejections with fallback message', async () => {
      mockedService.getCaptures.mockRejectedValue('something broke');

      await captureStore.loadCaptures();

      expect(captureStore.getError()).toBe('Failed to load captures');
    });
  });

  describe('loadCaptureById', () => {
    it('loads a single capture by ID', async () => {
      const mockCapture = { id: 42, url: 'http://example.com/boat42', steps: [] };
      mockedService.getCaptureById.mockResolvedValue(mockCapture as any);

      await captureStore.loadCaptureById(42);

      expect(captureStore.getSelectedCapture()).toEqual(mockCapture);
      expect(captureStore.isLoading()).toBe(false);
    });

    it('sets error on failure and clears selectedCapture', async () => {
      mockedService.getCaptureById.mockRejectedValue(new Error('Not found'));

      await captureStore.loadCaptureById(999);

      expect(captureStore.getError()).toBe('Not found');
      expect(captureStore.getSelectedCapture()).toBeNull();
    });
  });

  describe('loadCapturesByRunId', () => {
    it('loads captures for a specific run', async () => {
      const items = [{ id: 10 }, { id: 11 }];
      mockedService.getCapturesByRunId.mockResolvedValue(items as any);

      await captureStore.loadCapturesByRunId(5);

      expect(captureStore.getCaptures()).toEqual(items);
      expect(captureStore.getTotalCount()).toBe(2);
    });

    it('handles errors', async () => {
      mockedService.getCapturesByRunId.mockRejectedValue(new Error('Run not found'));

      await captureStore.loadCapturesByRunId(999);

      expect(captureStore.getError()).toBe('Run not found');
      expect(captureStore.getCaptures()).toEqual([]);
    });
  });

  describe('loadStats', () => {
    it('loads capture statistics', async () => {
      const mockStats = { totalCaptures: 100, successRate: 0.95 };
      mockedService.getCaptureStats.mockResolvedValue(mockStats as any);

      await captureStore.loadStats();

      expect(captureStore.getStats()).toEqual(mockStats);
    });

    it('passes fromDate parameter', async () => {
      mockedService.getCaptureStats.mockResolvedValue({} as any);

      await captureStore.loadStats('2024-01-01');

      expect(mockedService.getCaptureStats).toHaveBeenCalledWith('2024-01-01');
    });

    it('handles errors and sets stats to null', async () => {
      mockedService.getCaptureStats.mockRejectedValue(new Error('Stats unavailable'));

      await captureStore.loadStats();

      expect(captureStore.getError()).toBe('Stats unavailable');
      expect(captureStore.getStats()).toBeNull();
    });
  });

  describe('loadComparison', () => {
    it('loads comparison between two captures', async () => {
      const mockComparison = { captureId1: 1, captureId2: 2, differences: [] };
      mockedService.compareCaptures.mockResolvedValue(mockComparison as any);

      await captureStore.loadComparison(1, 2);

      expect(captureStore.getComparison()).toEqual(mockComparison);
    });

    it('handles errors and clears comparison', async () => {
      mockedService.compareCaptures.mockRejectedValue(new Error('Cannot compare'));

      await captureStore.loadComparison(1, 2);

      expect(captureStore.getError()).toBe('Cannot compare');
      expect(captureStore.getComparison()).toBeNull();
    });
  });

  describe('deleteCapture', () => {
    it('deletes capture and refreshes the list', async () => {
      mockedService.deleteCapture.mockResolvedValue(undefined);
      mockedService.getCaptures.mockResolvedValue({
        items: [],
        totalCount: 0,
        page: 1,
        pageSize: 20
      } as any);

      await captureStore.deleteCapture(42);

      expect(mockedService.deleteCapture).toHaveBeenCalledWith(42);
      // Should have called loadCaptures to refresh
      expect(mockedService.getCaptures).toHaveBeenCalled();
    });

    it('sets error on delete failure', async () => {
      mockedService.deleteCapture.mockRejectedValue(new Error('Delete forbidden'));

      await captureStore.deleteCapture(42);

      expect(captureStore.getError()).toBe('Delete forbidden');
    });
  });

  describe('clearSelectedCapture', () => {
    it('clears selected capture to null', async () => {
      const mockCapture = { id: 1, url: 'http://example.com' };
      mockedService.getCaptureById.mockResolvedValue(mockCapture as any);
      await captureStore.loadCaptureById(1);

      captureStore.clearSelectedCapture();

      expect(captureStore.getSelectedCapture()).toBeNull();
    });
  });

  describe('clearComparison', () => {
    it('clears comparison to null', async () => {
      mockedService.compareCaptures.mockResolvedValue({ differences: [] } as any);
      await captureStore.loadComparison(1, 2);

      captureStore.clearComparison();

      expect(captureStore.getComparison()).toBeNull();
    });
  });

  describe('clearError', () => {
    it('clears error to null', async () => {
      mockedService.getCaptures.mockRejectedValue(new Error('Some error'));
      await captureStore.loadCaptures();
      expect(captureStore.getError()).toBe('Some error');

      captureStore.clearError();

      expect(captureStore.getError()).toBeNull();
    });
  });

  describe('getTotalPages', () => {
    it('calculates total pages from totalCount and pageSize', async () => {
      mockedService.getCaptures.mockResolvedValue({
        items: [],
        totalCount: 45,
        page: 1,
        pageSize: 20
      } as any);

      await captureStore.loadCaptures();

      expect(captureStore.getTotalPages()).toBe(3);
    });
  });

  describe('realtime', () => {
    afterEach(() => {
      captureStore.disableRealtime();
    });

    it('starts disabled', () => {
      expect(captureStore.isRealtimeEnabled()).toBe(false);
    });

    it('can be enabled', () => {
      captureStore.enableRealtime();
      expect(captureStore.isRealtimeEnabled()).toBe(true);
      captureStore.disableRealtime();
    });

    it('can be disabled', () => {
      captureStore.enableRealtime();
      captureStore.disableRealtime();
      expect(captureStore.isRealtimeEnabled()).toBe(false);
    });
  });
});
