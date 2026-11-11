/**
 * Constellation Lines — stick-figure line patterns with progressive
 * per-edge brightness based on entry completion.
 *
 * Each edge's brightness reflects the fraction of entries on that edge
 * that have been completed. Fully completed constellations pulse gold.
 */

import * as THREE from 'three';
import type { PillarDto } from '$lib/types/atlas';
import {
  CONSTELLATION_MAP,
  PILLAR_CONSTELLATIONS,
  celestialToXyz
} from './constellationData';
import type { ConstellationCompletionState } from './constellationCompletion';
import { SPHERE_RADIUS } from './constellationLayout';

// Colors

const COLOR_EMPTY = new THREE.Color(0x3a5a7a);      // 0% — visible outline
const COLOR_QUARTER = new THREE.Color(0x4a7aaa);    // 25%
const COLOR_HALF = new THREE.Color(0x4a7aaa);        // 50%
const COLOR_THREE_QUARTER = new THREE.Color(0x6cb4ee); // 75%
const COLOR_COMPLETE_GLOW = new THREE.Color(0xffd27a); // All complete — gold pulse

const TW_TO_HEX: Record<string, string> = {
  'from-ocean-500': '#0e7490', 'from-ocean-600': '#0284c7',
  'from-ocean-700': '#0369a1', 'from-coral-500': '#f97316',
  'from-coral-600': '#ea580c', 'from-coral-400': '#fb923c',
  'from-aqua-500': '#06b6d4', 'from-aqua-400': '#22d3ee',
  'from-aqua-600': '#0891b2', 'from-sunset-500': '#f59e0b',
  'from-sunset-600': '#d97706',
};

function pillarToColor(gradientFrom: string): THREE.Color {
  return new THREE.Color(TW_TO_HEX[gradientFrom] ?? '#6cb4ee');
}

// Types

export interface ConstellationLineGroup {
  lines: THREE.LineSegments;
  iauCode: string;
  updateCompletion(state: ConstellationCompletionState, elapsed?: number): void;
  dispose(): void;
}

// Build functions

export function buildConstellationLines(
  constellation: typeof CONSTELLATION_MAP[string],
  completionState: ConstellationCompletionState,
  pillarColor: THREE.Color
): ConstellationLineGroup {
  const edgeCount = constellation.edges.length;
  const vertices = new Float32Array(edgeCount * 6);
  const colors = new Float32Array(edgeCount * 6);

  const starPositions = constellation.stars.map((s) =>
    celestialToXyz(s.ra, s.dec, SPHERE_RADIUS)
  );

  for (let i = 0; i < edgeCount; i++) {
    const edge = constellation.edges[i];
    const from = starPositions[edge.from];
    const to = starPositions[edge.to];
    const base = i * 6;
    vertices[base] = from.x; vertices[base + 1] = from.y; vertices[base + 2] = from.z;
    vertices[base + 3] = to.x; vertices[base + 4] = to.y; vertices[base + 5] = to.z;
  }

  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.BufferAttribute(vertices, 3));
  geometry.setAttribute('color', new THREE.BufferAttribute(colors, 3));

  const material = new THREE.LineBasicMaterial({
    vertexColors: true,
    transparent: true,
    opacity: 0.8,
    linewidth: 1
  });

  const lineSegments = new THREE.LineSegments(geometry, material);

  function updateColors(state: ConstellationCompletionState, elapsed = 0) {
    const colorAttr = geometry.getAttribute('color') as THREE.BufferAttribute;
    const arr = colorAttr.array as Float32Array;

    for (let i = 0; i < edgeCount; i++) {
      const base = i * 6;
      const fraction = state.edgeCompletion[i] ?? 0;

      let edgeColor: THREE.Color;

      if (state.isComplete) {
        // All complete: pulse between pillar color and gold
        const pulse = 0.5 + 0.5 * Math.sin(elapsed * 0.002);
        edgeColor = pillarColor.clone().lerp(COLOR_COMPLETE_GLOW, pulse * 0.4);
      } else if (fraction >= 1.0) {
        // This edge fully complete: bright pillar color
        edgeColor = pillarColor.clone();
      } else if (fraction >= 0.75) {
        edgeColor = COLOR_THREE_QUARTER.clone().lerp(pillarColor, (fraction - 0.75) * 4);
      } else if (fraction >= 0.5) {
        edgeColor = COLOR_HALF.clone().lerp(COLOR_THREE_QUARTER, (fraction - 0.5) * 4);
      } else if (fraction >= 0.25) {
        edgeColor = COLOR_QUARTER.clone().lerp(COLOR_HALF, (fraction - 0.25) * 4);
      } else if (fraction > 0) {
        edgeColor = COLOR_EMPTY.clone().lerp(COLOR_QUARTER, fraction * 4);
      } else {
        edgeColor = COLOR_EMPTY;
      }

      arr[base] = edgeColor.r; arr[base + 1] = edgeColor.g; arr[base + 2] = edgeColor.b;
      arr[base + 3] = edgeColor.r; arr[base + 4] = edgeColor.g; arr[base + 5] = edgeColor.b;
    }

    colorAttr.needsUpdate = true;

    material.opacity = state.isComplete ? 0.95
      : state.completedEntries > 0 ? 0.8
      : 0.55;
  }

  updateColors(completionState);

  return {
    lines: lineSegments,
    iauCode: constellation.iauCode,
    updateCompletion: updateColors,
    dispose() { geometry.dispose(); material.dispose(); }
  };
}

/**
 * Build line groups for all 36 constellations.
 */
export function buildAllConstellationLines(
  pillars: PillarDto[],
  completionStates: Map<string, ConstellationCompletionState>
): ConstellationLineGroup[] {
  const groups: ConstellationLineGroup[] = [];
  const pillarBySlug = new Map(pillars.map((p) => [p.slug, p]));

  for (const [_topicSlug, constellation] of Object.entries(CONSTELLATION_MAP)) {
    const state = completionStates.get(constellation.iauCode);
    if (!state) continue;

    // Find parent pillar for gradient color
    let parentPillar: PillarDto | undefined;
    for (const [pSlug, topicSlugs] of Object.entries(PILLAR_CONSTELLATIONS)) {
      if (topicSlugs.includes(constellation.topicSlug)) {
        parentPillar = pillarBySlug.get(pSlug);
        break;
      }
    }

    const color = parentPillar ? pillarToColor(parentPillar.gradientFrom) : new THREE.Color(0x6cb4ee);
    groups.push(buildConstellationLines(constellation, state, color));
  }

  return groups;
}

export function disposeAllConstellationLines(groups: ConstellationLineGroup[]): void {
  for (const g of groups) g.dispose();
}
