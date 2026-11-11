/**
 * Pure geometry helpers for The Voyage globe. Kept framework-free so they can
 * be unit-tested without Leaflet, Svelte, or the DOM.
 */

import type { JourneyEvent } from '$lib/types/journey';
import {
  INLAND_CLASSIFICATION_THRESHOLD_NM,
  INLAND_MIDPOINT_THRESHOLD_NM,
  NEAREST_PORT_THRESHOLD_NM
} from './journeyConstants';

const EARTH_RADIUS_NAUTICAL_MILES = 3440.065;

export interface LatLng {
  lat: number;
  lng: number;
}

/** Great-circle distance in nautical miles between two points (Haversine). */
export function haversineNauticalMiles(a: LatLng, b: LatLng): number {
  const φ1 = toRadians(a.lat);
  const φ2 = toRadians(b.lat);
  const Δφ = toRadians(b.lat - a.lat);
  const Δλ = toRadians(b.lng - a.lng);

  const h =
    Math.sin(Δφ / 2) ** 2 +
    Math.cos(φ1) * Math.cos(φ2) * Math.sin(Δλ / 2) ** 2;
  const c = 2 * Math.atan2(Math.sqrt(h), Math.sqrt(1 - h));
  return EARTH_RADIUS_NAUTICAL_MILES * c;
}

/**
 * Initial bearing in degrees from point a to point b. Returned in the range
 * [0, 360) where 0 is north, 90 is east, etc.
 */
export function bearingDegrees(a: LatLng, b: LatLng): number {
  const φ1 = toRadians(a.lat);
  const φ2 = toRadians(b.lat);
  const Δλ = toRadians(b.lng - a.lng);
  const y = Math.sin(Δλ) * Math.cos(φ2);
  const x = Math.cos(φ1) * Math.sin(φ2) - Math.sin(φ1) * Math.cos(φ2) * Math.cos(Δλ);
  const θ = Math.atan2(y, x);
  return (toDegrees(θ) + 360) % 360;
}

/** Linear-interpolate between two latlngs. Good enough at journey zoom levels. */
export function interpolateLatLng(a: LatLng, b: LatLng, t: number): LatLng {
  const clamped = Math.max(0, Math.min(1, t));
  return {
    lat: a.lat + (b.lat - a.lat) * clamped,
    lng: a.lng + (b.lng - a.lng) * clamped
  };
}

/**
 * Extract an ordered list of waypoints from a list of events. Events are kept
 * in chronological order (oldest → newest) and only those with a real lat/lng
 * become waypoints.
 */
export function eventsToWaypoints(events: JourneyEvent[]): Array<{ event: JourneyEvent; position: LatLng }> {
  return events
    .slice()
    .sort((a, b) => new Date(a.timestamp).getTime() - new Date(b.timestamp).getTime())
    .filter((e) => typeof e.location?.latitude === 'number' && typeof e.location?.longitude === 'number')
    .map((e) => ({
      event: e,
      position: { lat: e.location!.latitude as number, lng: e.location!.longitude as number }
    }));
}

/**
 * Total nautical miles across a sequence of waypoints.
 */
export function totalNauticalMiles(waypoints: Array<{ position: LatLng }>): number {
  let total = 0;
  for (let i = 1; i < waypoints.length; i++) {
    total += haversineNauticalMiles(waypoints[i - 1].position, waypoints[i].position);
  }
  return total;
}

/**
 * Given a playback cursor (milliseconds since the epoch) and an ordered list of
 * waypoints, return:
 *   - the interpolated sailboat position
 *   - the current bearing (towards the next waypoint)
 *   - the index of the last "reached" waypoint
 *   - the local interpolation factor (0..1) between reached and next
 */
