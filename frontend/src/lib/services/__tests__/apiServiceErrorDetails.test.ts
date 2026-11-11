/**
 * S03 (FIND-083): a failed request carries the canonical envelope's typed error
 * (`error.code` + `error.details`) on `errorDetails`, so callers branch on a
 * machine-readable code — e.g. 409 SUBSCRIPTION_EXISTS routes to plan change —
 * instead of matching message text. Runs the REAL apiService over a stubbed fetch.
 */

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: { success: vi.fn(), error: vi.fn(), warning: vi.fn(), info: vi.fn(), boat: vi.fn(), clear: vi.fn(), add: vi.fn() },
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
  boat: vi.fn(),
  clear: vi.fn()
}));

vi.mock('$lib/config', () => ({
  config: {
    apiUrl: 'http://localhost:5000',
    imageServiceUrl: 'http://localhost:5000',
    isDev: true,
    isProd: false,
    mode: 'development',
  },
  API_BASE_URL: 'http://localhost:5000',
}));

vi.mock('$lib/stores/subscriptionStore.svelte', () => ({
  subscriptionStore: { handleLimitError: vi.fn() },
}));

import { apiService, errorDetailsFromBody } from '../apiService';
import { notifications } from '$lib/stores/toastStore.svelte';

function jsonResponse(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), {
    status,
    statusText: status === 409 ? 'Conflict' : 'Bad Request',
    headers: { 'Content-Type': 'application/json' },
  });
}

describe('errorDetailsFromBody', () => {
  it('reads code, message and details from the canonical error object', () => {
    expect(
      errorDetailsFromBody({
        success: false,
        message: 'You already have a pro subscription (active).',
        error: {
          code: 'SUBSCRIPTION_EXISTS',
          message: 'You already have a pro subscription (active).',
          details: { currentPlanId: 'pro', currentStatus: 'active', requestedPlanId: 'enterprise' },
        },
      })
    ).toEqual({
      code: 'SUBSCRIPTION_EXISTS',
      message: 'You already have a pro subscription (active).',
      details: { currentPlanId: 'pro', currentStatus: 'active', requestedPlanId: 'enterprise' },
    });
  });

  it('accepts the legacy top-level errorCode', () => {
    expect(errorDetailsFromBody({ errorCode: 'X', message: 'm' })).toEqual({ code: 'X', message: 'm', details: undefined });
  });

  it('is undefined when the body carries no code', () => {
    expect(errorDetailsFromBody({ message: 'plain' })).toBeUndefined();
    expect(errorDetailsFromBody({ error: 'string error' })).toBeUndefined();
    expect(errorDetailsFromBody(null)).toBeUndefined();
  });
});

describe('ApiService failed responses', () => {
  let fetchSpy: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchSpy = vi.fn();
    vi.stubGlobal('fetch', fetchSpy);
    Object.defineProperty(window, 'fetch', { value: fetchSpy, writable: true, configurable: true });
    (apiService as unknown as { csrfToken: string }).csrfToken = 'test-csrf-token';
    vi.mocked(notifications.add).mockClear();
  });

  it('returns the 409 SUBSCRIPTION_EXISTS code and details on errorDetails', async () => {
    fetchSpy.mockResolvedValue(jsonResponse(409, {
      success: false,
      message: 'You already have a pro subscription (active).',
      error: {
        code: 'SUBSCRIPTION_EXISTS',
        message: 'You already have a pro subscription (active).',
        details: { currentPlanId: 'pro', currentStatus: 'active', requestedPlanId: 'enterprise' },
      },
    }));

    const response = await apiService.post('/api/subscription/create-checkout-session', { planId: 'enterprise' }, { silent: true });

    expect(response.success).toBe(false);
    expect(response.statusCode).toBe(409);
    expect(response.error).toBe('You already have a pro subscription (active).');
    expect(response.errorDetails?.code).toBe('SUBSCRIPTION_EXISTS');
    expect(response.errorDetails?.details).toEqual({ currentPlanId: 'pro', currentStatus: 'active', requestedPlanId: 'enterprise' });
    expect(notifications.add).not.toHaveBeenCalled();
  });

  it('leaves errorDetails unset when the error body has no code', async () => {
    fetchSpy.mockResolvedValue(jsonResponse(400, { success: false, message: 'Invalid plan ID: x' }));

    const response = await apiService.post('/api/subscription/create-checkout-session', { planId: 'x' }, { silent: true });

    expect(response.success).toBe(false);
    expect(response.error).toBe('Invalid plan ID: x');
    expect('errorDetails' in response).toBe(false);
  });
});
