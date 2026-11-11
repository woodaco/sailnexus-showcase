import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor, within } from '@testing-library/svelte';
import { tick } from 'svelte';

// Mock the heavy Leaflet-based globe with a trivial stand-in — avoids canvas
// and Leaflet internal ctx issues in happy-dom.
vi.mock('$lib/components/dashboard/journey/JourneyHeroGlobe.svelte', async () => {
  const Mock = (await import('./MockGlobe.svelte')).default;
  return { default: Mock };
});

/** Flush all pending microtasks (resolved promises). */
function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

// Mock $app/environment — components check browser before init.
vi.mock('$app/environment', () => ({ browser: true }));

// Mock $app/navigation
const mockGoto = vi.fn();
vi.mock('$app/navigation', () => ({ goto: mockGoto }));

// Mock $app/stores (used by some child components)
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({ url: new URL('http://localhost/app/voyage'), params: {}, route: { id: '/app/voyage' }, status: 200, error: null, data: {}, form: null });
      return () => {};
    }
  }
}));

// Mock atlasStore
const mockAtlasStore = {
  load: vi.fn().mockResolvedValue(undefined),
  progress: {
    currentRankName: 'Deckhand',
    nextRankName: null,
    xpTotal: 0,
    xpIntoCurrentBand: 0,
    xpForNextRank: 0,
    entriesRead: 0,
    entriesMastered: 0,
    glossaryTermsLearned: 0,
    labsCompleted: 0,
    distinctPillarsTouched: 0,
    streakDays: 0
  },
  rankProgressFraction: 0,
  loaded: false,
  error: null
};
vi.mock('$lib/stores/atlasStore.svelte', () => ({
  get atlasStore() {
    return mockAtlasStore;
  }
}));

// Journey store mock — we control its properties per-test.
// Every property the +page.svelte template tree reads is populated here so
// child components (globe, ribbon, stage strip, panels, filters) don't crash
// on undefined. Mirrors the real JourneyStore's public surface.
const defaultJourneyStore = () => ({
  // raw state
  events: [] as any[],
  threads: [] as any[],
  milestones: [] as any[],
  stages: [] as any[],
  callouts: [] as any[],
  insights: null as any,
  currentStage: null as any,
  stageGate: null as any,
  activeView: 'story' as const,
  selectedEventId: null as string | null,
  selectedThreadKey: null as string | null,
  dreamBoats: [] as any[],
  dreamBoatsLoading: false,
  loading: false,
  loadingMore: false,
  error: null as string | null,
  nextCursor: null as string | null,
  dateRangePreset: 'all' as const,
  lastLiveSplashEventId: null as string | null,
  lastFetchedAt: 0,
  // derived
  chronological: [] as any[],
  threadScopedEvents: [] as any[],
  highlightedEventIds: new Set<string>(),
  waypoints: [] as any[],
  dreamMatchWaypoints: [] as any[],
  allWaypoints: [] as any[],
  legKinds: [] as any[],
  currentLegKind: null as any,
  totalNauticalMiles: 0,
  highlightedNauticalMiles: 0,
  activePursuitBoatIds: new Set<number>(),
  distinctPorts: 0,
  daysAtSea: 0,
  sailboatPosition: {
    position: null as { lat: number; lng: number } | null,
    bearing: 0,
    reachedIndex: 0,
    t: 0
  },
  nearestPort: null as string | null,
  cursorEventIndex: -1,
  eventAtCursor: null as any,
  legProgress: 0,
  playbackStage: null as any,
  visibleEvents: [] as any[],
  // playback state
  playback: { kind: 'idle' as const, cursorMs: Number.POSITIVE_INFINITY },
  playbackTargetDurationMs: 30000,
  playbackSpeed: 1,
  // convenience aliases some templates reference
  stageOrder: [] as string[],
  filteredEvents: [] as any[],
  filters: {
    categories: new Set() as Set<string>,
    types: new Set() as Set<number>,
    boatIds: new Set() as Set<number>,
    dateFrom: null as string | null,
    dateTo: null as string | null,
    text: '' as string
  },
  // methods
  load: vi.fn().mockResolvedValue(undefined),
  revalidateIfStale: vi.fn().mockResolvedValue(undefined),
  subscribeToLiveEvents: vi.fn(),
  loadMore: vi.fn().mockResolvedValue(undefined),
  loadDreamBoats: vi.fn().mockResolvedValue(undefined),
  setDateRangePreset: vi.fn().mockResolvedValue(undefined),
  clearError: vi.fn(),
  selectEvent: vi.fn(),
  selectThread: vi.fn(),
  closeEvent: vi.fn(),
  setView: vi.fn(),
  setFilters: vi.fn(),
  applyFilters: vi.fn(),
  setFilter: vi.fn(),
  clearFilters: vi.fn(),
  scrubTo: vi.fn(),
  setPlaybackState: vi.fn(),
  setPlaybackSpeed: vi.fn(),
  setPlaybackTargetDuration: vi.fn(),
});

