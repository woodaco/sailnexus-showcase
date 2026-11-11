import { describe, it, expect, vi, beforeEach } from 'vitest';
import type { ApiResponse } from '$lib/services/apiService';
import {
	reverseGeocode,
	geocodeAddress,
	analyzeTravel,
	optimizeTrip,
	saveOptimizedTrip,
	searchMarinas,
	searchLocations
} from '../locationIntelligenceService';

// The service rides apiService for every call (auth + CSRF + envelope
// unwrapping stay canonical), so the tests mock apiService.get/post and
// assert against the canonical ApiResponse envelope { success, data?, error? }.
const getMock = vi.fn();
const postMock = vi.fn();

vi.mock('$lib/services/apiService', () => ({
	apiService: {
		get: (...args: unknown[]) => getMock(...args),
		post: (...args: unknown[]) => postMock(...args)
	}
}));

/** Build a successful canonical envelope. */
function ok<T>(data: T): ApiResponse<T> {
	return { success: true, data };
}

/** Build a failing canonical envelope with an error message. */
function fail<T>(error: string): ApiResponse<T> {
	return { success: false, error };
}

describe('locationIntelligenceService', () => {
	beforeEach(() => {
		getMock.mockReset();
		postMock.mockReset();
	});

	describe('reverseGeocode', () => {
		it('GETs /api/locationintelligence/reverse-geocode with lat+lon and returns the result', async () => {
			getMock.mockResolvedValueOnce(ok({ formattedAddress: '1 Main St' }));
			const result = await reverseGeocode(37.7, -122.4);
			expect(getMock).toHaveBeenCalledWith(
				'/api/locationintelligence/reverse-geocode?lat=37.7&lon=-122.4'
			);
			expect(result).not.toBeNull();
			expect(result?.formattedAddress).toBe('1 Main St');
		});

		it('returns null when the envelope carries no data', async () => {
			getMock.mockResolvedValueOnce(ok(undefined));
			await expect(reverseGeocode(0, 0)).resolves.toBeNull();
		});

		it('throws on an unsuccessful envelope', async () => {
			getMock.mockResolvedValueOnce(fail('Reverse geocode failed'));
			await expect(reverseGeocode(0, 0)).rejects.toThrow('Reverse geocode failed');
		});
	});

	describe('geocodeAddress', () => {
		it('URL-encodes the address parameter', async () => {
			getMock.mockResolvedValueOnce(ok({ latitude: 38.9, longitude: -76.5, confidence: 1 }));
			await geocodeAddress('Annapolis, MD 21401');
			expect(getMock).toHaveBeenCalledWith(
				'/api/locationintelligence/geocode?address=Annapolis%2C%20MD%2021401'
			);
		});

		it('returns the parsed data', async () => {
			const data = { latitude: 38.9, longitude: -76.5, confidence: 1, displayName: 'Annapolis' };
			getMock.mockResolvedValueOnce(ok(data));
			const result = await geocodeAddress('Annapolis');
			expect(result).toEqual(data);
		});

		it('returns null on a "no location" error rather than throwing', async () => {
			getMock.mockResolvedValueOnce(fail('No location matched the query'));
			await expect(geocodeAddress('?')).resolves.toBeNull();
		});

		it('throws on other unsuccessful envelopes', async () => {
			getMock.mockResolvedValueOnce(fail('Geocode failed'));
			await expect(geocodeAddress('?')).rejects.toThrow('Geocode failed');
		});
	});

	describe('analyzeTravel', () => {
		it('GETs the travel-analysis endpoint with boat id + coords', async () => {
			getMock.mockResolvedValueOnce(ok({ travelTime: 60 }));
			await analyzeTravel({ boatListingId: 1, userLatitude: 37.7, userLongitude: -122.4 });
			expect(getMock).toHaveBeenCalledWith(
				'/api/locationintelligence/travel-analysis/1?lat=37.7&lng=-122.4'
			);
		});

		it('throws when the envelope is unsuccessful', async () => {
			getMock.mockResolvedValueOnce(fail('Travel analysis failed'));
			await expect(
				analyzeTravel({ boatListingId: 1, userLatitude: 0, userLongitude: 0 })
			).rejects.toThrow('Travel analysis failed');
		});

		it('throws when the envelope succeeds but carries no data', async () => {
			getMock.mockResolvedValueOnce(ok(undefined));
			await expect(
				analyzeTravel({ boatListingId: 1, userLatitude: 0, userLongitude: 0 })
			).rejects.toThrow();
		});
	});

	describe('optimizeTrip', () => {
		it('POSTs with boatIds mapped to startLatitude/startLongitude', async () => {
			postMock.mockResolvedValueOnce(ok({ route: [] }));
			await optimizeTrip({ boatIds: [1, 2, 3], userLatitude: 37.7, userLongitude: -122.4 });
			expect(postMock).toHaveBeenCalledWith('/api/locationintelligence/optimize-trip', {
				boatIds: [1, 2, 3],
				startLatitude: 37.7,
				startLongitude: -122.4
			});
		});

		it('throws on an unsuccessful envelope', async () => {
			postMock.mockResolvedValueOnce(fail('Optimize trip failed'));
			await expect(
				optimizeTrip({ boatIds: [1], userLatitude: 0, userLongitude: 0 })
			).rejects.toThrow('Optimize trip failed');
		});
	});

	describe('saveOptimizedTrip', () => {
		it('POSTs the body to optimized-trips and resolves with no return value', async () => {
			postMock.mockResolvedValueOnce(ok(undefined));
			// Deliberately partial body — only the shape the assertion needs.
			const body = { name: 'Trip A' } as unknown as Parameters<typeof saveOptimizedTrip>[0];
			await expect(saveOptimizedTrip(body)).resolves.toBeUndefined();
			expect(postMock).toHaveBeenCalledWith('/api/locationintelligence/optimized-trips', body);
		});

		it('throws on an unsuccessful envelope', async () => {
			postMock.mockResolvedValueOnce(fail('Save trip plan failed'));
			await expect(
				saveOptimizedTrip({} as unknown as Parameters<typeof saveOptimizedTrip>[0])
			).rejects.toThrow('Save trip plan failed');
		});
	});

	describe('searchMarinas', () => {
		it('builds URL with query + limit', async () => {
			getMock.mockResolvedValueOnce(ok([{ id: 1, name: 'Marina X' }]));
			await searchMarinas('Annapolis', 5);
			expect(getMock).toHaveBeenCalledWith(
				'/api/locationintelligence/search-marinas?query=Annapolis&limit=5'
			);
		});

		it('defaults limit to 20', async () => {
			getMock.mockResolvedValueOnce(ok([]));
			await searchMarinas('x');
			expect(String(getMock.mock.calls[0][0])).toContain('&limit=20');
		});

		it('throws "Failed to search marinas" on an unsuccessful envelope', async () => {
			getMock.mockResolvedValueOnce(fail('Failed to search marinas'));
			await expect(searchMarinas('x')).rejects.toThrow('Failed to search marinas');
		});
	});

	describe('searchLocations', () => {
		it('URL-encodes special characters in the query', async () => {
			getMock.mockResolvedValueOnce(ok([]));
			await searchLocations('San Francisco, CA');
			expect(String(getMock.mock.calls[0][0])).toContain('query=San%20Francisco%2C%20CA');
		});

		it('throws "Failed to search locations" on an unsuccessful envelope', async () => {
			getMock.mockResolvedValueOnce(fail('Failed to search locations'));
			await expect(searchLocations('x')).rejects.toThrow('Failed to search locations');
		});
	});
});
