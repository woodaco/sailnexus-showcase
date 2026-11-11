/**
 * Constellation Completion — tracks chapter completion per constellation.
 * Only stars with codex entries (isChapter = true) count toward completion.
 */

import { CodexEntryStateKind } from '$lib/types/atlas';
import type { PillarDto } from '$lib/types/atlas';
import { CONSTELLATION_MAP } from './constellationData';
import type { StarPlacement } from './constellationLayout';

export interface ConstellationCompletionState {
  iauCode: string;
  topicSlug: string;
  totalEntries: number;
  completedEntries: number;
  totalEdges: number;
  /** Per-edge: fraction of chapter stars on that edge that are completed (0-1) */
  edgeCompletion: number[];
  isComplete: boolean;
}

function isCompleted(state: number): boolean {
  return state >= CodexEntryStateKind.Read;
}

export function computeCompletionState(
  placements: StarPlacement[],
  iauCode: string,
  topicSlug: string,
  edgeCount: number
): ConstellationCompletionState {
  const mine = placements.filter(
    (p) => p.constellationIau === iauCode && p.isChapter
  );
  const total = mine.length;
  const completed = mine.filter((p) => p.entry && isCompleted(p.entry.userState)).length;

  // Edge completion: approximate — distribute evenly across edges
  const edgeCompletion = new Array<number>(edgeCount).fill(
    total > 0 ? completed / total : 0
  );

  return {
    iauCode,
    topicSlug,
    totalEntries: total,
    completedEntries: completed,
    totalEdges: edgeCount,
    edgeCompletion,
    isComplete: total > 0 && completed >= total
  };
}

export function computeAllCompletionStates(
  placements: StarPlacement[],
  _pillars: PillarDto[]
): Map<string, ConstellationCompletionState> {
  const result = new Map<string, ConstellationCompletionState>();
  for (const [topicSlug, c] of Object.entries(CONSTELLATION_MAP)) {
    result.set(
      c.iauCode,
      computeCompletionState(placements, c.iauCode, topicSlug, c.edges.length)
    );
  }
  return result;
}

export function countCompletedConstellations(
  states: Map<string, ConstellationCompletionState>
): number {
  let count = 0;
  for (const s of states.values()) if (s.isComplete) count++;
  return count;
}
