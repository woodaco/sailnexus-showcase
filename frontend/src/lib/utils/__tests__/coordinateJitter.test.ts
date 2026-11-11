import type { BoatListing } from '$lib/types/boat';
import {
	getJitterRadius,
	getJitterRadiusForZoom,
	processCoordinates,
	isLocationGroup,
	isJitteredMarker,
	distanceDegrees,
	areColocated,
	CO_LOCATION_THRESHOLD,
	MAX_JITTER_COUNT,
	MIN_LOCATION_GROUP,
	type ProcessedMarker
} from '../coordinateJitter';

// Helpers

/** Creates a minimal BoatListing with required fields and optional lat/lng. */
function makeBoat(overrides: Partial<BoatListing> & { id: number }): BoatListing {
	return {
		price: 50000,
		imageCount: 0,
		dealScore: 5,
		lastUpdatedDate: '2025-01-01',
		hasPriceReduction: false,
		imageUrls: [],
		createdAt: '2025-01-01',
		updatedAt: '2025-01-01',
		...overrides
	} as BoatListing;
}

/** Creates N boats all colocated at the given lat/lng. */
function makeColocatedBoats(count: number, lat: number, lng: number): BoatListing[] {
	return Array.from({ length: count }, (_, i) =>
		makeBoat({ id: i + 1, latitude: lat, longitude: lng, price: 10000 * (i + 1) })
	);
}

// Tests

describe('getJitterRadius', () => {
	it('should return the minimum cap (0.0005) for very small altitudes', () => {
		// altitude * 0.0075 = 0.01 * 0.0075 = 0.000075 < 0.0005
		expect(getJitterRadius(0.01)).toBe(0.0005);
	});

	it('should return the minimum cap for altitude zero', () => {
		expect(getJitterRadius(0)).toBe(0.0005);
	});

	it('should return the minimum cap for negative altitudes', () => {
		expect(getJitterRadius(-1)).toBe(0.0005);
	});

	it('should return the maximum cap (0.03) for very large altitudes', () => {
		// altitude * 0.0075 = 100 * 0.0075 = 0.75 > 0.03
		expect(getJitterRadius(100)).toBe(0.03);
	});

	it('should scale linearly for mid-range altitudes', () => {
		// altitude * 0.0075 = 1.0 * 0.0075 = 0.0075
		expect(getJitterRadius(1.0)).toBe(0.0075);
	});

	it('should return correct value at altitude 2.0', () => {
		// 2.0 * 0.0075 = 0.015
		expect(getJitterRadius(2.0)).toBe(0.015);
	});

	it('should return correct value at altitude 0.5', () => {
		// 0.5 * 0.0075 = 0.00375
		expect(getJitterRadius(0.5)).toBe(0.00375);
	});

	it('should return correct value at altitude 0.15', () => {
		// 0.15 * 0.0075 = 0.001125
		expect(getJitterRadius(0.15)).toBe(0.001125);
	});

	it('should hit the max cap precisely at altitude 4.0', () => {
		// 4.0 * 0.0075 = 0.03 → exactly the cap
		expect(getJitterRadius(4.0)).toBe(0.03);
	});
});

describe('getJitterRadiusForZoom', () => {
	it('should return a large radius at zoom level 5 (zoomed out)', () => {
		// altitude = 49 / (5*5) = 49/25 = 1.96 → radius = max(0.0005, 1.96*0.0075) = 0.0147
		const radius = getJitterRadiusForZoom(5);
		expect(radius).toBeCloseTo(0.0147, 4);
	});

	it('should return a small radius at zoom level 15 (zoomed in)', () => {
		// altitude = 49 / (15*15) = 49/225 ≈ 0.2178 → radius = 0.2178 * 0.0075 ≈ 0.001633
		const radius = getJitterRadiusForZoom(15);
		expect(radius).toBeCloseTo(0.001633, 4);
	});

	it('should return a medium radius at zoom level 10', () => {
		// altitude = 49 / 100 = 0.49 → radius = 0.49 * 0.0075 = 0.003675
		const radius = getJitterRadiusForZoom(10);
		expect(radius).toBeCloseTo(0.003675, 4);
	});

	it('should decrease radius as zoom increases', () => {
		const r5 = getJitterRadiusForZoom(5);
		const r10 = getJitterRadiusForZoom(10);
		const r15 = getJitterRadiusForZoom(15);
		expect(r5).toBeGreaterThan(r10);
		expect(r10).toBeGreaterThan(r15);
	});

	it('should cap at maximum for very low zoom', () => {
		// zoom = 1 → altitude = 49 → radius = min(49*0.0075, 0.03) = min(0.3675, 0.03) = 0.03
		expect(getJitterRadiusForZoom(1)).toBe(0.03);
	});
});

