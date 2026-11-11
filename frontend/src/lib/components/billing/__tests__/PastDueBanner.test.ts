/**
 * S08 (FIND-101): a failed renewal is visible and recoverable.
 *
 * The app-shell banner warns inside the grace window (the plan is kept until the
 * deadline), says what is paused once the window has ended, and always links to the
 * card update on the billing page. Nothing renders when no payment is owed.
 */
import { describe, it, expect, afterEach } from 'vitest';
import { render, screen, cleanup } from '@testing-library/svelte';
import PastDueBanner from '../PastDueBanner.svelte';
import { isInPastDueGrace, type PastDueNotice } from '$lib/types/subscription';

const GRACE_ENDS = '2026-10-06T12:00:00.0000000Z';
const pastDue: PastDueNotice = { planId: 'pro', status: 'past_due', graceEndsAt: GRACE_ENDS };
const oneSecondBefore = new Date(Date.parse(GRACE_ENDS) - 1000);
const oneSecondAfter = new Date(Date.parse(GRACE_ENDS) + 1000);

describe('PastDueBanner', () => {
  afterEach(() => cleanup());

  it('renders nothing when no payment is owed', () => {
    render(PastDueBanner, { props: { notice: null } });

    expect(screen.queryByTestId('past-due-banner')).toBeNull();
  });

  it('inside the grace window warns that the plan is kept until the deadline', () => {
    render(PastDueBanner, { props: { notice: pastDue, now: oneSecondBefore } });

    const banner = screen.getByRole('alert');
    expect(banner.getAttribute('data-state')).toBe('grace');
    const message = screen.getByTestId('past-due-message').textContent ?? '';
    expect(message).toContain('Your last payment failed.');
    expect(message).toContain('to keep Pro');
    expect(message).toMatch(/by October \d, 2026/);
  });

  it('past the grace window says the plan is paused and how to restore it', () => {
    render(PastDueBanner, { props: { notice: pastDue, now: oneSecondAfter } });

    expect(screen.getByRole('alert').getAttribute('data-state')).toBe('lapsed');
    const message = screen.getByTestId('past-due-message').textContent ?? '';
    expect(message).toContain('Your Pro features are paused');
    expect(message).toContain('Update your payment method to restore them.');
  });

  it('an unpaid subscription reads as paused even before the recorded deadline', () => {
    render(PastDueBanner, {
      props: { notice: { ...pastDue, status: 'unpaid' }, now: oneSecondBefore }
    });

    expect(screen.getByRole('alert').getAttribute('data-state')).toBe('lapsed');
  });

  it('links to the card update on the billing page', () => {
    render(PastDueBanner, { props: { notice: pastDue, now: oneSecondBefore } });

    const link = screen.getByTestId('past-due-update-card');
    expect(link.tagName).toBe('A');
    expect(link.getAttribute('href')).toBe('/app/billing#payment-method');
    expect(link.textContent?.trim()).toBe('Update payment method');
  });

  it('uses the catalog plan name when one is given', () => {
    render(PastDueBanner, {
      props: { notice: { ...pastDue, planId: 'enterprise' }, planName: 'Enterprise Fleet', now: oneSecondBefore }
    });

    expect(screen.getByTestId('past-due-message').textContent).toContain('to keep Enterprise Fleet');
  });
});

describe('isInPastDueGrace', () => {
  it('matches the backend rule at the boundary', () => {
    expect(isInPastDueGrace(pastDue, oneSecondBefore)).toBe(true);
    expect(isInPastDueGrace(pastDue, oneSecondAfter)).toBe(false);
    expect(isInPastDueGrace({ ...pastDue, graceEndsAt: null }, oneSecondBefore)).toBe(false);
    expect(isInPastDueGrace({ ...pastDue, status: 'unpaid' }, oneSecondBefore)).toBe(false);
    expect(isInPastDueGrace(null)).toBe(false);
  });
});