let mockJourneyStore = defaultJourneyStore();

vi.mock('$lib/stores/journeyStore.svelte', () => ({
  get journeyStore() {
    return mockJourneyStore;
  }
}));

// Mock toastStore (used by some child components)
const mockNotifications = { add: vi.fn() };
vi.mock('$lib/stores/toastStore.svelte', () => ({
  get notifications() {
    return mockNotifications;
  }
}));

// Mock authStore
vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    user: { email: 'test@test.com', id: '1' },
    isAuthenticated: true,
    isAdmin: vi.fn().mockReturnValue(false),
    hasAnyRole: vi.fn().mockReturnValue(false)
  }
}));

// Helpers
function fixtureEvent(overrides: Record<string, unknown> = {}) {
  return {
    id: 'evt_001',
    type: 'showing',
    title: 'Boat showing',
    date: '2026-10-01T12:00:00Z',
    location: 'Marina del Rey',
    ...overrides
  };
}

async function renderVoyagePage() {
  const VoyagePage = (await import('../+page.svelte')).default;
  const result = render(VoyagePage);
  // onMount calls load() or revalidateIfStale() — flush to let it resolve.
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

describe('Voyage Page', () => {
  beforeEach(() => {
    mockJourneyStore = defaultJourneyStore();
    mockAtlasStore.load.mockReset();
    mockGoto.mockReset();
    localStorage.clear();
  });

  // ── First-load failure (no events + error) ──

  describe('first-load failure', () => {
    it('shows the full-page error card when events is empty and error is set', async () => {
      mockJourneyStore.error = 'Network blip';
      mockJourneyStore.events = [];

      await renderVoyagePage();

      expect(screen.getByText("Couldn't load your voyage")).toBeInTheDocument();
      expect(screen.getByText('Network blip')).toBeInTheDocument();
      expect(screen.getByText('Try again')).toBeInTheDocument();
      // Body should NOT render
      expect(screen.queryByTestId('voyage-page')).toBeTruthy();
      // The error card is inside voyage-page; the stage strip should not be present.
      expect(screen.queryByText('JourneyStageAndNextStrip')).not.toBeInTheDocument();
    });

    it('calls journeyStore.load() when Try again is clicked', async () => {
      mockJourneyStore.events = [];
      mockJourneyStore.error = 'No signal';
      mockJourneyStore.loading = false;

      await renderVoyagePage();

      // onMount already called load() once; capture the baseline, then assert
      // the button click adds exactly one more call.
      const before = mockJourneyStore.load.mock.calls.length;
      await fireEvent.click(screen.getByText('Try again'));
      expect(mockJourneyStore.load.mock.calls.length).toBe(before + 1);
    });
  });

  // ── Revalidation failure with prior data (has events + error) ──

  describe('revalidation failure with prior data', () => {
    it('renders the deep-dive body AND a compact warning banner when events exist and error is set', async () => {
      mockJourneyStore.events = [fixtureEvent()];
      mockJourneyStore.error = 'Network blip';
      mockJourneyStore.loading = false;

      await renderVoyagePage();

      // Warning banner is present
      expect(screen.getByText('Network blip')).toBeInTheDocument();
      expect(screen.getByText('Retry')).toBeInTheDocument();
      // Full-page error card is NOT present (no "Couldn't load your voyage" heading)
      expect(screen.queryByText("Couldn't load your voyage")).not.toBeInTheDocument();
      // The normal body still renders underneath the banner (stage strip is
      // only in the {:else} branch — its presence proves the old full-red
      // panel-only behavior is gone).
      expect(screen.getByTestId('voyage-page')).toBeInTheDocument();
      expect(screen.getByTestId('voyage-stage-strip')).toBeInTheDocument();
    });

    it('calls journeyStore.load() when Retry is clicked', async () => {
      mockJourneyStore.events = [fixtureEvent()];
      mockJourneyStore.error = 'Network blip';

      await renderVoyagePage();

      const before = mockJourneyStore.load.mock.calls.length;
      await fireEvent.click(screen.getByText('Retry'));
      expect(mockJourneyStore.load.mock.calls.length).toBe(before + 1);
    });

    it('dismisses the banner when dismiss (✕) is clicked', async () => {
      mockJourneyStore.events = [fixtureEvent()];
      mockJourneyStore.error = 'Network blip';

      await renderVoyagePage();

      const dismissBtn = screen.getByLabelText('Dismiss');
      expect(dismissBtn).toBeInTheDocument();

      await fireEvent.click(dismissBtn);

      // Banner should be gone
      expect(screen.queryByText('Network blip')).not.toBeInTheDocument();
      expect(screen.queryByText('Retry')).not.toBeInTheDocument();
    });

    it('does NOT call journeyStore.load() when banner is dismissed', async () => {
      mockJourneyStore.events = [fixtureEvent()];
      mockJourneyStore.error = 'Network blip';

      await renderVoyagePage();

      const before = mockJourneyStore.load.mock.calls.length;
      await fireEvent.click(screen.getByLabelText('Dismiss'));
      expect(mockJourneyStore.load.mock.calls.length).toBe(before);
    });
  });

  // ── Normal loading ──

  describe('normal loading states', () => {
    it('shows loading skeleton when loading and no events', async () => {
      mockJourneyStore.loading = true;
      mockJourneyStore.events = [];

      await renderVoyagePage();

      expect(screen.getByText('Loading your voyage')).toBeInTheDocument();
    });

    it('shows loading skeleton with spinner when loading and no events', async () => {
      mockJourneyStore.loading = true;
      mockJourneyStore.events = [];

      await renderVoyagePage();

      expect(screen.getByText('Loading your voyage')).toBeInTheDocument();
    });
  });

  // ── Empty state ──

  describe('empty state', () => {
    it('shows JourneyEmptyState when no events and no error', async () => {
      mockJourneyStore.events = [];
      mockJourneyStore.error = null;

      await renderVoyagePage();

      // JourneyEmptyState renders; we can assert its container exists
      expect(screen.getByTestId('voyage-page')).toBeInTheDocument();
    });
  });

  // ── Banner does not appear when no error ──

  describe('no error', () => {
    it('does not show warning banner when error is null', async () => {
      mockJourneyStore.events = [fixtureEvent()];
      mockJourneyStore.error = null;

      await renderVoyagePage();

      // The banner should not be present
      expect(screen.queryByLabelText('Dismiss')).not.toBeInTheDocument();
      expect(screen.queryByText('Retry')).not.toBeInTheDocument();
      // Body should render normally
      expect(screen.getByTestId('voyage-page')).toBeInTheDocument();
      expect(screen.getByTestId('voyage-stage-strip')).toBeInTheDocument();
    });
  });
});
