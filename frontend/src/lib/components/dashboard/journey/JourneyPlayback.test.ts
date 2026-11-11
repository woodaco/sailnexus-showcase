import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createJourneyPlayback, __test__ } from './JourneyPlayback';
import type { JourneyEvent } from '$lib/types/journey';
import type { journeyStore as RealStore } from '$lib/stores/journeyStore.svelte';
import { DEFAULT_PLAYBACK_DURATION_MS } from './journeyConstants';

// Minimal shape that the playback engine actually touches. We cast to the
// real store type so the engine accepts it.
function makeStubStore(events: JourneyEvent[]): {
  store: typeof RealStore;
  getState: () => { kind: string; cursorMs: number };
} {
  const chronological = events
    .slice()
    .sort((a, b) => new Date(a.timestamp).getTime() - new Date(b.timestamp).getTime());

  const state = {
    playback: { kind: 'idle', cursorMs: Number.POSITIVE_INFINITY } as {
      kind: string;
      cursorMs: number;
      speed?: number;
    },
    chronological,
    playbackTargetDurationMs: DEFAULT_PLAYBACK_DURATION_MS,
    playbackSpeed: 1,
    setPlaybackState(next: { kind: string; cursorMs: number; speed?: number }) {
      state.playback = next;
    },
    parkPlayback() {
      state.playback = { kind: 'idle', cursorMs: Number.POSITIVE_INFINITY };
    }
  };

  return {
    store: state as unknown as typeof RealStore,
    getState: () => state.playback
  };
}

function mkEvent(id: string, iso: string): JourneyEvent {
  return {
    id,
    type: 10,
    category: 0,
    timestamp: iso,
    title: id,
    subtitle: null,
    description: null,
    location: { latitude: 0, longitude: 0, displayName: id },
    boat: null,
    search: null,
    threadKey: null,
    stageAtEvent: null,
    metadata: {},
    icon: 'Circle',
    gradientFrom: 'ocean-400',
    gradientTo: 'aqua-400',
    actionUrl: null,
    isMilestone: false,
    milestoneCode: null
  } as unknown as JourneyEvent;
}

const FOUR_DAY_VOYAGE = [
  mkEvent('a', '2024-01-01T00:00:00Z'),
  mkEvent('b', '2024-01-02T00:00:00Z'),
  mkEvent('c', '2024-01-03T00:00:00Z'),
  mkEvent('d', '2024-01-04T00:00:00Z')
];

beforeEach(() => {
  // Pin RAF to a no-op so state transitions don't schedule async work during tests.
  vi.stubGlobal('requestAnimationFrame', () => 0);
  vi.stubGlobal('cancelAnimationFrame', () => {});
});

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('computeBounds', () => {
  it('returns null for < 2 events', () => {
    const { store } = makeStubStore([FOUR_DAY_VOYAGE[0]]);
    expect(__test__.computeBounds(store)).toBeNull();
  });

  it('returns null when span is < 1s', () => {
    const { store } = makeStubStore([
      mkEvent('a', '2024-01-01T00:00:00.000Z'),
      mkEvent('b', '2024-01-01T00:00:00.500Z')
    ]);
    expect(__test__.computeBounds(store)).toBeNull();
  });

  it('returns bounds with sorted unique timestamps', () => {
    const { store } = makeStubStore(FOUR_DAY_VOYAGE);
    const bounds = __test__.computeBounds(store);
    expect(bounds).not.toBeNull();
    expect(bounds!.waypointTimestamps).toHaveLength(4);
    expect(bounds!.first).toBe(new Date('2024-01-01T00:00:00Z').getTime());
    expect(bounds!.last).toBe(new Date('2024-01-04T00:00:00Z').getTime());
    expect(bounds!.spanMs).toBe(3 * 86_400_000);
  });

  it('deduplicates identical timestamps', () => {
    const { store } = makeStubStore([
      mkEvent('a', '2024-01-01T00:00:00Z'),
      mkEvent('b', '2024-01-01T00:00:00Z'),
      mkEvent('c', '2024-01-02T00:00:00Z')
    ]);
    const bounds = __test__.computeBounds(store);
    expect(bounds!.waypointTimestamps).toHaveLength(2);
  });
});

