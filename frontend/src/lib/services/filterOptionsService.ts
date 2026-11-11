/**
 * Filter options service for boat specifications.
 *
 * Fetches the static `/api/boats/filter-options` endpoint used by the
 * specification-mode filter UI. Listings-mode filter options live on
 * `apiService.getBoatListingFilterOptions()`.
 *
 * Routed through `apiService` so the Authorization: Bearer header is
 * attached — the endpoint is auth-required.
 */

import { apiService } from './apiService';

export interface BoatFilterOptionsResponse {
  makes?: string[];
  categories?: string[];
  hullTypes?: string[];
  conditions?: string[];
  keelTypes?: string[];
  rigTypes?: string[];
  designers?: string[];
  builders?: string[];
}

export async function getBoatSpecificationFilterOptions(): Promise<BoatFilterOptionsResponse> {
  const response = await apiService.get<BoatFilterOptionsResponse>('/api/boats/filter-options');
  if (!response.success || !response.data) {
    throw new Error(response.error || 'Filter options request failed');
  }
  return response.data;
}