describe('processCoordinates', () => {
	it('should return empty array for empty input', () => {
		const result = processCoordinates([], 1.0);
		expect(result).toEqual([]);
	});

	it('should return individual marker for a single boat', () => {
		const boats = [makeBoat({ id: 1, latitude: 42.0, longitude: -71.0 })];
		const result = processCoordinates(boats, 1.0);
		expect(result).toHaveLength(1);
		expect(result[0].type).toBe('individual');
		expect(result[0].lat).toBe(42.0);
		expect(result[0].lng).toBe(-71.0);
		expect(result[0].boat?.id).toBe(1);
	});

	it('should jitter 2 colocated boats into jittered markers', () => {
		const boats = makeColocatedBoats(2, 42.0, -71.0);
		const result = processCoordinates(boats, 1.0);
		expect(result).toHaveLength(2);
		result.forEach((marker) => {
			expect(marker.type).toBe('jittered');
			expect(marker.originalLat).toBe(42.0);
			expect(marker.originalLng).toBe(-71.0);
		});
		// The two markers should be at different display positions
		const positions = result.map((m) => `${m.lat},${m.lng}`);
		expect(new Set(positions).size).toBe(2);
	});

	it('should jitter 8 colocated boats (max jitter count)', () => {
		const boats = makeColocatedBoats(8, 42.0, -71.0);
		const result = processCoordinates(boats, 1.0);
		expect(result).toHaveLength(8);
		result.forEach((marker) => {
			expect(marker.type).toBe('jittered');
		});
	});

	it('should create location group for 9+ colocated boats', () => {
		const boats = makeColocatedBoats(9, 42.0, -71.0);
		const result = processCoordinates(boats, 1.0);
		expect(result).toHaveLength(1);
		expect(result[0].type).toBe('location-group');
		expect(result[0].count).toBe(9);
		expect(result[0].boats).toHaveLength(9);
	});

	it('should compute avgPrice for location groups', () => {
		const boats = makeColocatedBoats(10, 42.0, -71.0);
		// prices are 10000, 20000, ... 100000 → avg = 55000
		const result = processCoordinates(boats, 1.0);
		expect(result).toHaveLength(1);
		expect(result[0].avgPrice).toBe(55000);
	});

	it('should return individual markers when jittering is disabled', () => {
		const boats = makeColocatedBoats(5, 42.0, -71.0);
		const result = processCoordinates(boats, 1.0, false);
		expect(result).toHaveLength(5);
		result.forEach((marker) => {
			expect(marker.type).toBe('individual');
		});
	});

	it('should return individual markers when altitude > 2.0 (far zoom)', () => {
		const boats = makeColocatedBoats(5, 42.0, -71.0);
		const result = processCoordinates(boats, 2.5);
		expect(result).toHaveLength(5);
		result.forEach((marker) => {
			expect(marker.type).toBe('individual');
		});
	});

	it('should filter out boats with null latitude', () => {
		const boats = [
			makeBoat({ id: 1, latitude: null as unknown as undefined, longitude: -71.0 }),
			makeBoat({ id: 2, latitude: 42.0, longitude: -71.0 })
		];
		const result = processCoordinates(boats, 1.0);
		expect(result).toHaveLength(1);
		expect(result[0].boat?.id).toBe(2);
	});

	it('should filter out boats with null longitude', () => {
		const boats = [
			makeBoat({ id: 1, latitude: 42.0, longitude: null as unknown as undefined }),
			makeBoat({ id: 2, latitude: 42.0, longitude: -71.0 })
		];
		const result = processCoordinates(boats, 1.0);
		expect(result).toHaveLength(1);
		expect(result[0].boat?.id).toBe(2);
	});

	it('should filter out boats with undefined coordinates', () => {
		const boats = [
			makeBoat({ id: 1 }), // no latitude/longitude
			makeBoat({ id: 2, latitude: 42.0, longitude: -71.0 })
		];
		const result = processCoordinates(boats, 1.0);
		expect(result).toHaveLength(1);
	});

	it('should filter out boats with latitude out of range (> 90)', () => {
		const boats = [
			makeBoat({ id: 1, latitude: 91, longitude: -71.0 }),
			makeBoat({ id: 2, latitude: 42.0, longitude: -71.0 })
		];
		const result = processCoordinates(boats, 1.0);
		expect(result).toHaveLength(1);
		expect(result[0].boat?.id).toBe(2);
	});

	it('should filter out boats with longitude out of range (> 180)', () => {
		const boats = [
			makeBoat({ id: 1, latitude: 42.0, longitude: 181 }),
			makeBoat({ id: 2, latitude: 42.0, longitude: -71.0 })
		];
		const result = processCoordinates(boats, 1.0);
		expect(result).toHaveLength(1);
		expect(result[0].boat?.id).toBe(2);
	});

	it('should handle mixed groups: some colocated, some not', () => {
		const boats = [
			// Group 1: 3 boats at same location (will be jittered)
			makeBoat({ id: 1, latitude: 42.0, longitude: -71.0, price: 10000 }),
			makeBoat({ id: 2, latitude: 42.0, longitude: -71.0, price: 20000 }),
			makeBoat({ id: 3, latitude: 42.0, longitude: -71.0, price: 30000 }),
			// Group 2: 1 boat at different location (individual)
			makeBoat({ id: 4, latitude: 50.0, longitude: -1.0, price: 40000 })
		];
		const result = processCoordinates(boats, 1.0);

		const jittered = result.filter((m) => m.type === 'jittered');
		const individual = result.filter((m) => m.type === 'individual');

		expect(jittered).toHaveLength(3);
		expect(individual).toHaveLength(1);
		expect(individual[0].boat?.id).toBe(4);
	});

	it('should handle mixed groups with both jittered and location-group', () => {
		const boats = [
			// Group 1: 3 boats (jittered)
			...makeColocatedBoats(3, 42.0, -71.0),
			// Group 2: 10 boats (location group)
			...Array.from({ length: 10 }, (_, i) =>
				makeBoat({ id: 100 + i, latitude: 50.0, longitude: -1.0, price: 5000 })
			)
		];
		const result = processCoordinates(boats, 1.0);

		const jittered = result.filter((m) => m.type === 'jittered');
		const groups = result.filter((m) => m.type === 'location-group');

		expect(jittered).toHaveLength(3);
		expect(groups).toHaveLength(1);
		expect(groups[0].count).toBe(10);
	});

	it('should preserve boat reference in jittered markers', () => {
		const boats = makeColocatedBoats(3, 42.0, -71.0);
		const result = processCoordinates(boats, 1.0);
		const boatIds = result.map((m) => m.boat?.id).sort();
		expect(boatIds).toEqual([1, 2, 3]);
	});

	it('should accept boats at edge coordinates (lat=90, lng=180)', () => {
		const boats = [makeBoat({ id: 1, latitude: 90, longitude: 180 })];
		const result = processCoordinates(boats, 1.0);
		expect(result).toHaveLength(1);
	});

	it('should accept boats at negative edge coordinates (lat=-90, lng=-180)', () => {
		const boats = [makeBoat({ id: 1, latitude: -90, longitude: -180 })];
		const result = processCoordinates(boats, 1.0);
		expect(result).toHaveLength(1);
	});
});

