/**
 * Framework-free Leaflet module for rendering famous voyage tracks on the
 * History Atlas map. Handles polylines with graduated opacity, directional
 * arrows, animated ship markers, and named waypoint overlays.
 *
 * All geo math is imported from the Journey subsystem's shared utilities.
 */

import type * as L from 'leaflet';
import {
  haversineNauticalMiles,
  bearingDegrees,
  interpolateLatLng
} from '../../dashboard/journey/journeyGeoUtils';
import type { FamousVoyageDto } from '$lib/types/atlas';
import { VoyageWaypointKind } from '$lib/types/atlas';
import { waypointKindColor } from './voyageFormatUtils';
import { logger } from '$lib/utils/logger';
import type { LeafletNamespace } from '../atlasLeafletUtils';

// Types

export interface EraDefinition {
  name: string;
  color: string;
  fillColor: string;
  trailColor: string;
}

export interface VoyageRenderHandle {
  /** Update visual weight based on slider proximity (0-1). */
  setProximity(proximity: number): void;
  /** Show named waypoints, start animation, zoom map to fit. */
  select(): void;
  /** Hide waypoints, stop animation. */
  deselect(): void;
  /** Clean up all Leaflet layers and animation state. */
  destroy(): void;
}

// GeoJSON extraction utilities

/** Normalize coordinate longitudes to avoid antimeridian jumps.
 *  When consecutive points cross the 180/-180 boundary, adjust
 *  longitudes by +/-360 so Leaflet draws the line the shorter way. */
export function fixAntimeridian(coords: [number, number][]): [number, number][] {
  if (coords.length < 2) return coords;
  const result: [number, number][] = [[coords[0][0], coords[0][1]]];
  for (let i = 1; i < coords.length; i++) {
    let lng = coords[i][0];
    const lat = coords[i][1];
    const prevLng = result[i - 1][0];
    while (lng - prevLng > 180) lng -= 360;
    while (lng - prevLng < -180) lng += 360;
    result.push([lng, lat]);
  }
  return result;
}

/** Loose shape for parsed GeoJSON — we only read `type`, `coordinates`, `geometry`, `features`. */
interface GeoJsonLike {
  type?: string;
  coordinates?: number[][] | number[][][];
  geometry?: { type?: string; coordinates?: number[][] };
  features?: Array<{ geometry?: { type?: string; coordinates?: number[][] } }>;
}

/** Extract coordinates from GeoJSON (handles LineString, Feature, FeatureCollection, MultiLineString). */
export function extractCoords(geoJson: GeoJsonLike): [number, number][] | null {
  if (!geoJson) return null;

  if (geoJson.type === 'LineString' && geoJson.coordinates) {
    return geoJson.coordinates as [number, number][];
  }
  if (geoJson.type === 'Feature' && geoJson.geometry?.type === 'LineString') {
    return geoJson.geometry.coordinates as [number, number][];
  }
  if (geoJson.type === 'FeatureCollection' && geoJson.features?.length) {
    const first = geoJson.features[0];
    if (first.geometry?.type === 'LineString') return first.geometry.coordinates as [number, number][];
  }
  // Attempt raw coordinates array
  if (Array.isArray(geoJson.coordinates) && geoJson.coordinates.length > 0) {
    // Could be MultiLineString
    if (Array.isArray(geoJson.coordinates[0][0])) {
      return (geoJson.coordinates as number[][][])[0] as [number, number][];
    }
    return geoJson.coordinates as [number, number][];
  }
  return null;
}

// Ship SVG

const SHIP_SVG = `<svg viewBox="0 0 24 24" width="16" height="16" xmlns="http://www.w3.org/2000/svg">
  <path d="M3 17 L12 21 L21 17" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"/>
  <path d="M12 3 L12 12" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"/>
  <path d="M12 5 L8 10 L12 10" fill="currentColor" opacity="0.6"/>
  <path d="M5 17 L7 12 L17 12 L19 17" fill="currentColor" opacity="0.4"/>
</svg>`;

// Cumulative distance pre-computation

function computeCumulativeDistances(latLngs: [number, number][]): number[] {
  const distances: number[] = [0];
  for (let i = 1; i < latLngs.length; i++) {
    const prev = latLngs[i - 1];
    const curr = latLngs[i];
    const d = haversineNauticalMiles(
      { lat: prev[0], lng: prev[1] },
      { lat: curr[0], lng: curr[1] }
    );
    distances.push(distances[i - 1] + d);
  }
  return distances;
}

// Main render function

