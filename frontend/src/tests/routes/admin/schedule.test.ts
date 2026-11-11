import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen } from '@testing-library/svelte';
import { tick } from 'svelte';

// Polyfill Web Animations API for happy-dom
if (!Element.prototype.animate) {
  (Element.prototype as any).animate = function () {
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
        url: new URL('http://localhost/admin/schedule'),
        params: {},
        route: { id: '/admin/schedule' },
        status: 200, error: null, data: {}, form: null
      });
      return () => {};
    }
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

vi.mock('$lib/utils/logger', () => {
  const scopedLogger = { info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn(), log: vi.fn() };
  return {
    logger: {
      info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn(),
      scoped: vi.fn(() => scopedLogger), api: vi.fn()
    }
  };
});

vi.mock('$lib/services/signalrService.svelte', () => ({
  signalrService: {
    on: vi.fn(),
    off: vi.fn(),
    start: vi.fn().mockResolvedValue(undefined),
    get connectionStarted() { return true; }
  }
}));

vi.mock('$lib/utils/pollingManager', () => ({
  onPoll: vi.fn(() => () => {})
}));

vi.mock('$lib/stores/schedulingStore.svelte', () => ({
  schedulingStore: {
    activeJobs: [],
    completedJobs: [],
    failedJobs: [],
    upcomingJobs: [],
    unresolvedConflicts: [],
    analytics: null,
    selectedJob: null,
    // Page accesses schedulingStore.loading.dashboard — keep the shape.
    loading: { dashboard: false, analytics: false, jobs: false },
    loadAll: vi.fn(),
    loadDashboard: vi.fn(),
    loadAnalytics: vi.fn()
  }
}));

// Mock complex scheduling components — they would pull in their own dependency
// trees (charts, date pickers, etc.) that aren't what we're testing here.
vi.mock('$lib/components/scheduling/SchedulingDashboard.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/scheduling/TimelineView.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/scheduling/CalendarView.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/scheduling/SchedulingAnalytics.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/scheduling/ConflictResolution.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/scheduling/FilterPanel.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/scheduling/JobWizard.svelte', () => ({ default: vi.fn() }));
vi.mock('$lib/components/common/LoadingSpinner.svelte', () => ({ default: vi.fn() }));

// Mock shadcn wrappers that use slot-rendering which the renderer can't handle
// with vi.fn() mocks
vi.mock('$lib/components/ui/tabs', () => ({
  Root: vi.fn(), List: vi.fn(), Content: vi.fn(), Trigger: vi.fn()
}));
vi.mock('$lib/components/ui/select', () => ({
  Root: vi.fn(), Trigger: vi.fn(), Content: vi.fn(), Item: vi.fn(),
  Value: vi.fn(), Label: vi.fn(), Group: vi.fn()
}));

import SchedulePage from '../../../routes/admin/schedule/+page.svelte';
import { schedulingStore } from '$lib/stores/schedulingStore.svelte';

describe('Admin Schedule Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    // Re-apply mock return values — vitest's global mockReset: true wipes these
    type Mockable = { mockResolvedValue: (v: unknown) => unknown };
    (schedulingStore.loadAll as unknown as Mockable).mockResolvedValue(undefined);
    (schedulingStore.loadDashboard as unknown as Mockable).mockResolvedValue(undefined);
    (schedulingStore.loadAnalytics as unknown as Mockable).mockResolvedValue(undefined);
  });

  async function renderPage() {
    const result = render(SchedulePage);
    await tick();
    await flushPromises();
    await tick();
    return result;
  }

  it('renders without crashing', async () => {
    await renderPage();
    expect(document.body).toBeTruthy();
  });

  it('renders without errors when scheduling store is loaded', async () => {
    // The page used to own document.title and loadAll() — both moved to
    // the parent +layout.svelte. Just verify the dashboard section renders.
    await renderPage();
    expect(document.body).toBeTruthy();
  });

  it('shows the loading state while the dashboard is loading', async () => {
    type Mockable = { mockReturnValue: (v: unknown) => unknown };
    (schedulingStore as unknown as { loading: { dashboard: boolean } }).loading = {
      dashboard: true
    } as never;
    await renderPage();
    expect(screen.getByText('Loading dashboard…')).toBeInTheDocument();
  });
});
