import { describe, it, expect, vi, afterEach } from 'vitest';
import {
	resolveUsage,
	hasReachedLimit,
	getUsagePercentage,
	normalizeSubscriptionStatus,
	daysUntilDate,
	PLAN_DISPLAY_NAMES,
	type LimitType
} from '../subscriptionLimitService';
import type { UsageStatistics } from '../../types/subscription';

function makeUsage(overrides: Partial<UsageStatistics> = {}): UsageStatistics {
	return {
		planName: 'free',
		favoritesUsed: 0,
		maxFavorites: 10,
		alertsUsed: 0,
		maxAlerts: 5,
		savedSearchesUsed: 0,
		maxSavedSearches: 3,
		canUseAI: false,
		canUseSMS: false,
		canExportCSV: false,
		canExportExcelPdf: false,
		canCreateScrapers: false,
		canAccessAPI: false,
		...overrides
	} as UsageStatistics;
}

describe('subscriptionLimitService', () => {
	describe('resolveUsage', () => {
		it('returns null when usage is null', () => {
			expect(resolveUsage(null, 'favorites')).toBeNull();
		});

		it.each<[LimitType, Partial<UsageStatistics>, { used: number; max: number }]>([
			['favorites', { favoritesUsed: 4, maxFavorites: 10 }, { used: 4, max: 10 }],
			['savedSearches', { savedSearchesUsed: 2, maxSavedSearches: 3 }, { used: 2, max: 3 }],
			['alerts', { alertsUsed: 1, maxAlerts: 5 }, { used: 1, max: 5 }]
		])('maps %s correctly', (type, override, expected) => {
			expect(resolveUsage(makeUsage(override), type)).toEqual(expected);
		});

		it('returns null for unknown limit type', () => {
			expect(resolveUsage(makeUsage(), 'mystery' as LimitType)).toBeNull();
		});
	});

	describe('hasReachedLimit', () => {
		it('returns false when usage is null', () => {
			expect(hasReachedLimit(null, 'favorites')).toBe(false);
		});

		it('returns false when max === -1 (unlimited) regardless of used', () => {
			const u = makeUsage({ favoritesUsed: 99999, maxFavorites: -1 });
			expect(hasReachedLimit(u, 'favorites')).toBe(false);
		});

		it('returns false strictly under max', () => {
			const u = makeUsage({ favoritesUsed: 9, maxFavorites: 10 });
			expect(hasReachedLimit(u, 'favorites')).toBe(false);
		});

		it('returns true at exactly max (>= boundary)', () => {
			const u = makeUsage({ favoritesUsed: 10, maxFavorites: 10 });
			expect(hasReachedLimit(u, 'favorites')).toBe(true);
		});

		it('returns true above max', () => {
			const u = makeUsage({ favoritesUsed: 11, maxFavorites: 10 });
			expect(hasReachedLimit(u, 'favorites')).toBe(true);
		});
	});

	describe('getUsagePercentage', () => {
		it('returns 0 when usage is null', () => {
			expect(getUsagePercentage(null, 'favorites')).toBe(0);
		});

		it('returns 0 for unlimited (max === -1) even when used > 0', () => {
			const u = makeUsage({ favoritesUsed: 50, maxFavorites: -1 });
			expect(getUsagePercentage(u, 'favorites')).toBe(0);
		});

		it('returns 100 when max === 0 (defensive defined math)', () => {
			const u = makeUsage({ favoritesUsed: 0, maxFavorites: 0 });
			expect(getUsagePercentage(u, 'favorites')).toBe(100);
		});

		it('rounds to nearest percent', () => {
			const u = makeUsage({ favoritesUsed: 1, maxFavorites: 3 });
			expect(getUsagePercentage(u, 'favorites')).toBe(33);
		});

		it('caps at 100 even when over', () => {
			const u = makeUsage({ favoritesUsed: 50, maxFavorites: 10 });
			expect(getUsagePercentage(u, 'favorites')).toBe(100);
		});

		it('boundary 80% renders as 80', () => {
			const u = makeUsage({ favoritesUsed: 8, maxFavorites: 10 });
			expect(getUsagePercentage(u, 'favorites')).toBe(80);
		});
	});

	describe('normalizeSubscriptionStatus', () => {
		it('fills missing plan with "free"', () => {
			expect(normalizeSubscriptionStatus({}).plan).toBe('free');
		});

		it('fills missing status with "active"', () => {
			expect(normalizeSubscriptionStatus({}).status).toBe('active');
		});

		it('preserves provided fields', () => {
			const raw = { plan: 'pro', status: 'trialing', renewsOn: '2026-12-31', features: ['x'] };
			expect(normalizeSubscriptionStatus(raw)).toEqual(raw);
		});

		it('defaults features to empty array when absent', () => {
			expect(normalizeSubscriptionStatus({ plan: 'pro' }).features).toEqual([]);
		});
	});

	describe('daysUntilDate', () => {
		afterEach(() => {
			vi.useRealTimers();
		});

		it('returns 0 for null or undefined', () => {
			expect(daysUntilDate(null)).toBe(0);
			expect(daysUntilDate(undefined)).toBe(0);
		});

		it('returns 0 for empty string', () => {
			expect(daysUntilDate('')).toBe(0);
		});

		it('clamps negative deltas to 0 (past date)', () => {
			vi.useFakeTimers();
			vi.setSystemTime(new Date('2026-05-10T12:00:00Z'));
			expect(daysUntilDate('2026-01-01T00:00:00Z')).toBe(0);
		});

		it('returns ceil of day difference for future dates', () => {
			vi.useFakeTimers();
			vi.setSystemTime(new Date('2026-05-10T00:00:00Z'));
			// 10 days exactly
			expect(daysUntilDate('2026-05-20T00:00:00Z')).toBe(10);
			// 9.5 days → ceil = 10
			expect(daysUntilDate('2026-05-19T12:00:00Z')).toBe(10);
		});
	});

	describe('PLAN_DISPLAY_NAMES', () => {
		it('contains the three priced tiers', () => {
			expect(PLAN_DISPLAY_NAMES.basic).toBe('Basic');
			expect(PLAN_DISPLAY_NAMES.pro).toBe('Pro');
			expect(PLAN_DISPLAY_NAMES.enterprise).toBe('Enterprise');
		});

		it('returns undefined for unknown plans (caller must handle)', () => {
			expect(PLAN_DISPLAY_NAMES.bogus).toBeUndefined();
		});
	});
});
