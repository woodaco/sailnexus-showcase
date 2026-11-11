/**
 * Course polyline helper for the hero globe. Manages multiple Leaflet polylines
 * that together draw the voyage's course line:
 *
 *   - **sailedSail** — bright ocean dashes for water legs already traversed
 *   - **sailedFly** — bright amber dashes for flight legs already traversed
 *   - **futureSail** — faint ocean dashes for water legs not yet reached
 *   - **futureFly** — faint amber dashes for flight legs not yet reached
 *   - **wake** — thin white foam trail behind the sailed sail segments only
 *
 * The caller (JourneyHeroGlobe) builds the segment lists from the store's
 * waypoints + legKinds + sailboat progress and calls updateCourse() on every
 * tick. For fly legs the caller should use `sampleFlightArc()` to produce
 * the curved point list.
 *
 * ## LOD + Douglas-Peucker simplification (T-0191)
 *
 * Long voyages can produce thousands of vertices once flight arcs and
 * fine-grained sail samples accumulate, which slows Leaflet's SVG renderer.
 * We apply zoom-adaptive Douglas-Peucker simplification:
 *
 *   - Below `LOD_FULL_DETAIL_ZOOM` we render a simplified copy (large
 *     epsilon, fewer points — fast).
 *   - At or above it we render the full polyline (epsilon decays with zoom
 *     so very high zooms get untouched fidelity).
 *
 * The most recent `CourseUpdate` is cached so we can re-simplify on every
 * zoom change without asking the caller to recompute segments.
 */

import type { default as LeafletNs, LatLngLiteral, Map as LeafletMap, Polyline } from 'leaflet';
import {
  douglasPeucker,
  epsilonForZoom,
  LOD_FULL_DETAIL_ZOOM
} from '$lib/utils/douglasPeucker';

export type LegKind = 'sail' | 'fly';

export interface CourseSegment {
  kind: LegKind;
  points: LatLngLiteral[];
}

export interface CourseUpdate {
  sailedSegments: CourseSegment[];
  futureSegments: CourseSegment[];
}

export interface CoursePolylineHandle {
  updateCourse(update: CourseUpdate): void;
  destroy(): void;
}

const SAIL_COLOR = '#38bdf8'; // ocean sky-400
const FLY_COLOR = '#f59e0b'; // amber-500

function flattenForPolyline(segments: CourseSegment[], kind: LegKind): LatLngLiteral[] {
  // Flatten a segment list into one polyline path of only the matching kind.
  // Segments are joined head-to-tail; gaps are implicit because other kinds
  // aren't included.
  const out: LatLngLiteral[] = [];
  for (const seg of segments) {
    if (seg.kind !== kind) continue;
    for (const p of seg.points) out.push(p);
  }
  return out;
}

/**
 * Apply Douglas-Peucker to a flat point list with an epsilon chosen for the
 * current zoom. At LOD-full-detail zoom and below we always simplify; above
 * it we still simplify with a tiny epsilon for free wins, until zoom is high
 * enough that `epsilonForZoom` returns 0 and the original list is returned.
 */
function simplifyForZoom(points: LatLngLiteral[], zoom: number): LatLngLiteral[] {
  if (points.length <= 2) return points;
  const baseEpsilon = epsilonForZoom(zoom);
  // LOD: below the full-detail threshold use a coarser epsilon (2x) for
  // a noticeably lighter render; above it use the base (already small).
  const epsilon = zoom < LOD_FULL_DETAIL_ZOOM ? baseEpsilon * 2 : baseEpsilon;
  if (epsilon <= 0) return points;
  return douglasPeucker(points, epsilon);
}

export function createCoursePolyline(map: LeafletMap, L: typeof LeafletNs): CoursePolylineHandle {
  // Sail, sailed (bright ocean dashes)
  const sailedSail: Polyline = L.polyline([], {
    color: SAIL_COLOR,
    weight: 2.5,
    opacity: 1,
    dashArray: '8,10',
    lineCap: 'round',
    lineJoin: 'round',
    interactive: false
  }).addTo(map);

  // Sail wake (thin white foam behind sailed sail segments)
  const wake: Polyline = L.polyline([], {
    color: '#ffffff',
    weight: 1,
    opacity: 0.5,
    dashArray: '2,6',
    lineCap: 'round',
    interactive: false
  }).addTo(map);

  // Sail, future (faint ocean dashes)
  const futureSail: Polyline = L.polyline([], {
    color: SAIL_COLOR,
    weight: 1.5,
    opacity: 0.25,
    dashArray: '4,10',
    lineCap: 'round',
    interactive: false
  }).addTo(map);

  // Fly, sailed (bright amber dashes, longer strokes for "airline route" feel)
  const sailedFly: Polyline = L.polyline([], {
    color: FLY_COLOR,
    weight: 2,
    opacity: 0.95,
    dashArray: '4,12',
    lineCap: 'round',
    lineJoin: 'round',
    interactive: false
  }).addTo(map);

  // Fly, future (faint amber dashes)
  const futureFly: Polyline = L.polyline([], {
    color: FLY_COLOR,
    weight: 1.25,
    opacity: 0.3,
    dashArray: '4,12',
    lineCap: 'round',
    interactive: false
  }).addTo(map);

  // Cache the most recent update so we can re-simplify on zoom changes
  // without asking the caller to rebuild segments.
  let lastUpdate: CourseUpdate | null = null;

  function applyToMap() {
    if (!lastUpdate) {
      sailedSail.setLatLngs([]);
      wake.setLatLngs([]);
      futureSail.setLatLngs([]);
      sailedFly.setLatLngs([]);
      futureFly.setLatLngs([]);
      return;
    }

    const zoom = map.getZoom();
    const sailedSailPts = simplifyForZoom(
      flattenForPolyline(lastUpdate.sailedSegments, 'sail'),
      zoom
    );
    const sailedFlyPts = simplifyForZoom(
      flattenForPolyline(lastUpdate.sailedSegments, 'fly'),
      zoom
    );
    const futureSailPts = simplifyForZoom(
      flattenForPolyline(lastUpdate.futureSegments, 'sail'),
      zoom
    );
    const futureFlyPts = simplifyForZoom(
      flattenForPolyline(lastUpdate.futureSegments, 'fly'),
      zoom
    );

    sailedSail.setLatLngs(sailedSailPts as L.LatLngExpression[]);
    wake.setLatLngs(sailedSailPts as L.LatLngExpression[]);
    futureSail.setLatLngs(futureSailPts as L.LatLngExpression[]);
    sailedFly.setLatLngs(sailedFlyPts as L.LatLngExpression[]);
    futureFly.setLatLngs(futureFlyPts as L.LatLngExpression[]);
  }

  function onZoomEnd() {
    applyToMap();
  }
  map.on('zoomend', onZoomEnd);

  function updateCourse(update: CourseUpdate) {
    lastUpdate = update;
    applyToMap();
  }

  function destroy() {
    map.off('zoomend', onZoomEnd);
    sailedSail.remove();
    wake.remove();
    futureSail.remove();
    sailedFly.remove();
    futureFly.remove();
  }

  return { updateCourse, destroy };
}