describe('isLocationGroup', () => {
	it('should return true for location-group type marker', () => {
		const marker: ProcessedMarker = {
			type: 'location-group',
			lat: 42.0,
			lng: -71.0,
			boats: [],
			count: 10,
			avgPrice: 50000
		};
		expect(isLocationGroup(marker)).toBe(true);
	});

	it('should return false for individual type marker', () => {
		const marker: ProcessedMarker = {
			type: 'individual',
			lat: 42.0,
			lng: -71.0,
			boat: makeBoat({ id: 1 })
		};
		expect(isLocationGroup(marker)).toBe(false);
	});

	it('should return false for jittered type marker', () => {
		const marker: ProcessedMarker = {
			type: 'jittered',
			lat: 42.0,
			lng: -71.0,
			boat: makeBoat({ id: 1 }),
			originalLat: 42.0,
			originalLng: -71.0
		};
		expect(isLocationGroup(marker)).toBe(false);
	});
});

describe('isJitteredMarker', () => {
	it('should return true for jittered type marker', () => {
		const marker: ProcessedMarker = {
			type: 'jittered',
			lat: 42.001,
			lng: -71.001,
			boat: makeBoat({ id: 1 }),
			originalLat: 42.0,
			originalLng: -71.0
		};
		expect(isJitteredMarker(marker)).toBe(true);
	});

	it('should return false for individual type marker', () => {
		const marker: ProcessedMarker = {
			type: 'individual',
			lat: 42.0,
			lng: -71.0,
			boat: makeBoat({ id: 1 })
		};
		expect(isJitteredMarker(marker)).toBe(false);
	});

	it('should return false for location-group type marker', () => {
		const marker: ProcessedMarker = {
			type: 'location-group',
			lat: 42.0,
			lng: -71.0,
			boats: [],
			count: 10,
			avgPrice: 50000
		};
		expect(isJitteredMarker(marker)).toBe(false);
	});
});