export function renderVoyage(
  map: L.Map,
  Leaflet: LeafletNamespace,
  voyage: FamousVoyageDto,
  era: EraDefinition,
  options: {
    proximity: number;
    isSelected: boolean;
    onClick: () => void;
  }
): VoyageRenderHandle | null {
  if (!map || !Leaflet || !voyage.trackGeoJson) return null;
  // Local alias keeps the rest of the function unchanged.
  const L = Leaflet;

  let geoJson: GeoJsonLike;
  try {
    geoJson = JSON.parse(voyage.trackGeoJson) as GeoJsonLike;
  } catch {
    logger.warn('Failed to parse trackGeoJson', { voyage: voyage.title });
    return null;
  }

  const rawCoords = extractCoords(geoJson);
  const coords = rawCoords ? fixAntimeridian(rawCoords) : null;
  if (!coords || coords.length < 2) return null;

  // Convert [lng, lat] GeoJSON to [lat, lng] Leaflet format
  const latLngs: [number, number][] = coords.map(([lng, lat]) => [lat, lng]);

  let proximity = options.proximity;
  let isSelected = options.isSelected;
  let destroyed = false;

  // Track polyline with graduated opacity

  // Split the track into graduated segments for directional opacity fade.
  // We group coords into ~10 segments, each with decreasing opacity toward
  // the end of the route to show direction of travel.
  const SEGMENT_COUNT = 10;
  const segmentSize = Math.max(1, Math.floor(latLngs.length / SEGMENT_COUNT));
  const polylines: L.Polyline[] = [];
  const allLayers: L.Layer[] = [];

  for (let s = 0; s < SEGMENT_COUNT; s++) {
    const startIdx = s * segmentSize;
    const endIdx = s === SEGMENT_COUNT - 1 ? latLngs.length : Math.min((s + 1) * segmentSize + 1, latLngs.length);
    if (startIdx >= latLngs.length) break;

    const segLatLngs = latLngs.slice(startIdx, endIdx);
    if (segLatLngs.length < 2) continue;

    // Opacity: full at start, fades to 50% at end
    const segProgress = s / (SEGMENT_COUNT - 1);
    const segOpacity = 1.0 - segProgress * 0.5; // 1.0 -> 0.5

    const polyline = L.polyline(segLatLngs, {
      color: era.trailColor,
      weight: 2 + 2 * proximity,
      opacity: segOpacity * (0.25 + 0.65 * proximity),
      lineCap: 'round',
      lineJoin: 'round',
    }).addTo(map);

    polyline.on('click', options.onClick);
    polylines.push(polyline);
    allLayers.push(polyline);
  }

  // Tooltip on the first (most visible) polyline
  if (polylines.length > 0) {
    polylines[0].bindTooltip(
      `<strong>${voyage.title}</strong><br/>${voyage.personName} \u2014 ${voyage.vesselName}<br/>${formatYear(voyage.startYear)} to ${formatYear(voyage.endYear)}`,
      { sticky: true, className: 'history-tooltip' }
    );
  }

  const fullPolyline = L.polyline(latLngs);
  const trackBounds = fullPolyline.getBounds();

  // Directional arrows

  const arrowGroup = L.layerGroup().addTo(map);
  allLayers.push(arrowGroup);

  const ARROW_INTERVAL = 20;
  for (let i = ARROW_INTERVAL; i < latLngs.length - 1; i += ARROW_INTERVAL) {
    const [lat, lng] = latLngs[i];
    const [nextLat, nextLng] = latLngs[Math.min(i + 1, latLngs.length - 1)];
    const bearing = bearingDegrees({ lat, lng }, { lat: nextLat, lng: nextLng });

    const arrowIcon = L.divIcon({
      className: 'voyage-arrow',
      html: `<svg width="8" height="8" viewBox="0 0 8 8" style="transform: rotate(${bearing}deg); opacity: 0.4;">
        <path d="M1 1 L7 4 L1 7 Z" fill="${era.trailColor}" />
      </svg>`,
      iconSize: [8, 8],
      iconAnchor: [4, 4],
    });

    const arrowMarker = L.marker([lat, lng], {
      icon: arrowIcon,
      interactive: false,
      keyboard: false,
    });
    arrowGroup.addLayer(arrowMarker);
  }

  // Named waypoint markers (shown only when selected)

  const waypointGroup = L.layerGroup();
  // Do NOT add to map yet — shown on select()

  if (voyage.waypoints && voyage.waypoints.length > 0) {
    for (const wp of voyage.waypoints) {
      const isEndpoint = wp.kind === VoyageWaypointKind.Departure || wp.kind === VoyageWaypointKind.Arrival;
      const wpMarker = L.circleMarker([wp.latitude, wp.longitude], {
        radius: isEndpoint ? 6 : 5,
        color: '#ffffff',
        fillColor: waypointKindColor(wp.kind),
        fillOpacity: 0.9,
        weight: 2,
      });
      wpMarker.bindTooltip(wp.name, {
        permanent: true,
        direction: 'top',
        offset: [0, -8],
        className: 'history-tooltip',
      });
      waypointGroup.addLayer(wpMarker);
    }
  }

  // Ship animation (selected voyage only)

  let shipMarker: L.Marker | null = null;
  let animFrameId: number | null = null;
  const cumDist = computeCumulativeDistances(latLngs);
  const totalDist = cumDist[cumDist.length - 1];

  // Target: ~45 seconds for a circumnavigation (~25000 nm).
  // Scale loop duration: 45s * (totalDist / 25000), clamped to 10-90s.
  const loopDurationMs = Math.max(10000, Math.min(90000, 45000 * (totalDist / 25000)));

  const prefersReducedMotion =
    typeof window !== 'undefined' &&
    typeof window.matchMedia === 'function' &&
    window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  function startShipAnimation() {
    if (prefersReducedMotion || destroyed) return;
    if (shipMarker) return; // already running

    const shipIcon = L.divIcon({
      className: 'voyage-ship',
      html: `<div style="color: ${era.fillColor}; filter: drop-shadow(0 0 6px ${era.trailColor}80); transform-origin: center center;">${SHIP_SVG}</div>`,
      iconSize: [16, 16],
      iconAnchor: [8, 8],
    });

    shipMarker = L.marker(latLngs[0], {
      icon: shipIcon,
      zIndexOffset: 500,
      interactive: false,
      keyboard: false,
    }).addTo(map);

    let startTime: number | null = null;

    function tick(now: number) {
      if (destroyed || !shipMarker) return;
      if (startTime === null) startTime = now;

      const elapsed = now - startTime;
      const progress = (elapsed % loopDurationMs) / loopDurationMs;
      const targetDist = progress * totalDist;

      // Binary search for the segment containing targetDist
      let lo = 0;
      let hi = cumDist.length - 1;
      while (lo < hi - 1) {
        const mid = (lo + hi) >> 1;
        if (cumDist[mid] <= targetDist) lo = mid;
        else hi = mid;
      }

      const segStart = cumDist[lo];
      const segEnd = cumDist[hi];
      const segLen = segEnd - segStart;
      const t = segLen > 0 ? (targetDist - segStart) / segLen : 0;

      const from = { lat: latLngs[lo][0], lng: latLngs[lo][1] };
      const to = { lat: latLngs[hi][0], lng: latLngs[hi][1] };
      const pos = interpolateLatLng(from, to, t);
      const bearing = bearingDegrees(from, to);

      shipMarker.setLatLng([pos.lat, pos.lng]);

      // Rotate ship icon
      const el = shipMarker.getElement() as HTMLElement | null;
      if (el) {
        const inner = el.firstElementChild as HTMLElement | null;
        if (inner) {
          inner.style.transform = `rotate(${bearing}deg)`;
        }
      }

      animFrameId = requestAnimationFrame(tick);
    }

    animFrameId = requestAnimationFrame(tick);
  }

  function stopShipAnimation() {
    if (animFrameId !== null) {
      cancelAnimationFrame(animFrameId);
      animFrameId = null;
    }
    if (shipMarker) {
      map.removeLayer(shipMarker);
      shipMarker = null;
    }
  }

  // Handle API

  function setProximity(p: number) {
    proximity = p;
    const weight = 2 + 2 * p;
    for (let s = 0; s < polylines.length; s++) {
      const segProgress = polylines.length > 1 ? s / (polylines.length - 1) : 0;
      const segOpacity = 1.0 - segProgress * 0.5;
      polylines[s].setStyle({
        weight,
        opacity: segOpacity * (0.25 + 0.65 * p),
      });
    }
  }

  function select() {
    if (destroyed) return;
    isSelected = true;
    waypointGroup.addTo(map);
    startShipAnimation();
    map.flyToBounds(trackBounds.pad(0.15), { maxZoom: 6, duration: 0.8 });
  }

  function deselect() {
    isSelected = false;
    map.removeLayer(waypointGroup);
    stopShipAnimation();
  }

  function destroy() {
    destroyed = true;
    stopShipAnimation();

    for (const layer of allLayers) {
      map.removeLayer(layer);
    }
    // waypointGroup might or might not be on the map
    try { map.removeLayer(waypointGroup); } catch { /* ok */ }

    polylines.length = 0;
    allLayers.length = 0;
  }

  // If already selected on initial render, activate immediately
  if (isSelected) {
    waypointGroup.addTo(map);
    startShipAnimation();
  }

  return { setProximity, select, deselect, destroy };
}

// Helpers

function formatYear(year: number): string {
  return year < 0 ? `${Math.abs(year)} BC` : `${year} AD`;
}
