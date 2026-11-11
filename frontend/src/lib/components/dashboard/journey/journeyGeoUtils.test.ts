import { describe, expect, it } from 'vitest';
import {
  bearingDegrees,
  classifyLeg,
  eventsToWaypoints,
  flightArcPosition,
  formatLatLng,
  haversineNauticalMiles,
  interpolateLatLng,
  interpolateSailboatPosition,
  isInlandPoint,
  totalNauticalMiles,
  type LatLng
} from './journeyGeoUtils';
import type { JourneyEvent } from '$lib/types/journey';

const NY: LatLng = { lat: 40.7128, lng: -74.006 };
const LONDON: LatLng = { lat: 51.5074, lng: -0.1278 };
const PARIS: LatLng = { lat: 48.8566, lng: 2.3522 };
const ANNAPOLIS: LatLng = { lat: 38.9784, lng: -76.4922 };
const CHICAGO: LatLng = { lat: 41.8781, lng: -87.6298 };

function mkEvent(id: string, iso: string, lat?: number, lng?: number): JourneyEvent {
  return {
    id,
    type: 10,
    category: 0,
    timestamp: iso,
    title: id,
    subtitle: null,
    description: null,
    location: lat != null && lng != null ? { latitude: lat, longitude: lng, displayName: id } : null,
    boat: null,
    search: null,
    threadKey: null,
    stageAtEvent: null,
    metadata: {},
    icon: 'Circle',
    gradientFrom: 'ocean-400',
    gradientTo: 'aqua-400',
    actionUrl: null,
    isMilestone: false,
    milestoneCode: null
  } as unknown as JourneyEvent;
}

describe('haversineNauticalMiles', () => {
  it('returns zero for identical points', () => {
    expect(haversineNauticalMiles(NY, NY)).toBe(0);
  });

  it('approximates NY→London at 3000 nm ± 50', () => {
    const d = haversineNauticalMiles(NY, LONDON);
    expect(d).toBeGreaterThan(2950);
    expect(d).toBeLessThan(3050);
  });

  it('is symmetric', () => {
    const ab = haversineNauticalMiles(NY, PARIS);
    const ba = haversineNauticalMiles(PARIS, NY);
    expect(Math.abs(ab - ba)).toBeLessThan(0.001);
  });
});

describe('bearingDegrees', () => {
  it('due-east bearing is ~90°', () => {
    const a: LatLng = { lat: 0, lng: 0 };
    const b: LatLng = { lat: 0, lng: 10 };
    const bearing = bearingDegrees(a, b);
    expect(bearing).toBeGreaterThan(89);
    expect(bearing).toBeLessThan(91);
  });

  it('due-north bearing is ~0°', () => {
    const a: LatLng = { lat: 0, lng: 0 };
    const b: LatLng = { lat: 10, lng: 0 };
    expect(bearingDegrees(a, b)).toBeCloseTo(0, 1);
  });

  it('is in [0, 360)', () => {
    const bearing = bearingDegrees(LONDON, NY);
    expect(bearing).toBeGreaterThanOrEqual(0);
    expect(bearing).toBeLessThan(360);
  });
});

describe('interpolateLatLng', () => {
  it('t=0 returns a, t=1 returns b', () => {
    const at0 = interpolateLatLng(NY, LONDON, 0);
    expect(at0.lat).toBeCloseTo(NY.lat, 5);
    expect(at0.lng).toBeCloseTo(NY.lng, 5);
    const at1 = interpolateLatLng(NY, LONDON, 1);
    expect(at1.lat).toBeCloseTo(LONDON.lat, 5);
    expect(at1.lng).toBeCloseTo(LONDON.lng, 5);
  });

  it('clamps t to [0,1]', () => {
    const atNeg = interpolateLatLng(NY, LONDON, -1);
    expect(atNeg.lat).toBeCloseTo(NY.lat, 5);
    expect(atNeg.lng).toBeCloseTo(NY.lng, 5);
    const atOver = interpolateLatLng(NY, LONDON, 2);
    expect(atOver.lat).toBeCloseTo(LONDON.lat, 5);
    expect(atOver.lng).toBeCloseTo(LONDON.lng, 5);
  });

  it('midpoint is halfway', () => {
    const mid = interpolateLatLng(NY, LONDON, 0.5);
    expect(mid.lat).toBeCloseTo((NY.lat + LONDON.lat) / 2, 5);
    expect(mid.lng).toBeCloseTo((NY.lng + LONDON.lng) / 2, 5);
  });
});

