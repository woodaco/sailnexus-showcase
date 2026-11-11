/**
 * Leg-paced playback engine for The Voyage.
 *
 * Every leg between two consecutive events gets an equal share of the user's
 * target wall-time, independent of how many real-world days elapsed between
 * them. That's what makes the ribbon feel dense and the replay feel like a
 * narrated story instead of a time-lapse with long empty stretches.
 *
 * Pacing:
 *   legWallTimeMs = (targetDurationMs / numLegs) / speedMultiplier
 *   withinLeg: cursor interpolates linearly from fromMs → toMs in ms-space
 *              so existing sailboat-position math keeps working unchanged.
 *
 * State machine:
 *   idle       — cursor parked at +Infinity; no RAF loop
 *   playing    — RAF loop advancing the cursor toward bounds.last
 *   paused     — RAF stopped, cursor held
 *   scrubbing  — user dragging, cursor pinned to pointer
 *   ended      — cursor reached bounds.last, ready for Replay
 *
 * Transitions:
 *   idle    --play()--> playing (cursor starts at bounds.first, leg 0)
 *   playing --pause()--> paused
 *   paused  --play()--> playing (resume at current cursor and its leg index)
 *   playing --(leg N-1 completes)--> ended (onComplete fires once)
 *   ended   --play()--> playing (Replay — restart at leg 0)
 *   any     --scrubTo()--> scrubbing (cursor clamped to bounds)
 *   scrubbing --play()--> playing (resume from scrubbed leg)
 */

import type { journeyStore } from '$lib/stores/journeyStore.svelte';
import { MIN_VOYAGE_EVENTS_FOR_PLAYBACK, MIN_VOYAGE_SPAN_MS } from './journeyConstants';

type JourneyStoreRef = typeof journeyStore;

export interface PlaybackBounds {
  first: number;
  last: number;
  spanMs: number;
  /** Unique, sorted, ascending event timestamps in ms (one per leg endpoint). */
  waypointTimestamps: number[];
  /** Number of legs = waypointTimestamps.length - 1. */
  numLegs: number;
}

export interface JourneyPlaybackHandle {
  play(): void;
  pause(): void;
  replay(): void;
  scrubTo(cursorMs: number): void;
  /** Fires once each time the cursor reaches bounds.last during playback. */
  onComplete(cb: () => void): void;
  destroy(): void;
}

function computeBounds(store: JourneyStoreRef): PlaybackBounds | null {
  const events = store.chronological;
  if (events.length < MIN_VOYAGE_EVENTS_FOR_PLAYBACK) return null;
  const ts: number[] = [];
  for (const e of events) {
    const ms = new Date(e.timestamp).getTime();
    if (Number.isFinite(ms) && (ts.length === 0 || ms > ts[ts.length - 1])) {
      ts.push(ms);
    }
  }
  if (ts.length < MIN_VOYAGE_EVENTS_FOR_PLAYBACK) return null;
  const first = ts[0];
  const last = ts[ts.length - 1];
  const spanMs = last - first;
  if (spanMs < MIN_VOYAGE_SPAN_MS) return null;
  return { first, last, spanMs, waypointTimestamps: ts, numLegs: ts.length - 1 };
}

function legIndexForCursor(bounds: PlaybackBounds, cursorMs: number): number {
  const ts = bounds.waypointTimestamps;
  if (cursorMs <= ts[0]) return 0;
  if (cursorMs >= ts[ts.length - 1]) return bounds.numLegs - 1;
  for (let i = 0; i < bounds.numLegs; i++) {
    if (cursorMs < ts[i + 1]) return i;
  }
  return bounds.numLegs - 1;
}

