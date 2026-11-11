/**
 * S07 (FIND-099) — polling GET /api/billing/verify-session/{sessionId} until the
 * checkout the user just paid for is recorded.
 *
 * Stripe redirects to the success page as soon as the payment clears; the
 * `checkout.session.completed` webhook that records the subscription usually
 * lands a moment later. Until then the server answers `state: "pending"`, and
 * the page waits with a bounded backoff instead of celebrating a plan the
 * server has not recorded (or failing with a 403, as it used to).
 *
 * Kept out of the page (and out of `$lib/types`) so the bound is testable on
 * its own with an injected clock.
 */
import type { ApiResponse } from '../services/apiService';

/** Mirrors the backend `CheckoutVerificationState` values. */
export type CheckoutVerificationState = 'confirmed' | 'pending' | 'duplicate';

/** Mirrors the backend `CheckoutVerificationDto`. */
export interface CheckoutVerification {
  sessionId: string;
  /**
   * `confirmed` — the subscription this checkout created is recorded;
   * `pending` — paid, not recorded yet (planId is the plan being activated);
   * `duplicate` — another subscription was already live, so this checkout's was
   * cancelled and credited (planId is the plan that was kept).
   */
  state: CheckoutVerificationState;
  planId: string;
  status: string;
  currentPeriodEnd?: string | null;
  stripeSubscriptionId?: string | null;
}

/**
 * Waits between successive verify calls: ~40 s in total, eight calls. Long
 * enough for a normally delayed webhook, short enough that a user is not
 * left watching a spinner — after it, the page says the payment was received
 * and the plan is activating.
 */
export const VERIFY_BACKOFF_MS: readonly number[] = [1000, 2000, 3000, 4000, 5000, 8000, 15000];

export type CheckoutPollOutcome =
  /** Recorded: show the plan as active (or whatever status the row carries). */
  | { kind: 'confirmed'; verification: CheckoutVerification }
  /** The checkout's subscription was cancelled as a duplicate of a live one. */
  | { kind: 'duplicate'; verification: CheckoutVerification }
  /** Paid, still not recorded when the bound ran out: "payment received, activating". */
  | { kind: 'activating'; verification: CheckoutVerification; attempts: number }
  /** The session could not be verified at all (unknown, not the user's, unpaid, server error). */
  | { kind: 'error'; message: string };

export interface PollOptions {
  /** Backoff schedule; defaults to {@link VERIFY_BACKOFF_MS}. */
  delays?: readonly number[];
  /** Injected for tests. */
  sleep?: (ms: number) => Promise<void>;
  /** Called with every pending answer, so the page can show the plan being activated. */
  onPending?: (verification: CheckoutVerification) => void;
  /** Stops polling (component unmounted); the outcome is then `activating`/`error` as of the last answer. */
  signal?: { aborted: boolean };
  /**
   * A pending answer already known for this session (the page's "Check again"
   * after the bound ran out). The payment is then known to have cleared, so a
   * failed call is transient from the very first attempt and the outcome is
   * `activating`, never `error`.
   */
  initialPending?: CheckoutVerification | null;
}

export const DEFAULT_VERIFY_ERROR =
  'We could not verify your subscription. Please contact support if you were charged.';

const defaultSleep = (ms: number) => new Promise<void>((resolve) => setTimeout(resolve, ms));

/**
 * Calls `verifyOnce` until the checkout is confirmed or resolved as a duplicate,
 * sleeping {@link VERIFY_BACKOFF_MS} between calls — at most `delays.length + 1` calls.
 *
 * A failure BEFORE any pending answer is the outcome (`error`): the session was
 * never shown to be the user's paid checkout. A failure AFTER one is treated as
 * transient (the payment is known to have cleared) and polling continues; if the
 * bound runs out the outcome is `activating`, never `error`. Passing
 * `options.initialPending` counts as having seen a pending answer already.
 */
export async function pollCheckoutVerification(
  verifyOnce: () => Promise<ApiResponse<CheckoutVerification>>,
  options: PollOptions = {}
): Promise<CheckoutPollOutcome> {
  const delays = options.delays ?? VERIFY_BACKOFF_MS;
  const sleep = options.sleep ?? defaultSleep;
  let lastPending: CheckoutVerification | null = options.initialPending ?? null;
  let attempts = 0;

  for (let i = 0; i <= delays.length; i++) {
    if (i > 0) {
      await sleep(delays[i - 1]);
    }
    if (options.signal?.aborted) break;

    attempts++;
    let response: ApiResponse<CheckoutVerification>;
    try {
      response = await verifyOnce();
    } catch (e) {
      if (lastPending) continue;
      return { kind: 'error', message: e instanceof Error ? e.message : DEFAULT_VERIFY_ERROR };
    }

    if (!response.success || !response.data) {
      if (lastPending) continue;
      return { kind: 'error', message: response.error || DEFAULT_VERIFY_ERROR };
    }

    const verification = response.data;
    if (verification.state === 'duplicate') return { kind: 'duplicate', verification };
    if (verification.state === 'pending') {
      lastPending = verification;
      options.onPending?.(verification);
      continue;
    }
    // 'confirmed' — and any older server that answers without a state is a recorded row.
    return { kind: 'confirmed', verification };
  }

  if (lastPending) return { kind: 'activating', verification: lastPending, attempts };
  return { kind: 'error', message: DEFAULT_VERIFY_ERROR };
}