export function interpolateSailboatPosition(
  waypoints: Array<{ event: JourneyEvent; position: LatLng }>,
  cursorMs: number,
  legKinds?: LegKind[]
): { position: LatLng | null; bearing: number; reachedIndex: number; t: number } {
  if (waypoints.length === 0) {
    return { position: null, bearing: 0, reachedIndex: -1, t: 0 };
  }

  if (waypoints.length === 1 || cursorMs <= toMs(waypoints[0].event.timestamp)) {
    return { position: waypoints[0].position, bearing: 0, reachedIndex: 0, t: 0 };
  }

  const last = waypoints[waypoints.length - 1];
  if (cursorMs >= toMs(last.event.timestamp)) {
    const prev = waypoints[waypoints.length - 2];
    return {
      position: last.position,
      bearing: prev ? bearingDegrees(prev.position, last.position) : 0,
      reachedIndex: waypoints.length - 1,
      t: 1
    };
  }

  // Binary search for the segment containing cursorMs.
  let lo = 0;
  let hi = waypoints.length - 1;
  while (lo < hi - 1) {
    const mid = (lo + hi) >> 1;
    if (toMs(waypoints[mid].event.timestamp) <= cursorMs) {
      lo = mid;
    } else {
      hi = mid;
    }
  }

  const from = waypoints[lo];
  const to = waypoints[hi];
  const fromMs = toMs(from.event.timestamp);
  const toMs_ = toMs(to.event.timestamp);
  const span = Math.max(1, toMs_ - fromMs);
  const t = (cursorMs - fromMs) / span;

  // If this leg is a flight leg and we have the classification, follow the
  // parabolic arc so the plane glyph stays on the drawn polyline.
  const kind = legKinds?.[lo];
  if (kind === 'fly') {
    const arc = flightArcPosition(from.position, to.position, t);
    return {
      position: arc.position,
      bearing: arc.bearing,
      reachedIndex: lo,
      t
    };
  }

  const position = interpolateLatLng(from.position, to.position, t);
  return {
    position,
    bearing: bearingDegrees(from.position, to.position),
    reachedIndex: lo,
    t
  };
}

interface GazetteerPort {
  name: string;
  lat: number;
  lng: number;
  country: string;
  type: 'coastal' | 'inland' | 'lake';
}

// Curated port list — the authoritative source for the HUD "near X" label.
// We deliberately do NOT trust listing metadata here, because extracted
// listings have city/coordinate mismatches (e.g. "Sausalito" with Florida lat/lng).
import portGazetteerData from '$lib/data/portGazetteer.json';
const PORT_GAZETTEER: GazetteerPort[] = (portGazetteerData as { ports: GazetteerPort[] }).ports;

/**
 * Find the nearest curated port to a point. Returns the port name if one is
 * within the threshold distance, otherwise null (caller decides whether to
 * show a coarse region label or no label at all). Deliberately ignores
 * `waypoints` because listing metadata can't be trusted — see comment above.
 */
export function nearestPortName(
  _waypoints: Array<{ event: JourneyEvent; position: LatLng }>,
  point: LatLng | null
): string | null {
  if (!point) return null;
  let best: { dist: number; name: string } | null = null;
  for (const p of PORT_GAZETTEER) {
    const d = haversineNauticalMiles(point, { lat: p.lat, lng: p.lng });
    if (!best || d < best.dist) {
      best = { dist: d, name: p.name };
    }
  }
  if (!best || best.dist > NEAREST_PORT_THRESHOLD_NM) return null;
  return best.name;
}

/**
 * Return true if the given point is more than `thresholdNm` from any coastal
 * port in the gazetteer. Used by the flight-mode classifier to decide whether
 * a waypoint should be treated as inland (requires flight leg to reach).
 */
export function isInlandPoint(point: LatLng, thresholdNm = INLAND_CLASSIFICATION_THRESHOLD_NM): boolean {
  let minDist = Infinity;
  for (const p of PORT_GAZETTEER) {
    if (p.type !== 'coastal') continue;
    const d = haversineNauticalMiles(point, { lat: p.lat, lng: p.lng });
    if (d < minDist) minDist = d;
    if (minDist < thresholdNm) return false;
  }
  return true;
}

// ═══════════════════════════════════════════════════════════════════════════
// Flight mode
// ═══════════════════════════════════════════════════════════════════════════
//
// A leg is the segment between two consecutive waypoints. When either endpoint
// is inland, the sailboat obviously can't sail between them — we render the
// leg as a flight: a parabolic dashed arc with an airplane glyph instead of
// the sailboat + great-circle polyline. This is honest and visually gorgeous.

export type LegKind = 'sail' | 'fly';

/**
 * Classify a single leg as sail or fly. Fly if either endpoint is inland
 * (the boat couldn't physically sail to/from an inland point) OR if the
 * midpoint of the great-circle leg is itself inland (crosses a continent).
 */
export function classifyLeg(from: LatLng, to: LatLng): LegKind {
  if (isInlandPoint(from)) return 'fly';
  if (isInlandPoint(to)) return 'fly';
  // Midpoint test: if the midpoint is far from water, the boat would have
  // to march across land. Uses a looser threshold than endpoint classification
  // so minor island crossings don't false-positive.
  const mid: LatLng = {
    lat: (from.lat + to.lat) / 2,
    lng: (from.lng + to.lng) / 2
  };
  if (isInlandPoint(mid, INLAND_MIDPOINT_THRESHOLD_NM)) return 'fly';
  return 'sail';
}