describe('distanceDegrees', () => {
	it('should return 0 for the same point', () => {
		expect(distanceDegrees(42.0, -71.0, 42.0, -71.0)).toBe(0);
	});

	it('should compute correct Euclidean distance for a known case', () => {
		// 3-4-5 right triangle: lat diff = 3, lng diff = 4 → distance = 5
		expect(distanceDegrees(0, 0, 3, 4)).toBe(5);
	});

	it('should compute correct distance for horizontal offset', () => {
		expect(distanceDegrees(0, 0, 0, 1)).toBe(1);
	});

	it('should compute correct distance for vertical offset', () => {
		expect(distanceDegrees(0, 0, 1, 0)).toBe(1);
	});

	it('should compute correct distance for diagonal offset', () => {
		expect(distanceDegrees(0, 0, 1, 1)).toBeCloseTo(Math.SQRT2, 10);
	});

	it('should handle negative coordinates', () => {
		// distance from (-1, -1) to (1, 1) = sqrt(4 + 4) = sqrt(8) ≈ 2.828
		expect(distanceDegrees(-1, -1, 1, 1)).toBeCloseTo(Math.sqrt(8), 10);
	});
});

describe('areColocated', () => {
	it('should return true for two identical points', () => {
		expect(areColocated(42.0, -71.0, 42.0, -71.0)).toBe(true);
	});

	it('should return true for points within the default threshold', () => {
		// Default threshold is 0.0001; move half that distance
		expect(areColocated(42.0, -71.0, 42.00005, -71.0)).toBe(true);
	});

	it('should return false for points outside the default threshold', () => {
		// Move 0.001 degrees apart — well beyond 0.0001 threshold
		expect(areColocated(42.0, -71.0, 42.001, -71.0)).toBe(false);
	});

	it('should support a custom threshold', () => {
		// Points 0.5 degrees apart; custom threshold of 1.0 → colocated
		expect(areColocated(42.0, -71.0, 42.5, -71.0, 1.0)).toBe(true);
	});

	it('should return false when distance equals the threshold (strict less-than)', () => {
		// distanceDegrees(0,0,0.0001,0) = 0.0001 which is NOT < 0.0001
		expect(areColocated(0, 0, CO_LOCATION_THRESHOLD, 0)).toBe(false);
	});
});

describe('exported constants', () => {
	it('CO_LOCATION_THRESHOLD should be 0.0001', () => {
		expect(CO_LOCATION_THRESHOLD).toBe(0.0001);
	});

	it('MAX_JITTER_COUNT should be 8', () => {
		expect(MAX_JITTER_COUNT).toBe(8);
	});

	it('MIN_LOCATION_GROUP should be 9', () => {
		expect(MIN_LOCATION_GROUP).toBe(9);
	});
});
