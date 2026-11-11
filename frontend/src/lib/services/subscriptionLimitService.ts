/**
 * Pure usage-limit helpers for subscriptionStore.
 *
 * Extracted from subscriptionStore.svelte.ts (Phase F2) so the
 * limit-arithmetic and status-mapping logic can be unit-tested in
 * isolation without spinning up a runes singleton.
 *
 * Stateless and dependency-free — never import from `../stores/*`.
 */
import type { UsageStatistics } from '../types/subscription';

// Only consumable, per-user quotas belong here. Scrapers and API access are
// binary plan capabilities (canCreateScrapers / canAccessAPI) gated via
// FeatureGate, not metered quotas — they are deliberately not LimitTypes.
export type LimitType = 'alerts' | 'favorites' | 'savedSearches';

/**
 * Resolve `(used, max)` for a given limit type from the canonical
 * UsageStatistics DTO. `max === -1` means "unlimited" by convention.
 * Returns null when the statistics blob is absent.
 */
export function resolveUsage(
	usage: UsageStatistics | null,
	limitType: LimitType
): { used: number; max: number } | null {
	if (!usage) return null;

	switch (limitType) {
		case 'favorites':
			return { used: usage.favoritesUsed, max: usage.maxFavorites };
		case 'savedSearches':
			return { used: usage.savedSearchesUsed, max: usage.maxSavedSearches };
		case 'alerts':
			return { used: usage.alertsUsed, max: usage.maxAlerts };
		default:
			return null;
	}
}

/**
 * True when the user has hit (or exceeded) the limit for the given
 * type. Admin override is handled by the caller — this helper deals
 * only in numbers. `-1` is treated as unlimited and never reaches
 * the limit.
 */
export function hasReachedLimit(
	usage: UsageStatistics | null,
	limitType: LimitType
): boolean {
	const r = resolveUsage(usage, limitType);
	if (!r) return false;
	if (r.max === -1) return false;
	return r.used >= r.max;
}

/**
 * Percentage (0..100) of a quota consumed. Returns 0 for unlimited
 * quotas and 100 for zero-cap quotas (defensive — should not occur in
 * production data but the math has to be defined).
 */
export function getUsagePercentage(
	usage: UsageStatistics | null,
	limitType: LimitType
): number {
	const r = resolveUsage(usage, limitType);
	if (!r) return 0;
	if (r.max === -1) return 0; // Unlimited
	if (r.max === 0) return 100;
	return Math.min(100, Math.round((r.used / r.max) * 100));
}

/**
 * Human-readable plan name for an upgrade prompt. Keeps the inline
 * lookup table out of the store body.
 */
export const PLAN_DISPLAY_NAMES: Record<string, string> = {
	basic: 'Basic',
	pro: 'Pro',
	enterprise: 'Enterprise',
};

/**
 * Raw shape of `/api/subscription/status`.
 */
export interface SubscriptionStatusRaw {
	plan?: string;
	status?: string;
	renewsOn?: string;
	features?: string[];
}

export interface NormalizedSubscriptionStatus {
	plan: string;
	status: string;
	renewsOn?: string;
	features: string[];
}

/**
 * Normalize the status payload with safe defaults. Used by
 * `subscriptionStore.refreshSubscription` to update
 * `authStore.user.subscription`.
 */
export function normalizeSubscriptionStatus(
	raw: SubscriptionStatusRaw
): NormalizedSubscriptionStatus {
	return {
		plan: raw.plan || 'free',
		status: raw.status || 'active',
		renewsOn: raw.renewsOn,
		features: raw.features || [],
	};
}

/**
 * Days between now and the current period end. Negative deltas clamp
 * to zero and a missing end date returns zero so the caller can
 * always render a non-negative integer.
 */
export function daysUntilDate(dateString: string | null | undefined): number {
	if (!dateString) return 0;
	const endDate = new Date(dateString);
	const now = new Date();
	const diffTime = endDate.getTime() - now.getTime();
	return Math.max(0, Math.ceil(diffTime / (1000 * 60 * 60 * 24)));
}
