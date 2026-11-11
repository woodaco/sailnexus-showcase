/**
 * Coordinate Jittering Utility
 *
 * Handles the problem of multiple boats sharing the same coordinates (same marina,
 * city-center geocoding, etc.) by spreading them in a circular pattern around the
 * original location.
 *
 * Three-layer approach:
 * 1. Single boat → No jitter
 * 2. 2-8 boats at same location → Jitter in circular pattern
 * 3. 9+ boats at same location → Create a "location cluster" marker
 */

import type { BoatListing } from '$lib/types/boat';

// Threshold for considering boats "co-located" (approximately 10 meters)
const CO_LOCATION_THRESHOLD = 0.0001; // ~10 meters in degrees

// Maximum number of boats to jitter before showing location popup
const MAX_JITTER_COUNT = 8;

// Minimum number of boats to form a location group (anything less shows individually)
const MIN_LOCATION_GROUP = 9;

// One degree of latitude is ~111 km at the equator (used for degree↔meter conversion).
const METERS_PER_DEGREE_AT_EQUATOR = 111_000;

// Jitter-radius shaping (see getJitterRadius). Tuned visually against the globe view.
const JITTER_RADIUS_MIN_DEGREES = 0.0005;
const JITTER_RADIUS_MAX_DEGREES = 0.03;
const JITTER_RADIUS_PER_ALTITUDE = 0.0075;

// Above this altitude (3D camera units) we skip per-marker jitter and let
// the upstream clusterer handle overlap.
const JITTER_DISABLE_ALTITUDE = 2.0;

// Maps a Leaflet zoom level to an altitude-equivalent so the same
// getJitterRadius curve works for both 3D and 2D map views.
const ZOOM_TO_ALTITUDE_NUMERATOR = 49;

export interface JitteredBoat {
  boat: BoatListing;
  originalLat: number;
  originalLng: number;
  displayLat: number;
  displayLng: number;
  isJittered: boolean;
}

export interface LocationGroup {
  centerLat: number;
  centerLng: number;
  boats: BoatListing[];
  count: number;
  avgPrice: number;
  isLocationGroup: true;
}

export interface ProcessedMarker {
  type: 'individual' | 'jittered' | 'location-group';
  lat: number;
  lng: number;
  boat?: BoatListing;
  boats?: BoatListing[];
  originalLat?: number;
  originalLng?: number;
  count?: number;
  avgPrice?: number;
}

/**
 * Groups boats by their location within a tolerance threshold.
 * Returns a Map where keys are location identifiers and values are arrays of boats.
 */
function groupByLocation(
  boats: { lat: number; lng: number; boat: BoatListing }[],
  threshold: number = CO_LOCATION_THRESHOLD
): Map<string, { lat: number; lng: number; boat: BoatListing }[]> {
  const groups = new Map<string, { lat: number; lng: number; boat: BoatListing }[]>();

  // Use a grid-based approach for efficient grouping
  // Round coordinates to threshold precision
  const precision = Math.ceil(-Math.log10(threshold));

  boats.forEach((point) => {
    // Create a grid key based on rounded coordinates
    const gridLat = point.lat.toFixed(precision);
    const gridLng = point.lng.toFixed(precision);
    const key = `${gridLat},${gridLng}`;

    if (!groups.has(key)) {
      groups.set(key, []);
    }
    groups.get(key)!.push(point);
  });

  return groups;
}

/**
 * Calculates the jitter radius based on zoom level (altitude for 3D, zoom for 2D).
 * Smaller radius at closer zoom levels to prevent markers from spreading too far.
 */
export function getJitterRadius(altitude: number): number {
  // At altitude 2.0: ~0.015 degrees spread (about 1.5km)
  // At altitude 0.5: ~0.004 degrees spread (about 400m)
  // At altitude 0.15: ~0.001 degrees spread (about 100m)
  const radius = Math.max(JITTER_RADIUS_MIN_DEGREES, altitude * JITTER_RADIUS_PER_ALTITUDE);
  return Math.min(radius, JITTER_RADIUS_MAX_DEGREES); // Cap at ~3km spread
}

/**
 * Calculates the jitter radius for Leaflet zoom levels.
 * Mapping: zoom 5 → large spread, zoom 15 → small spread
 */
export function getJitterRadiusForZoom(zoom: number): number {
  // Convert zoom to altitude-like value and use same calculation
  // zoom 5 → altitude ~4, zoom 10 → altitude ~1, zoom 15 → altitude ~0.2
  const altitude = ZOOM_TO_ALTITUDE_NUMERATOR / (zoom * zoom);
  return getJitterRadius(altitude);
}

/**
 * Arranges boats in a circular pattern around a center point.
 */
