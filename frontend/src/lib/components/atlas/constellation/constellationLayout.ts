/**
 * Constellation layout.
 *
 * Every visible star is a REAL anchor star at its real astronomical
 * position. Codex entries are assigned to stars (brightest first).
 * Stars without entries link to their constellation's educational article.
 * Every star is interactive — no dead dots.
 */

import type { ConstellationEntryDto, PillarDto } from '$lib/types/atlas';
import {
  CONSTELLATION_MAP,
  celestialToXyz,
  type ConstellationStar,
  type ConstellationData
} from './constellationData';

// Types

export interface Vec3 {
  x: number;
  y: number;
  z: number;
}

export interface StarPlacement {
  /** The real astronomical star */
  star: ConstellationStar;
  /** Codex entry assigned to this star, or null → constellation article */
  entry: ConstellationEntryDto | null;
  /** 3D position from real RA/Dec */
  position: Vec3;
  /** Index in the Points mesh */
  index: number;
  /** Constellation IAU code */
  constellationIau: string;
  /** Constellation display name */
  constellationName: string;
  /** Slug to navigate to on click */
  targetSlug: string;
  /** True = codex chapter, false = constellation educational article */
  isChapter: boolean;
}

export interface PillarCentroid {
  pillarId: number;
  position: Vec3;
  constellationIau: string;
}

// Constants

export const SPHERE_RADIUS = 90;

// Centroids

export function computeConstellationCentroids(): Map<string, PillarCentroid> {
  const map = new Map<string, PillarCentroid>();
  for (const [topicSlug, c] of Object.entries(CONSTELLATION_MAP)) {
    map.set(topicSlug, {
      pillarId: 0,
      position: celestialToXyz(c.centerRa, c.centerDec, SPHERE_RADIUS),
      constellationIau: c.iauCode
    });
  }
  return map;
}

// Sort key

function entrySortKey(e: ConstellationEntryDto): string {
  return `${e.difficulty.toString().padStart(2, '0')}-${e.slug}`;
}

// Constellation article slug

function constellationArticleSlug(c: ConstellationData): string {
  return `constellation-${c.name.toLowerCase().replace(/\s+/g, '-').replace(/[öü]/g, 'o')}`;
}

// Main layout

/**
 * Build star placements. Every real anchor star across all 36
 * constellations gets a placement. Codex entries are assigned to stars
 * round-robin (brightest first). Stars without entries link to their
 * constellation's educational article.
 */
export function layoutAllStars(
  entries: ConstellationEntryDto[],
  _pillars: PillarDto[]
): StarPlacement[] {
  // Group entries by topic
  const byTopic = new Map<string, ConstellationEntryDto[]>();
  for (const e of entries) {
    const key = e.topicSlug || e.pillarSlug;
    const arr = byTopic.get(key) ?? [];
    arr.push(e);
    byTopic.set(key, arr);
  }

  const placements: StarPlacement[] = [];
  let idx = 0;

  for (const [topicSlug, constellation] of Object.entries(CONSTELLATION_MAP)) {
    const topicEntries = byTopic.get(topicSlug) ?? [];
    const sorted = [...topicEntries].sort(
      (a, b) => entrySortKey(a).localeCompare(entrySortKey(b))
    );

    const fallbackSlug = constellationArticleSlug(constellation);

    // Assign entries to stars (brightest first = index 0, 1, 2...)
    for (let si = 0; si < constellation.stars.length; si++) {
      const star = constellation.stars[si];
      const position = celestialToXyz(star.ra, star.dec, SPHERE_RADIUS);
      const entry = si < sorted.length ? sorted[si] : null;

      placements.push({
        star,
        entry,
        position,
        index: idx,
        constellationIau: constellation.iauCode,
        constellationName: constellation.name,
        targetSlug: entry ? entry.slug : fallbackSlug,
        isChapter: entry !== null
      });
      idx++;
    }

    // If there are MORE entries than stars, assign extras to stars round-robin
    for (let ei = constellation.stars.length; ei < sorted.length; ei++) {
      const starIdx = ei % constellation.stars.length;
      const star = constellation.stars[starIdx];
      const position = celestialToXyz(star.ra, star.dec, SPHERE_RADIUS);
      const entry = sorted[ei];

      placements.push({
        star,
        entry,
        position,
        index: idx,
        constellationIau: constellation.iauCode,
        constellationName: constellation.name,
        targetSlug: entry.slug,
        isChapter: true
      });
      idx++;
    }
  }

  return placements;
}

// Star scale

export function starScaleFromMagnitude(magnitude: number): number {
  return Math.max(0.8, 3.2 - magnitude * 0.55);
}
