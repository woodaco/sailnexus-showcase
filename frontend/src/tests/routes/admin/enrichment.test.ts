import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

if (!Element.prototype.animate) {
  (Element.prototype as unknown as { animate: () => unknown }).animate = function () {
    return {
      cancel() {}, finish() {}, pause() {}, play() {}, reverse() {},
      onfinish: null, finished: Promise.resolve(), currentTime: 0, playState: 'finished'
    };
  };
}

function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/admin/enrichment'),
        params: {},
        route: { id: '/admin/enrichment' },
        status: 200, error: null, data: {}, form: null
      });
      return () => {};
    }
  }
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn(),
    scoped: () => ({ error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() })
  }
}));

const scraperConnectionMock = {
  on: vi.fn(),
  off: vi.fn()
};

vi.mock('$lib/services/signalrService.svelte', () => ({
  signalrService: {
    get scraperConnection() {
      return scraperConnectionMock;
    }
  }
}));

// Mutable backing state for the store mock.
const storeState = {
  jobs: [] as unknown[],
  page: 1,
  pageSize: 25,
  totalCount: 0,
  totalPages: 0,
  filter: { page: 1, pageSize: 25 },
  selectedJob: null as unknown,
  stats: null as unknown,
  loading: false,
  error: null as string | null
};

vi.mock('$lib/stores/enrichmentStore.svelte', () => ({
  enrichmentStore: {
    get jobs() { return storeState.jobs; },
    get page() { return storeState.page; },
    get pageSize() { return storeState.pageSize; },
    get totalCount() { return storeState.totalCount; },
    get totalPages() { return storeState.totalPages; },
    get filter() { return storeState.filter; },
    get selectedJob() { return storeState.selectedJob; },
    get stats() { return storeState.stats; },
    get loading() { return storeState.loading; },
    get error() { return storeState.error; },
    refresh: vi.fn().mockResolvedValue(undefined),
    loadStats: vi.fn().mockResolvedValue(undefined),
    loadJob: vi.fn().mockResolvedValue(null),
    selectJob: vi.fn(),
    setPage: vi.fn(),
    applyEvent: vi.fn(),
    approve: vi.fn().mockResolvedValue(null),
    reject: vi.fn().mockResolvedValue(null),
    cancel: vi.fn().mockResolvedValue(null),
    retry: vi.fn().mockResolvedValue(null)
  }
}));

import { enrichmentStore } from '$lib/stores/enrichmentStore.svelte';
import EnrichmentPage from '../../../routes/admin/enrichment/+page.svelte';
import { ScraperHubMethods } from '$lib/constants/signalr';

describe('Admin Enrichment Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    storeState.jobs = [];
    storeState.totalCount = 0;
    storeState.totalPages = 0;
    storeState.selectedJob = null;
    storeState.stats = null;
    storeState.loading = false;
    storeState.error = null;
  });

  it('renders the page content', async () => {
    // The "Boat enrichment" page title lives in the parent +layout.svelte
    // (AdminPageHeader), not in +page.svelte which is rendered here in
    // isolation. Assert on content the page component itself owns — the
    // Jobs/Moderation and Stage Durations tab triggers.
    render(EnrichmentPage);
    await tick();
    await flushPromises();
    await waitFor(() => {
      expect(screen.getByText('Jobs & Moderation')).toBeInTheDocument();
      expect(screen.getByText('Stage Durations')).toBeInTheDocument();
    });
  });

  it('refreshes jobs and stats on mount', async () => {
    render(EnrichmentPage);
    await tick();
    await flushPromises();
    expect(enrichmentStore.refresh).toHaveBeenCalled();
    expect(enrichmentStore.loadStats).toHaveBeenCalled();
  });

  it('wires SignalR listener for EnrichmentJobStatusChanged', async () => {
    render(EnrichmentPage);
    await tick();
    await flushPromises();
    expect(scraperConnectionMock.on).toHaveBeenCalledWith(
      ScraperHubMethods.EnrichmentJobStatusChanged,
      expect.any(Function)
    );
  });

});
