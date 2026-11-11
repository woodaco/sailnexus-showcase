/**
 * Recommendation page HTTP surface — `/api/recommendations/personalized`
 * and `/api/recommendations/interaction` interaction tracking. The
 * personalized endpoint takes a pre-built URLSearchParams (the
 * recommendation page builds it from active filter state).
 */

import { apiService } from '$lib/services/apiService';
import type { RecommendationResult } from '$lib/types/recommendations';

export async function getPersonalizedRecommendations(
  queryParams: URLSearchParams
): Promise<RecommendationResult> {
  // Routed through apiService so the response rides the canonical ApiResponse
  // envelope (auth + CSRF handled centrally) instead of a bare-object fetch.
  const response = await apiService.get<RecommendationResult>(
    `/api/recommendations/personalized?${queryParams.toString()}`
  );
  if (!response.success || !response.data) {
    throw new Error(response.error || 'Failed to load recommendations');
  }
  return response.data;
}

export interface UserInteractionPayload {
  boatListingId: number;
  interactionType: string;
  properties?: Record<string, unknown>;
}

export async function trackUserInteraction(payload: UserInteractionPayload): Promise<boolean> {
  // Backend route is POST /api/recommendations/interaction
  // (RecommendationController.TrackUserInteraction). Its
  // UserInteractionRequest reads only { boatId, interactionType }, so we
  // remap boatListingId -> boatId and drop the unread `properties` bag.
  const response = await apiService.post<unknown>('/api/recommendations/interaction', {
    boatId: payload.boatListingId,
    interactionType: payload.interactionType
  });
  return response.success;
}
