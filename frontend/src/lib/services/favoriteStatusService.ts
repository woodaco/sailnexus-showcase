/**
 * Client for the favorite interest-status endpoint.
 *
 * Wraps PATCH /api/boatlistings/{id}/favorite/status so components can change
 * a boat's interest status (Watching / Pursuing / Passed / Dream) from any
 * surface — listing detail page, favorites page, voyage threads — and get
 * back the updated status atomically.
 */

import { apiService } from './apiService';
import { InterestStatus, type InterestStatusValue } from '$lib/types/journey';

export interface UpdateFavoriteStatusResponse {
  success: boolean;
  status: number;
  statusName: string;
  statusChangedAt: string;
}

export async function updateFavoriteStatus(
  boatListingId: number,
  status: InterestStatusValue
): Promise<UpdateFavoriteStatusResponse | null> {
  const res = await apiService.patch<UpdateFavoriteStatusResponse>(
    `/api/listings/${boatListingId}/favorite/status`,
    { status }
  );
  if (!res.success || !res.data) return null;
  return res.data;
}

/**
 * Visual metadata for each interest status — drives badge colors, icon
 * choice, and human labels everywhere statuses are rendered.
 */
export const INTEREST_STATUS_DISPLAY: Record<
  InterestStatusValue,
  {
    label: string;
    shortLabel: string;
    description: string;
    badgeClass: string;
    ringClass: string;
    icon: string;
  }
> = {
  [InterestStatus.Watching]: {
    label: 'Watching',
    shortLabel: 'Watching',
    description: 'Casually tracking this one.',
    badgeClass: 'bg-sky-500 text-white',
    ringClass: 'ring-sky-400/50',
    icon: 'Eye'
  },
  [InterestStatus.Pursuing]: {
    label: 'Pursuing',
    shortLabel: 'Pursuing',
    description: 'Actively tracking. Price changes alert immediately.',
    badgeClass: 'bg-rose-500 text-white',
    ringClass: 'ring-rose-400/60',
    icon: 'Target'
  },
  [InterestStatus.Passed]: {
    label: 'Passed',
    shortLabel: 'Passed',
    description: 'Ruled out. Archived but retrievable.',
    badgeClass: 'bg-neutral-500 text-white',
    ringClass: 'ring-neutral-400/40',
    icon: 'X'
  },
  [InterestStatus.Dream]: {
    label: 'Dream boat',
    shortLabel: 'Dream',
    description: 'Aspirational — hunt for this one even if out of budget.',
    badgeClass: 'bg-amber-500 text-white',
    ringClass: 'ring-amber-400/60',
    icon: 'Sparkles'
  }
};