export function createJourneyPlayback(store: JourneyStoreRef): JourneyPlaybackHandle {
  let rafId: number | null = null;
  let lastFrameWall: number | null = null;
  let onCompleteCallback: (() => void) | null = null;

  function stopRaf() {
    if (rafId !== null) {
      cancelAnimationFrame(rafId);
      rafId = null;
    }
    lastFrameWall = null;
  }

  function startRaf() {
    if (rafId !== null) return;
    lastFrameWall = null;
    rafId = requestAnimationFrame(tick);
  }

  function tick(now: number) {
    if (store.playback.kind !== 'playing') {
      stopRaf();
      return;
    }
    const bounds = computeBounds(store);
    if (!bounds) {
      stopRaf();
      store.setPlaybackState({ kind: 'idle', cursorMs: Number.POSITIVE_INFINITY });
      return;
    }

    if (lastFrameWall === null) {
      lastFrameWall = now;
      rafId = requestAnimationFrame(tick);
      return;
    }

    const dtMs = now - lastFrameWall;
    lastFrameWall = now;

    const targetDur = Math.max(1, store.playbackTargetDurationMs);
    const speed = Math.max(0.01, store.playbackSpeed);
    const legWallMs = targetDur / bounds.numLegs / speed;

    const cursor = Number.isFinite(store.playback.cursorMs) ? store.playback.cursorMs : bounds.first;
    const legIdx = legIndexForCursor(bounds, cursor);
    const fromMs = bounds.waypointTimestamps[legIdx];
    const toMs = bounds.waypointTimestamps[legIdx + 1];
    const legSpanMs = Math.max(1, toMs - fromMs);

    // Fraction of the CURRENT leg completed so far.
    const legProgressNow = Math.max(0, Math.min(1, (cursor - fromMs) / legSpanMs));
    // Fraction to add this frame based on wall-time spent in the leg.
    const frameProgress = dtMs / legWallMs;
    let nextLegProgress = legProgressNow + frameProgress;

    let nextCursor: number;
    let nextLegIdx = legIdx;
    if (nextLegProgress < 1) {
      nextCursor = fromMs + nextLegProgress * legSpanMs;
    } else {
      // Advance into the next leg, spilling any leftover progress so fast speeds
      // don't stall at boundaries.
      let spill = nextLegProgress - 1;
      nextLegIdx = legIdx + 1;
      while (nextLegIdx < bounds.numLegs && spill >= 1) {
        spill -= 1;
        nextLegIdx++;
      }
      if (nextLegIdx >= bounds.numLegs) {
        stopRaf();
        store.setPlaybackState({ kind: 'ended', cursorMs: bounds.last });
        onCompleteCallback?.();
        return;
      }
      const nextFrom = bounds.waypointTimestamps[nextLegIdx];
      const nextTo = bounds.waypointTimestamps[nextLegIdx + 1];
      nextCursor = nextFrom + Math.min(0.999, Math.max(0, spill)) * Math.max(1, nextTo - nextFrom);
    }

    store.setPlaybackState({ kind: 'playing', cursorMs: nextCursor, speed });
    rafId = requestAnimationFrame(tick);
  }

  function startFrom(cursorMs: number) {
    const bounds = computeBounds(store);
    if (!bounds) return;
    const clamped = Math.max(bounds.first, Math.min(bounds.last, cursorMs));
    store.setPlaybackState({ kind: 'playing', cursorMs: clamped, speed: store.playbackSpeed });
    startRaf();
  }

  return {
    play() {
      const bounds = computeBounds(store);
      if (!bounds) return;
      const current = store.playback;
      let resumeFrom: number;
      if (current.kind === 'idle' || current.kind === 'ended') {
        resumeFrom = bounds.first;
      } else if (Number.isFinite(current.cursorMs)) {
        resumeFrom = current.cursorMs;
        if (resumeFrom >= bounds.last) resumeFrom = bounds.first;
      } else {
        resumeFrom = bounds.first;
      }
      startFrom(resumeFrom);
    },

    pause() {
      stopRaf();
      const current = store.playback;
      const cursor = Number.isFinite(current.cursorMs)
        ? current.cursorMs
        : computeBounds(store)?.first ?? 0;
      store.setPlaybackState({ kind: 'paused', cursorMs: cursor });
    },

    replay() {
      const bounds = computeBounds(store);
      if (!bounds) return;
      startFrom(bounds.first);
    },

    scrubTo(cursorMs: number) {
      stopRaf();
      const bounds = computeBounds(store);
      if (!bounds) {
        store.setPlaybackState({ kind: 'scrubbing', cursorMs });
        return;
      }
      const clamped = Math.max(bounds.first, Math.min(bounds.last, cursorMs));
      store.setPlaybackState({ kind: 'scrubbing', cursorMs: clamped });
    },

    onComplete(cb) {
      onCompleteCallback = cb;
    },

    destroy() {
      stopRaf();
      onCompleteCallback = null;
    }
  };
}

export const __test__ = { computeBounds, legIndexForCursor };
