import { douglasPeucker, epsilonForZoom, LOD_FULL_DETAIL_ZOOM, type LatLngPoint } from '../douglasPeucker';

const p = (lat: number, lng: number): LatLngPoint => ({ lat, lng });

describe('douglasPeucker', () => {
  it('returns a copy of the input when length <= 2', () => {
    const input = [p(0, 0), p(1, 1)];
    const result = douglasPeucker(input, 0.1);
    expect(result).toEqual(input);
    expect(result).not.toBe(input); // copy, not the same reference
  });

  it('returns a copy when epsilon <= 0', () => {
    const input = [p(0, 0), p(1, 1), p(2, 2)];
    expect(douglasPeucker(input, 0)).toEqual(input);
    expect(douglasPeucker(input, -1)).toEqual(input);
  });

  it('drops collinear interior points whose perpendicular distance is 0', () => {
    // Three collinear points along y=x. Middle should be dropped at any epsilon > 0.
    const input = [p(0, 0), p(1, 1), p(2, 2)];
    const result = douglasPeucker(input, 0.01);
    expect(result).toEqual([p(0, 0), p(2, 2)]);
  });

  it('preserves a point that exceeds epsilon perpendicular distance', () => {
    // Triangle vertex protrudes 1 degree off the chord; epsilon 0.1 keeps it.
    const input = [p(0, 0), p(1, 0), p(2, 0)];
    input[1] = p(1, 1); // bump middle off the line
    const result = douglasPeucker(input, 0.1);
    expect(result).toHaveLength(3);
  });

  it('drops a barely-off-line interior point when epsilon is large enough', () => {
    const input = [p(0, 0), p(1, 0.001), p(2, 0)];
    const result = douglasPeucker(input, 0.1);
    expect(result).toEqual([p(0, 0), p(2, 0)]);
  });

  it('always preserves the first and last point', () => {
    const input = [p(0, 0), p(1, 0), p(2, 0), p(3, 0), p(4, 0)];
    const result = douglasPeucker(input, 5); // huge epsilon — everything else dropped
    expect(result).toEqual([p(0, 0), p(4, 0)]);
  });

  it('handles coincident endpoints by measuring point-to-point distance', () => {
    // a == b → distance is just |p - a|. The interior point at (1, 1) has
    // distance sqrt(2) ≈ 1.414 from the coincident endpoints, so it survives
    // an epsilon of 0.1.
    const input = [p(0, 0), p(1, 1), p(0, 0)];
    const result = douglasPeucker(input, 0.1);
    expect(result).toHaveLength(3);
  });

  it('preserves point order in the output', () => {
    const input = [p(0, 0), p(1, 5), p(2, -5), p(3, 5), p(4, 0)];
    const result = douglasPeucker(input, 0.1);
    // Whatever survives must be in original index order.
    const lats = result.map((q) => q.lat);
    expect([...lats].sort((a, b) => a - b)).toEqual(lats);
  });

  it('does not blow the call stack on long inputs (iterative impl)', () => {
    const long: LatLngPoint[] = Array.from({ length: 20_000 }, (_, i) => p(i, 0));
    expect(() => douglasPeucker(long, 0.01)).not.toThrow();
    // Every point is on a straight line, so only endpoints survive.
    expect(douglasPeucker(long, 0.01)).toEqual([p(0, 0), p(19_999, 0)]);
  });

  it('preserves the generic type (T extends LatLngPoint)', () => {
    interface Tagged extends LatLngPoint { id: number }
    const tagged: Tagged[] = [
      { lat: 0, lng: 0, id: 1 },
      { lat: 1, lng: 1, id: 2 },
      { lat: 2, lng: 2, id: 3 },
    ];
    const result = douglasPeucker(tagged, 0.01);
    // Endpoints kept with original `id` field intact
    expect(result[0].id).toBe(1);
    expect(result[result.length - 1].id).toBe(3);
  });
});

describe('epsilonForZoom', () => {
  it('returns 0 at zoom >= 10 (no simplification)', () => {
    expect(epsilonForZoom(10)).toBe(0);
    expect(epsilonForZoom(15)).toBe(0);
  });

  it('decreases monotonically as zoom increases', () => {
    const z0 = epsilonForZoom(0);
    const z3 = epsilonForZoom(3);
    const z5 = epsilonForZoom(5);
    const z9 = epsilonForZoom(9);
    expect(z0).toBeGreaterThan(z3);
    expect(z3).toBeGreaterThan(z5);
    expect(z5).toBeGreaterThan(z9);
    expect(z9).toBeGreaterThan(0);
  });

  it('matches the documented formula 1.5 * 360 / (256 * 2^zoom)', () => {
    const zoom = 3;
    const expected = (1.5 * 360) / (256 * Math.pow(2, zoom));
    expect(epsilonForZoom(zoom)).toBeCloseTo(expected, 10);
  });
});

describe('LOD_FULL_DETAIL_ZOOM constant', () => {
  it('is exported and is a sensible Leaflet zoom level', () => {
    expect(LOD_FULL_DETAIL_ZOOM).toBe(6);
  });
});
