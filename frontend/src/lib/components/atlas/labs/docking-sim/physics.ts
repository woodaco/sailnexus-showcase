/**
 * Docking Simulator Lab — pure physics / geometry helpers.
 *
 * No Svelte, no DOM. Collision detection, hull-corner geometry, docked-state
 * test. Imported by the coordinator's game loop.
 */
import {
  BOAT_LENGTH,
  BOAT_BEAM,
  SUCCESS_SPEED,
  SUCCESS_HEADING_TOL,
  SVG_W,
  SVG_H,
  type Scenario,
} from './types';

export function degToRad(d: number): number {
  return (d * Math.PI) / 180;
}

export function getBoatCorners(
  x: number,
  y: number,
  heading: number,
  length = BOAT_LENGTH,
  beam = BOAT_BEAM,
): [number, number][] {
  const hRad = degToRad(heading);
  const cosH = Math.cos(hRad);
  const sinH = Math.sin(hRad);
  const hw = beam / 2;
  const hl = length / 2;
  // corners relative to center, then rotated
  const pts: [number, number][] = [
    [0, -hl], // bow (pointed)
    [hw, hl * 0.3], // starboard mid
    [hw * 0.9, hl], // starboard stern
    [-hw * 0.9, hl], // port stern
    [-hw, hl * 0.3], // port mid
  ];
  return pts.map(([px, py]) => [
    x + px * cosH - py * sinH,
    y + px * sinH + py * cosH,
  ]);
}

export function segmentsIntersect(
  ax1: number, ay1: number, ax2: number, ay2: number,
  bx1: number, by1: number, bx2: number, by2: number,
): boolean {
  const d1x = ax2 - ax1, d1y = ay2 - ay1;
  const d2x = bx2 - bx1, d2y = by2 - by1;
  const cross = d1x * d2y - d1y * d2x;
  if (Math.abs(cross) < 1e-10) return false;
  const t = ((bx1 - ax1) * d2y - (by1 - ay1) * d2x) / cross;
  const u = ((bx1 - ax1) * d1y - (by1 - ay1) * d1x) / cross;
  return t >= 0 && t <= 1 && u >= 0 && u <= 1;
}

export function checkCollision(
  x: number,
  y: number,
  heading: number,
  scenario: Scenario,
): boolean {
  const corners = getBoatCorners(x, y, heading);
  const hullEdges: [number, number, number, number][] = [];
  for (let i = 0; i < corners.length; i++) {
    const j = (i + 1) % corners.length;
    hullEdges.push([corners[i][0], corners[i][1], corners[j][0], corners[j][1]]);
  }

  for (const seg of scenario.dockSegments) {
    for (const edge of hullEdges) {
      if (segmentsIntersect(edge[0], edge[1], edge[2], edge[3], seg.x1, seg.y1, seg.x2, seg.y2)) {
        return true;
      }
    }
  }

  // Check against moored boats (using each moored boat's own dimensions)
  for (const m of scenario.moored) {
    const mCorners = getBoatCorners(m.x, m.y, m.heading, m.length, m.beam);
    const mEdges: [number, number, number, number][] = [];
    for (let i = 0; i < mCorners.length; i++) {
      const j = (i + 1) % mCorners.length;
      mEdges.push([mCorners[i][0], mCorners[i][1], mCorners[j][0], mCorners[j][1]]);
    }
    for (const edge of hullEdges) {
      for (const mEdge of mEdges) {
        if (segmentsIntersect(edge[0], edge[1], edge[2], edge[3], mEdge[0], mEdge[1], mEdge[2], mEdge[3])) {
          return true;
        }
      }
    }
  }

  // Check out of bounds
  for (const c of corners) {
    if (c[0] < 5 || c[0] > SVG_W - 5 || c[1] < 5 || c[1] > SVG_H - 5) return true;
  }

  return false;
}

export function checkDocked(
  boatX: number,
  boatY: number,
  boatHeading: number,
  boatSpeed: number,
  scenario: Scenario,
): boolean {
  const t = scenario.target;
  const cx = t.x + t.w / 2;
  const cy = t.y + t.h / 2;
  const dx = Math.abs(boatX - cx);
  const dy = Math.abs(boatY - cy);
  const inBox = dx < t.w / 2 + 5 && dy < t.h / 2 + 5;
  const headingDiff = Math.abs(((boatHeading - t.heading + 540) % 360) - 180);
  const slowEnough = Math.abs(boatSpeed) < SUCCESS_SPEED;
  return inBox && headingDiff < SUCCESS_HEADING_TOL && slowEnough;
}
