/**
 * Location-intelligence HTTP surface used by the trip-planning wizard and
 * submission location selector. Every endpoint lives on
 * `/api/locationintelligence/*` (LocationIntelligenceController) and all
 * calls ride apiService so auth + CSRF + envelope unwrapping stay canonical.
 */

import { apiService } from '$lib/services/apiService';
import type { TravelAnalysisDto, TripOptimizationDto } from '$lib/types/locationIntelligence';

/** Mirrors DTOs/Location/GeocodingDtos.cs ReverseGeocodingResult. */
export interface ReverseGeocodeResult {
  city?: string;
  state?: string;
  stateCode?: string;
  country?: string;
  countryCode?: string;
  postalCode?: string;
  street?: string;
  formattedAddress?: string;
  neighborhood?: string;
  county?: string;
}

/** Mirrors DTOs/Location/GeocodingDtos.cs GeocodingResult. */
export interface GeocodeResult {
  latitude: number;
  longitude: number;
  displayName?: string;
  confidence: number;
  placeType?: string;
}

export interface TravelAnalysisRequestBody {
  boatListingId: number;
  userLatitude: number;
  userLongitude: number;
}

export interface OptimizeTripRequestBody {
  boatIds: number[];
  userLatitude: number;
  userLongitude: number;
  /** Starting city/state (display only). */
  startCity?: string;
  startState?: string;
  /** Whether the route returns to the starting point (backend defaults true). */
  returnToStart?: boolean;
  /** Planned trip date (ISO) — affects seasonal pricing. */
  tripDate?: string;
  /** Number of travelers — affects hotel costs (backend defaults 1). */
  travelers?: number;
  /** Preferred travel method (backend defaults "Auto"). */
  preferredMethod?: 'Driving' | 'Flying' | 'Auto';
  /** Travel budget — drives recommendations. */
  budget?: number;
}

export interface SaveOptimizedTripRequestBody {
  name: string;
  optimization: TripOptimizationDto;
  tripDate?: string;
  notes?: string;
}

/** Coordinates → address. Returns null when no address matches. */
export async function reverseGeocode(lat: number, lon: number): Promise<ReverseGeocodeResult | null> {
  const response = await apiService.get<ReverseGeocodeResult>(
    `/api/locationintelligence/reverse-geocode?lat=${lat}&lon=${lon}`
  );
  if (!response.success) {
    throw new Error(response.error || 'Reverse geocode failed');
  }
  return response.data ?? null;
}

/** Address → coordinates. Returns null when the address can't be resolved. */
export async function geocodeAddress(address: string): Promise<GeocodeResult | null> {
  const response = await apiService.get<GeocodeResult>(
    `/api/locationintelligence/geocode?address=${encodeURIComponent(address)}`
  );
  if (!response.success) {
    // A 404 means "no match", which callers treat as an empty result.
    if (response.error?.toLowerCase().includes('no location')) return null;
    throw new Error(response.error || 'Geocode failed');
  }
  return response.data ?? null;
}

export async function analyzeTravel(body: TravelAnalysisRequestBody): Promise<TravelAnalysisDto> {
  const response = await apiService.get<TravelAnalysisDto>(
    `/api/locationintelligence/travel-analysis/${body.boatListingId}?lat=${body.userLatitude}&lng=${body.userLongitude}`
  );
  if (!response.success || !response.data) {
    throw new Error(response.error || 'Travel analysis failed');
  }
  return response.data;
}

export async function optimizeTrip(body: OptimizeTripRequestBody): Promise<TripOptimizationDto> {
  // Backend OptimizeTripRequest binds startLatitude/startLongitude — the old
  // userLatitude/userLongitude keys were silently dropped, so optimization
  // always fell back to the user's saved home location.
  const response = await apiService.post<TripOptimizationDto>('/api/locationintelligence/optimize-trip', {
    boatIds: body.boatIds,
    startLatitude: body.userLatitude,
    startLongitude: body.userLongitude,
    startCity: body.startCity,
    startState: body.startState,
    returnToStart: body.returnToStart,
    tripDate: body.tripDate,
    travelers: body.travelers,
    preferredMethod: body.preferredMethod,
    budget: body.budget
  });
  if (!response.success || !response.data) {
    throw new Error(response.error || 'Optimize trip failed');
  }
  return response.data;
}

/** Persist a multi-boat optimization result (POST optimized-trips). */
export async function saveOptimizedTrip(body: SaveOptimizedTripRequestBody): Promise<void> {
  const response = await apiService.post('/api/locationintelligence/optimized-trips', body);
  if (!response.success) {
    throw new Error(response.error || 'Save trip plan failed');
  }
}

export async function searchMarinas<T = unknown>(query: string, limit = 20): Promise<T[]> {
  const response = await apiService.get<T[]>(
    `/api/locationintelligence/search-marinas?query=${encodeURIComponent(query)}&limit=${limit}`
  );
  if (!response.success) {
    throw new Error(response.error || 'Failed to search marinas');
  }
  return response.data ?? [];
}

export async function searchLocations<T = unknown>(query: string, limit = 20): Promise<T[]> {
  const response = await apiService.get<T[]>(
    `/api/locationintelligence/search-locations?query=${encodeURIComponent(query)}&limit=${limit}`
  );
  if (!response.success) {
    throw new Error(response.error || 'Failed to search locations');
  }
  return response.data ?? [];
}