describe('JourneyPlayback state machine', () => {
  it('play() from idle transitions to playing at bounds.first', () => {
    const { store, getState } = makeStubStore(FOUR_DAY_VOYAGE);
    const playback = createJourneyPlayback(store);
    playback.play();
    const s = getState();
    expect(s.kind).toBe('playing');
    expect(s.cursorMs).toBe(new Date('2024-01-01T00:00:00Z').getTime());
  });

  it('play() from ended restarts from bounds.first (Replay semantics)', () => {
    const { store, getState } = makeStubStore(FOUR_DAY_VOYAGE);
    const playback = createJourneyPlayback(store);
    // Simulate the engine arriving at end-of-voyage.
    store.setPlaybackState({
      kind: 'ended',
      cursorMs: new Date('2024-01-04T00:00:00Z').getTime()
    });
    playback.play();
    expect(getState().kind).toBe('playing');
    expect(getState().cursorMs).toBe(new Date('2024-01-01T00:00:00Z').getTime());
  });

  it('play() from paused resumes at the paused cursor', () => {
    const { store, getState } = makeStubStore(FOUR_DAY_VOYAGE);
    const playback = createJourneyPlayback(store);
    const midpoint = new Date('2024-01-02T12:00:00Z').getTime();
    store.setPlaybackState({ kind: 'paused', cursorMs: midpoint });
    playback.play();
    expect(getState().kind).toBe('playing');
    expect(getState().cursorMs).toBe(midpoint);
  });

  it('pause() from playing transitions to paused at same cursor', () => {
    const { store, getState } = makeStubStore(FOUR_DAY_VOYAGE);
    const playback = createJourneyPlayback(store);
    playback.play();
    const cursor = getState().cursorMs;
    playback.pause();
    expect(getState().kind).toBe('paused');
    expect(getState().cursorMs).toBe(cursor);
  });

  it('replay() always restarts at bounds.first', () => {
    const { store, getState } = makeStubStore(FOUR_DAY_VOYAGE);
    const playback = createJourneyPlayback(store);
    const mid = new Date('2024-01-03T00:00:00Z').getTime();
    store.setPlaybackState({ kind: 'paused', cursorMs: mid });
    playback.replay();
    expect(getState().kind).toBe('playing');
    expect(getState().cursorMs).toBe(new Date('2024-01-01T00:00:00Z').getTime());
  });

  it('scrubTo() clamps cursor within bounds', () => {
    const { store, getState } = makeStubStore(FOUR_DAY_VOYAGE);
    const playback = createJourneyPlayback(store);
    const before = new Date('2023-01-01T00:00:00Z').getTime();
    const after = new Date('2030-01-01T00:00:00Z').getTime();

    playback.scrubTo(before);
    expect(getState().kind).toBe('scrubbing');
    expect(getState().cursorMs).toBe(new Date('2024-01-01T00:00:00Z').getTime());

    playback.scrubTo(after);
    expect(getState().cursorMs).toBe(new Date('2024-01-04T00:00:00Z').getTime());
  });

  it('play() on a voyage with < 2 events is a no-op', () => {
    const { store, getState } = makeStubStore([FOUR_DAY_VOYAGE[0]]);
    const playback = createJourneyPlayback(store);
    playback.play();
    expect(getState().kind).toBe('idle');
  });

  it('play() when parked at or past bounds.last treats play as Replay', () => {
    const { store, getState } = makeStubStore(FOUR_DAY_VOYAGE);
    const playback = createJourneyPlayback(store);
    store.setPlaybackState({
      kind: 'paused',
      cursorMs: new Date('2024-01-04T12:00:00Z').getTime() // past end
    });
    playback.play();
    expect(getState().cursorMs).toBe(new Date('2024-01-01T00:00:00Z').getTime());
  });
});