function arrangeInCircle(
  boats: { lat: number; lng: number; boat: BoatListing }[],
  radius: number
): ProcessedMarker[] {
  if (boats.length === 0) return [];

  // Calculate center point
  const centerLat = boats.reduce((sum, b) => sum + b.lat, 0) / boats.length;
  const centerLng = boats.reduce((sum, b) => sum + b.lng, 0) / boats.length;

  // Adjust radius based on number of boats to prevent overcrowding
  const adjustedRadius = radius * Math.max(0.5, Math.min(1.5, boats.length / 4));

  return boats.map((point, index) => {
    // Calculate angle for this boat (evenly distributed around circle)
    const angle = (2 * Math.PI * index) / boats.length;

    // Add slight randomization to prevent perfect alignment
    const jitterAngle = angle + (Math.random() - 0.5) * 0.1;
    const jitterRadius = adjustedRadius * (0.9 + Math.random() * 0.2);

    // Adjust for latitude compression at higher latitudes
    const latFactor = Math.cos(centerLat * Math.PI / 180);

    return {
      type: 'jittered' as const,
      lat: centerLat + jitterRadius * Math.sin(jitterAngle),
      lng: centerLng + (jitterRadius * Math.cos(jitterAngle)) / Math.max(0.5, latFactor),
      boat: point.boat,
      originalLat: point.lat,
      originalLng: point.lng
    };
  });
}

/**
 * Creates a location group marker for 9+ boats at the same spot.
 */
function createLocationGroup(
  boats: { lat: number; lng: number; boat: BoatListing }[]
): ProcessedMarker {
  const centerLat = boats.reduce((sum, b) => sum + b.lat, 0) / boats.length;
  const centerLng = boats.reduce((sum, b) => sum + b.lng, 0) / boats.length;
  const avgPrice = boats.reduce((sum, b) => sum + b.boat.price, 0) / boats.length;

  return {
    type: 'location-group',
    lat: centerLat,
    lng: centerLng,
    boats: boats.map(b => b.boat),
    count: boats.length,
    avgPrice
  };
}

/**
 * Main function: Processes boat coordinates and applies jittering or grouping.
 *
 * @param boats - Array of boats with coordinates
 * @param altitude - Current zoom level (altitude for 3D, converted for 2D)
 * @param enableJittering - Whether to apply jittering (disabled at far zoom)
 * @returns Array of processed markers ready for rendering
 */
export function processCoordinates(
  boats: BoatListing[],
  altitude: number,
  enableJittering: boolean = true
): ProcessedMarker[] {
  const boatsWithCoords = boats
    .filter(boat =>
      boat.latitude != null &&
      boat.longitude != null &&
      Math.abs(boat.latitude) <= 90 &&
      Math.abs(boat.longitude) <= 180
    )
    .map(boat => ({
      lat: boat.latitude!,
      lng: boat.longitude!,
      boat
    }));

  if (!enableJittering || altitude > JITTER_DISABLE_ALTITUDE) {
    // At far zoom, just return individual markers (clustering will handle overlap)
    return boatsWithCoords.map(point => ({
      type: 'individual' as const,
      lat: point.lat,
      lng: point.lng,
      boat: point.boat
    }));
  }

  // Group boats by location
  const locationGroups = groupByLocation(boatsWithCoords);
  const jitterRadius = getJitterRadius(altitude);

  const result: ProcessedMarker[] = [];

  locationGroups.forEach((group) => {
    if (group.length === 1) {
      // Single boat - no jitter needed
      result.push({
        type: 'individual',
        lat: group[0].lat,
        lng: group[0].lng,
        boat: group[0].boat
      });
    } else if (group.length <= MAX_JITTER_COUNT) {
      // Small group (2-8 boats) - arrange in circle
      result.push(...arrangeInCircle(group, jitterRadius));
    } else {
      // Large group (9+ boats) - create location group marker
      result.push(createLocationGroup(group));
    }
  });

  return result;
}

/**
 * Checks if a marker is a location group (for conditional rendering).
 */
export function isLocationGroup(marker: ProcessedMarker): marker is ProcessedMarker & { type: 'location-group' } {
  return marker.type === 'location-group';
}

/**
 * Checks if a marker is jittered (for showing original location indicator).
 */
export function isJitteredMarker(marker: ProcessedMarker): boolean {
  return marker.type === 'jittered';
}

/**
 * Gets the co-location threshold in meters (approximate).
 */
export function getCoLocationThresholdMeters(): number {
  // 0.0001 degrees ≈ 11.1 meters at the equator
  return CO_LOCATION_THRESHOLD * METERS_PER_DEGREE_AT_EQUATOR;
}

/**
 * Utility: Calculate distance between two points in degrees (Euclidean approximation).
 */
export function distanceDegrees(lat1: number, lng1: number, lat2: number, lng2: number): number {
  const latDiff = lat2 - lat1;
  const lngDiff = lng2 - lng1;
  return Math.sqrt(latDiff * latDiff + lngDiff * lngDiff);
}

/**
 * Utility: Check if two points are co-located within threshold.
 */
export function areColocated(
  lat1: number,
  lng1: number,
  lat2: number,
  lng2: number,
  threshold: number = CO_LOCATION_THRESHOLD
): boolean {
  return distanceDegrees(lat1, lng1, lat2, lng2) < threshold;
}

export { CO_LOCATION_THRESHOLD, MAX_JITTER_COUNT, MIN_LOCATION_GROUP };
