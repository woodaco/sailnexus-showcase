// Tests for journeyStore — voyage timeline aggregation, paged feed, and
// playback control surface.

import { describe, it, expect, beforeEach, vi } from 'vitest';
import {
  JourneyEventType,
  JourneyEventCategory,
  type JourneyEvent
} from '$lib/types/journey';

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn(),
    post: vi.fn(),
    getJourney: vi.fn(),
    getJourneySummary: vi.fn()
  }
}));

vi.mock('$lib/services/signalrService.svelte', () => ({
  signalrService: {
    notificationConnection: null
  }
}));

vi.mock('$lib/stores/toastStore.svelte', () => ({
  toastStore: { add: vi.fn() },
  notifications: { add: vi.fn() }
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
import { journeyStore } from '../journeyStore.svelte';

const mockedApi = vi.mocked(apiService);

function makeEvent(overrides: Partial<JourneyEvent> = {}): JourneyEvent {
  return {
    id: 'evt-1',
    type: JourneyEventType.BoatViewed,
    category: JourneyEventCategory.Sighting,
    timestamp: '2026-04-01T00:00:00Z',
    title: 'Viewed a boat',
    metadata: {},
    icon: 'eye',
    gradientFrom: '#000',
    gradientTo: '#fff',
    isMilestone: false,
    ...overrides
  };
}

describe('journeyStore', () => {
  beforeEach(() => {
    journeyStore.reset();
    vi.clearAllMocks();
  });

  describe('initial state', () => {
    it('starts empty with story view selected', () => {
      expect(journeyStore.events).toEqual([]);
      expect(journeyStore.threads).toEqual([]);
      expect(journeyStore.milestones).toEqual([]);
      expect(journeyStore.activeView).toBe('story');
      expect(journeyStore.loading).toBe(false);
      expect(journeyStore.error).toBeNull();
      expect(journeyStore.nextCursor).toBeNull();
      expect(journeyStore.selectedEventId).toBeNull();
      expect(journeyStore.selectedThreadKey).toBeNull();
    });

    it('idle playback parks the cursor at +Infinity', () => {
      expect(journeyStore.playback.kind).toBe('idle');
      expect(journeyStore.playback.cursorMs).toBe(Number.POSITIVE_INFINITY);
    });
  });

  describe('load()', () => {
    it('hydrates events, threads, milestones from summary endpoint', async () => {
      mockedApi.getJourneySummary.mockResolvedValueOnce({
        success: true,
        data: {
          events: [makeEvent({ id: 'a' }), makeEvent({ id: 'b' })],
          threads: [],
          milestones: [],
          stages: [],
          insights: {} as never,
          currentStage: 0 as never,
          stageGate: null,
          callouts: []
        }
      });

      await journeyStore.load();

      expect(journeyStore.events).toHaveLength(2);
      expect(journeyStore.error).toBeNull();
      expect(journeyStore.loading).toBe(false);
    });

    it('falls back to paginated feed when summary fails', async () => {
      mockedApi.getJourneySummary.mockResolvedValueOnce({
        success: false,
        message: 'no summary'
      } as never);
      mockedApi.getJourney.mockResolvedValueOnce({
        success: true,
        data: {
          items: [makeEvent({ id: 'p1' })],
          nextCursor: 'cursor-2'
        }
      });

      await journeyStore.load();

      expect(journeyStore.events).toHaveLength(1);
      expect(journeyStore.events[0].id).toBe('p1');
      expect(journeyStore.nextCursor).toBe('cursor-2');
    });

    it('sets error when both summary and feed fail', async () => {
      mockedApi.getJourneySummary.mockResolvedValueOnce({
        success: false,
        message: 'summary down'
      } as never);
      mockedApi.getJourney.mockResolvedValueOnce({
        success: false,
        message: 'feed down'
      } as never);

      await journeyStore.load();

      expect(journeyStore.error).toBe('feed down');
      expect(journeyStore.events).toEqual([]);
    });
  });

  describe('loadMore()', () => {
    it('appends new events and dedupes by id', async () => {
      // Seed two events.
      mockedApi.getJourneySummary.mockResolvedValueOnce({
        success: true,
        data: {
          events: [makeEvent({ id: 'a' }), makeEvent({ id: 'b' })],
          threads: [],
          milestones: [],
          stages: [],
          insights: {} as never,
          currentStage: 0 as never,
          stageGate: null,
          callouts: []
        }
      });
      await journeyStore.load();
      // Set the next cursor so loadMore proceeds.
      // The summary path doesn't set nextCursor — so simulate by using the
      // public API: re-load via the paginated path.
      journeyStore.reset();
      mockedApi.getJourneySummary.mockResolvedValueOnce({
        success: false,
        message: 'force feed path'
      } as never);
      mockedApi.getJourney.mockResolvedValueOnce({
        success: true,
        data: {
          items: [makeEvent({ id: 'a' }), makeEvent({ id: 'b' })],
          nextCursor: 'cursor-2'
        }
      });
      await journeyStore.load();
      expect(journeyStore.nextCursor).toBe('cursor-2');

      mockedApi.getJourney.mockResolvedValueOnce({
        success: true,
        data: {
          // 'b' is a duplicate — dedupe should drop it; 'c' is new.
          items: [makeEvent({ id: 'b' }), makeEvent({ id: 'c' })],
          nextCursor: null
        }
      });

      await journeyStore.loadMore();

      expect(journeyStore.events.map((e) => e.id).sort()).toEqual(['a', 'b', 'c']);
      expect(journeyStore.nextCursor).toBeNull();
    });

    it('no-ops without a cursor', async () => {
      await journeyStore.loadMore();
      expect(mockedApi.getJourney).not.toHaveBeenCalled();
    });
  });

  describe('selection and playback', () => {
    it('selectEvent updates the selected id', () => {
      journeyStore.selectEvent('evt-42');
      expect(journeyStore.selectedEventId).toBe('evt-42');
      journeyStore.selectEvent(null);
      expect(journeyStore.selectedEventId).toBeNull();
    });

    it('selectThread updates the selected key', () => {
      journeyStore.selectThread('thread-x');
      expect(journeyStore.selectedThreadKey).toBe('thread-x');
    });

    it('setPlaybackSpeed ignores zero / negative / non-finite values', () => {
      journeyStore.setPlaybackSpeed(2);
      expect(journeyStore.playbackSpeed).toBe(2);

      journeyStore.setPlaybackSpeed(0);
      expect(journeyStore.playbackSpeed).toBe(2);

      journeyStore.setPlaybackSpeed(-1);
      expect(journeyStore.playbackSpeed).toBe(2);

      journeyStore.setPlaybackSpeed(Number.NaN);
      expect(journeyStore.playbackSpeed).toBe(2);
    });

    it('scrubTo transitions playback to scrubbing kind', () => {
      journeyStore.scrubTo(1234);
      expect(journeyStore.playback).toEqual({ kind: 'scrubbing', cursorMs: 1234 });
    });

    it('parkPlayback resets to idle at +Infinity', () => {
      journeyStore.scrubTo(500);
      journeyStore.parkPlayback();
      expect(journeyStore.playback.kind).toBe('idle');
      expect(journeyStore.playback.cursorMs).toBe(Number.POSITIVE_INFINITY);
    });
  });

  describe('reset()', () => {
    it('clears all state to defaults', async () => {
      mockedApi.getJourneySummary.mockResolvedValueOnce({
        success: true,
        data: {
          events: [makeEvent()],
          threads: [],
          milestones: [],
          stages: [],
          insights: {} as never,
          currentStage: 0 as never,
          stageGate: null,
          callouts: []
        }
      });
      await journeyStore.load();
      journeyStore.selectEvent('foo');
      journeyStore.selectThread('bar');
      expect(journeyStore.events.length).toBeGreaterThan(0);

      journeyStore.reset();

      expect(journeyStore.events).toEqual([]);
      expect(journeyStore.selectedEventId).toBeNull();
      expect(journeyStore.selectedThreadKey).toBeNull();
      expect(journeyStore.activeView).toBe('story');
      expect(journeyStore.error).toBeNull();
    });
  });
});
