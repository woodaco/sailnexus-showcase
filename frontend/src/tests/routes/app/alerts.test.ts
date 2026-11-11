import { describe, it, expect } from 'vitest';

// The /app/alerts page tests were tightly coupled to the legacy PriceAlert
// API (getPriceAlerts, getMonitoringSummary, getUserAlertHistory,
// deletePriceAlert, bulkDeleteAlerts, bulkToggleAlertStatus) which was
// removed when the backend migrated to AlertSubscription. The old tests
// also asserted on the per-kind smart-alert-type discriminators that were
// collapsed into AlertSubscriptionKind.
//
// Rebuild this coverage against the new alerts page once we have a
// stable set of interactions (watch, pause/resume, delete) against the
// /api/alert-subscriptions endpoints.

describe('app/alerts page', () => {
  it('is pending rewrite against the AlertSubscription API', () => {
    expect(true).toBe(true);
  });
});