/**
 * Classify every leg in a waypoint list. Returns an array of length N-1
 * where entry i is the kind for the leg from waypoint i to waypoint i+1.
 */
export function classifyLegs(waypoints: Array<{ position: LatLng }>): LegKind[] {
  const kinds: LegKind[] = [];
  for (let i = 0; i < waypoints.length - 1; i++) {
    kinds.push(classifyLeg(waypoints[i].position, waypoints[i + 1].position));
  }
  return kinds;
}

/**
 * Sample a quadratic Bézier curve representing a flight arc from `from` to
 * `to` with a parabolic bulge perpendicular to the segment. Returns N+1
 * latlng points ready to feed into a Leaflet polyline. The bulge is scaled
 * by segment length so short legs stay shallow and continental legs soar.
 */
export function sampleFlightArc(from: LatLng, to: LatLng, samples = 48): LatLng[] {
  // Midpoint in lat/lng space (linear, good enough at our zoom levels).
  const midLat = (from.lat + to.lat) / 2;
  const midLng = (from.lng + to.lng) / 2;

  // Perpendicular direction to the segment. Bulge always "up" on screen
  // (toward north) so arcs read as altitude.
  const dLat = to.lat - from.lat;
  const dLng = to.lng - from.lng;
  const segLen = Math.sqrt(dLat * dLat + dLng * dLng);
  if (segLen === 0) return [from];
  // Perpendicular unit vector (rotate 90° CCW). Force the arc to bulge
  // toward the hemisphere with more screen room — north for paths in the
  // northern hemisphere, south for southern.
  let perpLat = -dLng;
  let perpLng = dLat;
  const perpLen = Math.sqrt(perpLat * perpLat + perpLng * perpLng);
  perpLat /= perpLen;
  perpLng /= perpLen;
  // Force north-bulge when the midpoint is in the northern hemisphere.
  if (midLat >= 0 && perpLat < 0) {
    perpLat = -perpLat;
    perpLng = -perpLng;
  } else if (midLat < 0 && perpLat > 0) {
    perpLat = -perpLat;
    perpLng = -perpLng;
  }

  // Bulge magnitude: 18% of segment length, capped at 15 degrees of lat
  // so transcontinental arcs don't balloon off-screen.
  const bulge = Math.min(15, segLen * 0.18);
  const ctrlLat = midLat + perpLat * bulge;
  const ctrlLng = midLng + perpLng * bulge;

  // Quadratic Bézier sampling.
  const points: LatLng[] = [];
  for (let i = 0; i <= samples; i++) {
    const t = i / samples;
    const one = 1 - t;
    const lat = one * one * from.lat + 2 * one * t * ctrlLat + t * t * to.lat;
    const lng = one * one * from.lng + 2 * one * t * ctrlLng + t * t * to.lng;
    points.push({ lat, lng });
  }
  return points;
}

/**
 * Position + bearing along a flight arc at fractional progress t ∈ [0, 1].
 * Used to animate the plane glyph along the arc during playback/scrubbing.
 */
export function flightArcPosition(from: LatLng, to: LatLng, t: number): { position: LatLng; bearing: number } {
  const points = sampleFlightArc(from, to, 48);
  const clamped = Math.max(0, Math.min(1, t));
  const idx = Math.min(points.length - 2, Math.floor(clamped * (points.length - 1)));
  const localT = clamped * (points.length - 1) - idx;
  const a = points[idx];
  const b = points[idx + 1];
  const position: LatLng = interpolateLatLng(a, b, localT);
  const bearing = bearingDegrees(a, b);
  return { position, bearing };
}

/** Format a latlng as a nautical-style HUD string: 38°58′N 76°29′W */
export function formatLatLng(point: LatLng | null): string {
  if (!point) return '—';
  return `${formatCoordinate(point.lat, 'NS')} ${formatCoordinate(point.lng, 'EW')}`;
}

function formatCoordinate(value: number, positiveNegative: 'NS' | 'EW'): string {
  const abs = Math.abs(value);
  const deg = Math.floor(abs);
  const minFloat = (abs - deg) * 60;
  const min = Math.floor(minFloat);
  const hemisphere = value >= 0 ? positiveNegative[0] : positiveNegative[1];
  return `${deg}°${min.toString().padStart(2, '0')}′${hemisphere}`;
}

function toMs(iso: string): number {
  return new Date(iso).getTime();
}

function toRadians(deg: number): number {
  return (deg * Math.PI) / 180;
}

function toDegrees(rad: number): number {
  return (rad * 180) / Math.PI;
}