describe('eventsToWaypoints', () => {
  it('sorts by timestamp ascending', () => {
    const e1 = mkEvent('a', '2024-02-01T00:00:00Z', 1, 1);
    const e2 = mkEvent('b', '2024-01-01T00:00:00Z', 2, 2);
    const waypoints = eventsToWaypoints([e1, e2]);
    expect(waypoints.map((w) => w.event.id)).toEqual(['b', 'a']);
  });

  it('drops events without coordinates', () => {
    const e1 = mkEvent('a', '2024-01-01T00:00:00Z', 1, 1);
    const e2 = mkEvent('b', '2024-01-02T00:00:00Z');
    const waypoints = eventsToWaypoints([e1, e2]);
    expect(waypoints).toHaveLength(1);
    expect(waypoints[0].event.id).toBe('a');
  });
});

describe('totalNauticalMiles', () => {
  it('sums pairwise haversine distances', () => {
    const waypoints = [{ position: NY }, { position: PARIS }, { position: LONDON }];
    const total = totalNauticalMiles(waypoints);
    const expected =
      haversineNauticalMiles(NY, PARIS) + haversineNauticalMiles(PARIS, LONDON);
    expect(total).toBeCloseTo(expected, 3);
  });

  it('returns 0 for ≤1 waypoint', () => {
    expect(totalNauticalMiles([])).toBe(0);
    expect(totalNauticalMiles([{ position: NY }])).toBe(0);
  });
});

describe('interpolateSailboatPosition', () => {
  const waypoints = [
    { event: mkEvent('a', '2024-01-01T00:00:00Z', 0, 0), position: { lat: 0, lng: 0 } },
    { event: mkEvent('b', '2024-01-02T00:00:00Z', 0, 10), position: { lat: 0, lng: 10 } },
    { event: mkEvent('c', '2024-01-03T00:00:00Z', 10, 10), position: { lat: 10, lng: 10 } }
  ];

  it('before the first waypoint snaps to the start', () => {
    const { position, reachedIndex } = interpolateSailboatPosition(
      waypoints,
      new Date('2023-01-01T00:00:00Z').getTime()
    );
    expect(position).toEqual(waypoints[0].position);
    expect(reachedIndex).toBe(0);
  });

  it('after the last waypoint snaps to the end', () => {
    const { position, reachedIndex, t } = interpolateSailboatPosition(
      waypoints,
      new Date('2025-01-01T00:00:00Z').getTime()
    );
    expect(position).toEqual(waypoints[2].position);
    expect(reachedIndex).toBe(waypoints.length - 1);
    expect(t).toBe(1);
  });

  it('midway between two waypoints halfway in time', () => {
    const t = new Date('2024-01-01T12:00:00Z').getTime();
    const { position, reachedIndex } = interpolateSailboatPosition(waypoints, t);
    expect(reachedIndex).toBe(0);
    expect(position?.lat).toBeCloseTo(0, 5);
    expect(position?.lng).toBeCloseTo(5, 1);
  });

  it('returns null for empty waypoints', () => {
    const r = interpolateSailboatPosition([], 0);
    expect(r.position).toBeNull();
    expect(r.reachedIndex).toBe(-1);
  });
});

describe('classifyLeg / isInlandPoint', () => {
  it('coastal→coastal is sail', () => {
    expect(classifyLeg(NY, ANNAPOLIS)).toBe('sail');
  });

  it('inland point flags as inland', () => {
    expect(isInlandPoint(CHICAGO)).toBe(true);
  });

  it('coastal point does not flag as inland', () => {
    expect(isInlandPoint(NY)).toBe(false);
  });
});

describe('flightArcPosition', () => {
  it('t=0 returns ~from', () => {
    const { position } = flightArcPosition(NY, LONDON, 0);
    expect(position.lat).toBeCloseTo(NY.lat, 0);
    expect(position.lng).toBeCloseTo(NY.lng, 0);
  });

  it('t=1 returns ~to', () => {
    const { position } = flightArcPosition(NY, LONDON, 1);
    expect(position.lat).toBeCloseTo(LONDON.lat, 0);
    expect(position.lng).toBeCloseTo(LONDON.lng, 0);
  });

  it('bulges above the midpoint chord', () => {
    const { position } = flightArcPosition(NY, LONDON, 0.5);
    const chordMid = (NY.lat + LONDON.lat) / 2;
    expect(position.lat).toBeGreaterThan(chordMid);
  });
});

describe('formatLatLng', () => {
  it('formats a northern/western coord', () => {
    expect(formatLatLng({ lat: 38.9, lng: -76.4 })).toMatch(/38°\d{2}′N/);
    expect(formatLatLng({ lat: 38.9, lng: -76.4 })).toMatch(/76°\d{2}′W/);
  });

  it('handles null', () => {
    expect(formatLatLng(null)).toBe('—');
  });
});
