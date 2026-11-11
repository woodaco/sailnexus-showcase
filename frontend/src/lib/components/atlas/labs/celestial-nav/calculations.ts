/**
 * Celestial Navigation Lab — formatters, validators, and sight-reduction
 * derivation helpers.
 */

import type { Exercise, StarPosition } from './types';
import { CHART_PAD, CHART_SIZE, GRID_CELLS, HORIZON_Y, SVG_H, SVG_W } from './types';

export function formatAlt(deg: number): string {
  const d = Math.floor(Math.abs(deg));
  const m = ((Math.abs(deg) - d) * 60).toFixed(1);
  return `${deg < 0 ? '-' : ''}${d}° ${m}'`;
}

export function formatDeg(deg: number): string {
  const d = Math.floor(Math.abs(deg));
  const m = ((Math.abs(deg) - d) * 60).toFixed(0);
  return `${deg < 0 ? 'S' : 'N'} ${d}° ${m}'`;
}

export function checkValue(input: string, correct: number, tolerance: number): boolean {
  const val = parseFloat(input);
  if (isNaN(val)) return false;
  return Math.abs(val - correct) <= tolerance;
}

/** Map a clientY pixel value to an altitude in degrees, given an SVG element. */
export function getAltFromY(svgEl: SVGSVGElement, clientY: number): number {
  const rect = svgEl.getBoundingClientRect();
  const scaleY = SVG_H / rect.height;
  const svgY = (clientY - rect.top) * scaleY;
  // Map: horizon (210) = 0 degrees, top (10) = 90 degrees
  const alt = ((HORIZON_Y - svgY) / (HORIZON_Y - 10)) * 90;
  return Math.max(0, Math.min(90, Math.round(alt * 10) / 10));
}

interface SightContext {
  exercise: Exercise;
  currentStarIdx: number;
  sightLocked: boolean;
  sextantAlt: number;
}

export function computeCorrectHa(ctx: SightContext): number {
  const { exercise: ex, currentStarIdx, sightLocked, sextantAlt } = ctx;
  const useStar2 = ex.id === 3 && currentStarIdx === 1 && ex.star2 != null;
  const hs = sightLocked ? sextantAlt : useStar2 ? ex.star2!.trueHs : ex.trueHs;
  const ic = useStar2 ? ex.star2!.ic : ex.ic;
  const dip = useStar2 ? ex.star2!.dip : ex.dip;
  return hs + ic / 60 + dip / 60;
}

export function computeCorrectHo(ctx: SightContext, correctHa: number): number {
  const { exercise: ex, currentStarIdx } = ctx;
  const useStar2 = ex.id === 3 && currentStarIdx === 1 && ex.star2 != null;
  const altCorr = useStar2 ? ex.star2!.altCorr : ex.altCorr;
  return correctHa + altCorr / 60;
}

export function computeCorrectLatitude(ex: Exercise, correctZenith: number): number {
  if (ex.id === 1) {
    return ex.declination + correctZenith;
  }
  return 0;
}

export function computeCorrectLha(ex: Exercise, currentStarIdx: number): number {
  const useStar2 = ex.id === 3 && currentStarIdx === 1 && ex.star2 != null;
  const gha = useStar2 ? ex.star2!.gha : ex.gha;
  if (gha == null || ex.assumedLon == null) return 0;
  let lha = gha - ex.assumedLon;
  if (lha < 0) lha += 360;
  return lha;
}

export function interceptTarget(ex: Exercise, currentStarIdx: number): number {
  const useStar2 = ex.id === 3 && currentStarIdx === 1 && ex.star2 != null;
  return useStar2 ? ex.star2!.intercept : ex.intercept ?? 0;
}

export function azimuthTarget(ex: Exercise, currentStarIdx: number): number {
  const useStar2 = ex.id === 3 && currentStarIdx === 1 && ex.star2 != null;
  return useStar2 ? ex.star2!.azimuth : ex.azimuth ?? 0;
}

/** Y position of the celestial body based on its true altitude */
export function bodyYFor(ex: Exercise, currentStarIdx: number): number {
  const target = ex.id === 3 && currentStarIdx === 1 && ex.star2 != null ? ex.star2.trueHs : ex.trueHs;
  return HORIZON_Y - (target / 90) * (HORIZON_Y - 10);
}

export function armYFor(sextantAlt: number): number {
  return HORIZON_Y - (sextantAlt / 90) * (HORIZON_Y - 10);
}

export interface ChartGridLine {
  x1: number;
  y1: number;
  x2: number;
  y2: number;
  isLat: boolean;
}

export function chartGridLines(): ChartGridLine[] {
  const lines: ChartGridLine[] = [];
  const step = (CHART_SIZE - 2 * CHART_PAD) / GRID_CELLS;
  for (let i = 0; i <= GRID_CELLS; i++) {
    const pos = CHART_PAD + i * step;
    lines.push({ x1: CHART_PAD, y1: pos, x2: CHART_SIZE - CHART_PAD, y2: pos, isLat: true });
    lines.push({ x1: pos, y1: CHART_PAD, x2: pos, y2: CHART_SIZE - CHART_PAD, isLat: false });
  }
  return lines;
}

export function actualChartOffset(ex: Exercise): { x: number; y: number } {
  if (
    ex.actualLat == null ||
    ex.actualLon == null ||
    ex.assumedLat == null ||
    ex.assumedLon == null
  ) {
    return { x: 0, y: 0 };
  }
  const nmPerDegLat = 60;
  const nmPerDegLon = 60 * Math.cos((ex.assumedLat * Math.PI) / 180);
  const dLat = (ex.actualLat - ex.assumedLat) * nmPerDegLat;
  const dLon = (ex.assumedLon - ex.actualLon) * nmPerDegLon;
  const pixelsPerNm = 8;
  return { x: dLon * pixelsPerNm, y: -dLat * pixelsPerNm };
}

/** Generate a fixed star backdrop for the sextant view. Deterministic-shape but
 *  random per-mount placement (matches original behavior). */
export function makeStarPositions(count = 40): StarPosition[] {
  const positions: StarPosition[] = [];
  for (let i = 0; i < count; i++) {
    positions.push({
      x: Math.random() * SVG_W,
      y: Math.random() * (HORIZON_Y - 30) + 10,
      size: Math.random() * 1.5 + 0.5
    });
  }
  return positions;
}
