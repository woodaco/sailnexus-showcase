/**
 * Douglas-Peucker polyline simplification.
 *
 * Reduces a polyline's vertex count by recursively dropping points whose
 * perpendicular distance to the chord between the current segment's
 * endpoints is below `epsilon`. Operates on lat/lng pairs treated as a
 * planar 2D space — accurate enough for visual LOD on a map at globe-scale
 * zooms (we are not measuring real-world distances here, only screen-shape
 * fidelity, and Leaflet's CRS handles the projection downstream).
 *
 * Pure, dependency-free, O(n log n) average / O(n^2) worst case.
 */

export interface LatLngPoint {
  lat: number;
  lng: number;
}

/**
 * Perpendicular distance from `p` to the infinite line through `a` and `b`,
 * computed in flat lat/lng space. Returns the chord-relative distance when
 * `a` and `b` coincide.
 */
function perpDistance(p: LatLngPoint, a: LatLngPoint, b: LatLngPoint): number {
  const dx = b.lng - a.lng;
  const dy = b.lat - a.lat;
  if (dx === 0 && dy === 0) {
    const ex = p.lng - a.lng;
    const ey = p.lat - a.lat;
    return Math.sqrt(ex * ex + ey * ey);
  }
  // |(b - a) x (p - a)| / |b - a|
  const num = Math.abs(dy * p.lng - dx * p.lat + b.lng * a.lat - b.lat * a.lng);
  const den = Math.sqrt(dx * dx + dy * dy);
  return num / den;
}

/**
 * Iterative Douglas-Peucker. Returns a new array containing the kept points
 * in original order. Always preserves the first and last point.
 *
 * `epsilon` is in degrees (lat/lng units). Choose adaptively based on zoom
 * level — see `epsilonForZoom`.
 */
export function douglasPeucker<T extends LatLngPoint>(points: T[], epsilon: number): T[] {
  const n = points.length;
  if (n <= 2 || epsilon <= 0) return points.slice();

  const keep = new Uint8Array(n);
  keep[0] = 1;
  keep[n - 1] = 1;

  // Stack-based recursion to avoid call-stack blow-up on long paths.
  const stack: Array<[number, number]> = [[0, n - 1]];
  while (stack.length > 0) {
    const range = stack.pop();
    if (!range) break;
    const [start, end] = range;
    if (end <= start + 1) continue;

    let maxDist = -1;
    let maxIdx = -1;
    const a = points[start];
    const b = points[end];
    for (let i = start + 1; i < end; i++) {
      const d = perpDistance(points[i], a, b);
      if (d > maxDist) {
        maxDist = d;
        maxIdx = i;
      }
    }

    if (maxIdx !== -1 && maxDist > epsilon) {
      keep[maxIdx] = 1;
      stack.push([start, maxIdx]);
      stack.push([maxIdx, end]);
    }
  }

  const out: T[] = [];
  for (let i = 0; i < n; i++) {
    if (keep[i]) out.push(points[i]);
  }
  return out;
}

/**
 * Adaptive epsilon for a Leaflet-style zoom level. Zoom 0 covers the whole
 * world (~360deg horizontally) in 256px; each zoom step halves the ground
 * units per pixel. We target roughly 1.5 screen pixels of slop, so
 * epsilon (in degrees) ≈ 1.5 * 360 / (256 * 2^zoom).
 *
 * Returns 0 for very high zoom (effectively no simplification).
 */
export function epsilonForZoom(zoom: number): number {
  if (zoom >= 10) return 0;
  const pixelsPerDegree = (256 * Math.pow(2, zoom)) / 360;
  if (pixelsPerDegree <= 0) return 1;
  return 1.5 / pixelsPerDegree;
}

/**
 * LOD threshold. At or below this zoom we render the simplified polyline;
 * above it we render the full-fidelity polyline (epsilon may still be > 0
 * via `epsilonForZoom` until zoom >= 10, which gives a smooth transition).
 */
export const LOD_FULL_DETAIL_ZOOM = 6;
