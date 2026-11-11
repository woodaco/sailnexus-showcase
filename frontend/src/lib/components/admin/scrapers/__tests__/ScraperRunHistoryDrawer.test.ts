import { render, waitFor, fireEvent } from '@testing-library/svelte';
import { vi, describe, it, expect, beforeEach } from 'vitest';
import ScraperRunHistoryDrawer from '../ScraperRunHistoryDrawer.svelte';
import { WindowEvents } from '$lib/constants/signalr';
import { apiService } from '$lib/services/apiService';

const mockGetScraperRuns = vi.fn();

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    getScraperRuns: vi.fn(),
  },
}));

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: {
    add: vi.fn(),
  },
}));

function makeRun(overrides: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    id: 1,
    scraperId: 1,
    status: 'Success',
    startTime: '2026-01-01T00:00:00Z',
    endTime: '2026-01-01T00:05:00Z',
    itemsFound: 10,
    itemsProcessed: 10,
    itemsAdded: 5,
    itemsUpdated: 3,
    itemsSkipped: 1,
    itemsErrored: 1,
    duration: 'PT5M0S',
    errors: [],
    ...overrides,
  };
}

const pagedResult = {
  items: [makeRun({ id: 1 })],
  totalCount: 1,
  totalPages: 1,
  currentPage: 1,
  pageSize: 20,
};

describe('ScraperRunHistoryDrawer', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    (apiService.getScraperRuns as ReturnType<typeof vi.fn>).mockResolvedValue({
      success: true,
      data: pagedResult,
    });
  });

  describe('scraperRunCompleted window event', () => {
    it('calls loadRuns when a matching scraperRunCompleted event fires', async () => {
      const { container } = render(ScraperRunHistoryDrawer, {
        props: {
          open: true,
          scraperId: 1,
          scraperName: 'Test Scraper',
          onClose: vi.fn(),
        },
      });

      // Wait for the initial loadRuns calls (two $effects fire on mount)
      await waitFor(() => {
        expect(apiService.getScraperRuns).toHaveBeenCalledTimes(2);
      });

      const initialCallCount = (apiService.getScraperRuns as ReturnType<typeof vi.fn>).mock.calls.length;

      // Dispatch a matching event
      const event = new CustomEvent(WindowEvents.scraperRunCompleted, {
        detail: { scraperId: '1', result: { success: true, itemsAdded: 2 } },
      });
      window.dispatchEvent(event);

      // Should have triggered a reload
      await waitFor(() => {
        expect(apiService.getScraperRuns).toHaveBeenCalledTimes(initialCallCount + 1);
      });

      container.remove();
    });

    it('does NOT call loadRuns when the event scraperId does not match', async () => {
      const { container } = render(ScraperRunHistoryDrawer, {
        props: {
          open: true,
          scraperId: 1,
          scraperName: 'Test Scraper',
          onClose: vi.fn(),
        },
      });

      // Wait for the initial loadRuns calls (two $effects fire on mount)
      await waitFor(() => {
        expect(apiService.getScraperRuns).toHaveBeenCalledTimes(2);
      });

      const initialCallCount = (apiService.getScraperRuns as ReturnType<typeof vi.fn>).mock.calls.length;

      // Dispatch an event for a different scraper
      const event = new CustomEvent(WindowEvents.scraperRunCompleted, {
        detail: { scraperId: '99', result: { success: true, itemsAdded: 2 } },
      });
      window.dispatchEvent(event);

      // Should NOT have triggered a reload
      await waitFor(() => {
        expect(apiService.getScraperRuns).toHaveBeenCalledTimes(initialCallCount);
      });

      container.remove();
    });
  });
});
