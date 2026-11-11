import { describe, it, expect, vi } from 'vitest';
import {
  pollCheckoutVerification,
  VERIFY_BACKOFF_MS,
  DEFAULT_VERIFY_ERROR,
  type CheckoutVerification
} from '../checkoutVerification';
import type { ApiResponse } from '../../services/apiService';

function answer(state: CheckoutVerification['state'], planId = 'pro'): ApiResponse<CheckoutVerification> {
  return {
    success: true,
    data: { sessionId: 'cs_1', state, planId, status: state === 'pending' ? 'pending' : 'active' }
  };
}

function recordingSleep() {
  const waits: number[] = [];
  return { waits, sleep: vi.fn(async (ms: number) => { waits.push(ms); }) };
}

describe('pollCheckoutVerification (S07, FIND-099)', () => {
  it('the default bound is short: at most ~40 s of waiting over 8 calls', () => {
    const total = VERIFY_BACKOFF_MS.reduce((a, b) => a + b, 0);
    expect(total).toBeLessThanOrEqual(40_000);
    expect(VERIFY_BACKOFF_MS.length + 1).toBe(8);
    // Backoff never shrinks.
    VERIFY_BACKOFF_MS.forEach((ms, i) => {
      if (i > 0) expect(ms).toBeGreaterThanOrEqual(VERIFY_BACKOFF_MS[i - 1]);
    });
  });

  it('confirmed on the first call: one call, no waiting', async () => {
    const verify = vi.fn().mockResolvedValue(answer('confirmed'));
    const { waits, sleep } = recordingSleep();

    const outcome = await pollCheckoutVerification(verify, { sleep });

    expect(outcome.kind).toBe('confirmed');
    expect(verify).toHaveBeenCalledTimes(1);
    expect(waits).toEqual([]);
  });

  it('pending then confirmed: waits the backoff steps in order', async () => {
    const verify = vi.fn()
      .mockResolvedValueOnce(answer('pending'))
      .mockResolvedValueOnce(answer('pending'))
      .mockResolvedValue(answer('confirmed', 'enterprise'));
    const { waits, sleep } = recordingSleep();
    const onPending = vi.fn();

    const outcome = await pollCheckoutVerification(verify, { sleep, onPending });

    expect(outcome).toMatchObject({ kind: 'confirmed', verification: { planId: 'enterprise' } });
    expect(waits).toEqual(VERIFY_BACKOFF_MS.slice(0, 2));
    expect(onPending).toHaveBeenCalledTimes(2);
  });

  it('pending forever: stops after delays.length + 1 calls with "activating", never error', async () => {
    const verify = vi.fn().mockResolvedValue(answer('pending', 'pro'));
    const { waits, sleep } = recordingSleep();

    const outcome = await pollCheckoutVerification(verify, { sleep, delays: [10, 20, 30] });

    expect(outcome).toMatchObject({ kind: 'activating', attempts: 4, verification: { planId: 'pro' } });
    expect(verify).toHaveBeenCalledTimes(4);
    expect(waits).toEqual([10, 20, 30]);
  });

  it('duplicate ends the poll with the kept plan', async () => {
    const verify = vi.fn().mockResolvedValueOnce(answer('pending')).mockResolvedValue(answer('duplicate', 'basic'));

    const outcome = await pollCheckoutVerification(verify, { sleep: async () => {} });

    expect(outcome).toMatchObject({ kind: 'duplicate', verification: { planId: 'basic' } });
  });

  it('a failure before any pending answer is the outcome (unknown / foreign / unpaid session)', async () => {
    const verify = vi.fn().mockResolvedValue({ success: false, error: 'Checkout session not found' });

    const outcome = await pollCheckoutVerification(verify, { sleep: async () => {} });

    expect(outcome).toEqual({ kind: 'error', message: 'Checkout session not found' });
    expect(verify).toHaveBeenCalledTimes(1);
  });

  it('a thrown first call is an error with its message; without one, the default', async () => {
    expect(await pollCheckoutVerification(vi.fn().mockRejectedValue(new Error('offline')), { sleep: async () => {} }))
      .toEqual({ kind: 'error', message: 'offline' });
    expect(await pollCheckoutVerification(vi.fn().mockResolvedValue({ success: true }), { sleep: async () => {} }))
      .toEqual({ kind: 'error', message: DEFAULT_VERIFY_ERROR });
  });

  it('failures after a pending answer are transient: polling continues to the bound', async () => {
    const verify = vi.fn()
      .mockResolvedValueOnce(answer('pending'))
      .mockRejectedValue(new Error('502'));

    const outcome = await pollCheckoutVerification(verify, { sleep: async () => {}, delays: [1, 1] });

    expect(outcome.kind).toBe('activating');
    expect(verify).toHaveBeenCalledTimes(3);
  });

  it('initialPending (a "Check again" after the bound): a failed first call is transient, never error', async () => {
    const known = answer('pending', 'enterprise').data!;
    const verify = vi.fn()
      .mockRejectedValueOnce(new Error('offline'))
      .mockResolvedValue({ success: false, error: 'Service unavailable' });

    const outcome = await pollCheckoutVerification(verify, {
      sleep: async () => {},
      delays: [1, 1],
      initialPending: known
    });

    expect(outcome).toEqual({ kind: 'activating', verification: known, attempts: 3 });
    expect(verify).toHaveBeenCalledTimes(3);
  });

  it('initialPending still ends as confirmed when the webhook has landed', async () => {
    const verify = vi.fn()
      .mockResolvedValueOnce({ success: false, error: 'Service unavailable' })
      .mockResolvedValue(answer('confirmed'));

    const outcome = await pollCheckoutVerification(verify, {
      sleep: async () => {},
      delays: [1, 1],
      initialPending: answer('pending').data!
    });

    expect(outcome.kind).toBe('confirmed');
    expect(verify).toHaveBeenCalledTimes(2);
  });

  it('an aborted signal stops polling', async () => {
    const signal = { aborted: false };
    const verify = vi.fn().mockImplementation(async () => {
      signal.aborted = true;
      return answer('pending');
    });

    const outcome = await pollCheckoutVerification(verify, { sleep: async () => {}, signal });

    expect(verify).toHaveBeenCalledTimes(1);
    expect(outcome.kind).toBe('activating');
  });

  it('an answer without a state (older server) is a recorded row', async () => {
    const verify = vi.fn().mockResolvedValue({
      success: true,
      data: { sessionId: 'cs_1', planId: 'pro', status: 'active' }
    });

    expect((await pollCheckoutVerification(verify, { sleep: async () => {} })).kind).toBe('confirmed');
  });
});
