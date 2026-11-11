import type { User } from '$lib/stores/authStore.svelte';
import type { LoginWithMfaResponse, MfaUserDto } from '$lib/types/mfa';

vi.mock('$lib/services/authService', () => ({
  authService: {
    validateMfa: vi.fn(),
    validateRecoveryCode: vi.fn(),
  },
}));

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    finalizeLogin: vi.fn(),
  },
}));

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
}));

const SESSION_KEYS = {
  Required: 'mfa_required',
  Token: 'mfa_token',
  PendingEmail: 'mfa_pending_email',
} as const;

function makeFinalizedUser(overrides: Record<string, unknown> = {}): User {
  return {
    id: 'u-1',
    email: 'mfa@example.com',
    firstName: 'Mfa',
    lastName: 'User',
    roles: ['User'],
    preferences: {
      notifications: {
        priceAlerts: false,
        newListings: false,
        marketUpdates: false,
        weeklyDigest: false,
        emailFrequency: 'daily',
      },
      preferences: {
        currency: 'USD',
        lengthUnit: 'ft',
        theme: 'auto',
        defaultSearchRadius: 100,
        resultsPerPage: 20,
        showPriceHistory: true,
        autoSaveSearches: false,
      },
      privacy: {
        showProfile: true,
        shareSearchHistory: false,
        allowAnalytics: true,
        marketingEmails: false,
      },
    },
    subscription: { plan: 'free', status: 'active', features: [] },
    stats: {
      totalSearches: 0,
      favoriteBoats: 0,
      priceAlerts: 0,
      timeOnPlatform: 0,
      lastActive: '2026-01-01T00:00:00Z',
    },
    ...overrides,
  } as User;
}

function makeTokenResponse(overrides: Record<string, unknown> = {}): LoginWithMfaResponse {
  return {
    token: 'jwt-token',
    refreshToken: 'refresh-token',
    user: makeFinalizedUser() as unknown as MfaUserDto,
    ...overrides,
  } as LoginWithMfaResponse;
}

describe('mfaStore', () => {
  let mfaStore: typeof import('../mfaStore.svelte')['mfaStore'];
  let authService: typeof import('$lib/services/authService')['authService'];
  let authStore: typeof import('$lib/stores/authStore.svelte')['authStore'];
  let notifications: typeof import('$lib/stores/toastStore.svelte')['notifications'];

  beforeEach(async () => {
    sessionStorage.clear();
    const mod = await import('../mfaStore.svelte');
    const authSvcMod = await import('$lib/services/authService');
    const authStoreMod = await import('$lib/stores/authStore.svelte');
    const notifMod = await import('$lib/stores/toastStore.svelte');
    mfaStore = mod.mfaStore;
    authService = authSvcMod.authService;
    authStore = authStoreMod.authStore;
    notifications = notifMod.notifications;
    mfaStore.clearChallenge();
  });

  describe('setChallenge', () => {
    it('writes challenge state into memory and sessionStorage', () => {
      mfaStore.setChallenge('tok-1', 'a@b.com');
      expect(mfaStore.requiresMfa).toBe(true);
      expect(mfaStore.mfaToken).toBe('tok-1');
      expect(mfaStore.mfaPendingEmail).toBe('a@b.com');
      expect(sessionStorage.getItem(SESSION_KEYS.Required)).toBe('true');
      expect(sessionStorage.getItem(SESSION_KEYS.Token)).toBe('tok-1');
      expect(sessionStorage.getItem(SESSION_KEYS.PendingEmail)).toBe('a@b.com');
    });
  });

  describe('clearChallenge', () => {
    it('clears in-memory state and sessionStorage', () => {
      mfaStore.setChallenge('tok-2', 'x@y.com');
      mfaStore.clearChallenge();
      expect(mfaStore.requiresMfa).toBe(false);
      expect(mfaStore.mfaToken).toBeNull();
      expect(mfaStore.mfaPendingEmail).toBeNull();
      expect(sessionStorage.getItem(SESSION_KEYS.Required)).toBeNull();
      expect(sessionStorage.getItem(SESSION_KEYS.Token)).toBeNull();
      expect(sessionStorage.getItem(SESSION_KEYS.PendingEmail)).toBeNull();
    });
  });

  describe('validateMfa', () => {
    it('returns error when no MFA session is active', async () => {
      const result = await mfaStore.validateMfa('123456');
      expect(result).toEqual({ success: false, error: 'No MFA session active' });
      expect(authService.validateMfa).not.toHaveBeenCalled();
    });

    it('finalizes login on success and clears the challenge', async () => {
      mfaStore.setChallenge('tok-success', 'ok@example.com');
      const tokenResp = makeTokenResponse();
      const userData = makeFinalizedUser();
      vi.mocked(authService.validateMfa).mockResolvedValue({ success: true, data: tokenResp });
      vi.mocked(authStore.finalizeLogin).mockResolvedValue(userData);

      const result = await mfaStore.validateMfa('654321', true);

      expect(authService.validateMfa).toHaveBeenCalledWith('654321', 'tok-success', true);
      expect(authStore.finalizeLogin).toHaveBeenCalledWith(tokenResp);
      expect(result).toEqual({ success: true, user: userData });
      expect(mfaStore.requiresMfa).toBe(false);
      expect(mfaStore.mfaToken).toBeNull();
      expect(notifications.add).toHaveBeenCalledWith(expect.objectContaining({ type: 'success' }));
    });

    it('surfaces remainingAttempts from a failed validation response', async () => {
      mfaStore.setChallenge('tok-fail', 'fail@example.com');
      vi.mocked(authService.validateMfa).mockResolvedValue({
        success: false,
        error: 'Invalid code',
        data: { remainingAttempts: 2 } as unknown as LoginWithMfaResponse,
      });

      const result = await mfaStore.validateMfa('000000');

      expect(result).toEqual({
        success: false,
        error: 'Invalid code',
        remainingAttempts: 2,
      });
      // Failure path leaves the challenge intact for the user to retry
      expect(mfaStore.requiresMfa).toBe(true);
      expect(mfaStore.mfaToken).toBe('tok-fail');
    });

    it('omits remainingAttempts when the response does not provide it', async () => {
      mfaStore.setChallenge('tok-noremain', 'nr@example.com');
      vi.mocked(authService.validateMfa).mockResolvedValue({ success: false, error: 'Bad' });

      const result = await mfaStore.validateMfa('111111');

      expect(result).toEqual({ success: false, error: 'Bad', remainingAttempts: undefined });
    });

    it('returns failure when the response succeeds but data is missing', async () => {
      mfaStore.setChallenge('tok-empty', 'e@example.com');
      vi.mocked(authService.validateMfa).mockResolvedValue({ success: true, data: undefined });

      const result = await mfaStore.validateMfa('222222');

      expect(result.success).toBe(false);
      expect(authStore.finalizeLogin).not.toHaveBeenCalled();
    });

    it('reports an error notification when authService throws', async () => {
      mfaStore.setChallenge('tok-throw', 't@example.com');
      vi.mocked(authService.validateMfa).mockRejectedValue(new Error('network down'));

      const result = await mfaStore.validateMfa('333333');

      expect(result).toEqual({ success: false, error: 'network down' });
      expect(notifications.add).toHaveBeenCalledWith(expect.objectContaining({ type: 'error' }));
      // Loading flag is reset even on throw
      expect(mfaStore.isLoading).toBe(false);
    });

    it('toggles isLoading around the request', async () => {
      mfaStore.setChallenge('tok-load', 'l@example.com');
      let inflightLoading = false;
      vi.mocked(authService.validateMfa).mockImplementation(async () => {
        inflightLoading = mfaStore.isLoading;
        return { success: false, error: 'noop' };
      });

      await mfaStore.validateMfa('444444');
      expect(inflightLoading).toBe(true);
      expect(mfaStore.isLoading).toBe(false);
    });
  });

  describe('validateRecoveryCode', () => {
    it('returns error when no MFA session is active', async () => {
      const result = await mfaStore.validateRecoveryCode('AAAAA-BBBBB');
      expect(result).toEqual({ success: false, error: 'No MFA session active' });
      expect(authService.validateRecoveryCode).not.toHaveBeenCalled();
    });

    it('finalizes login on success and shows the warning toast', async () => {
      mfaStore.setChallenge('tok-rec', 'rec@example.com');
      const tokenResp = makeTokenResponse();
      const userData = makeFinalizedUser({ id: 'u-rec' });
      vi.mocked(authService.validateRecoveryCode).mockResolvedValue({ success: true, data: tokenResp });
      vi.mocked(authStore.finalizeLogin).mockResolvedValue(userData);

      const result = await mfaStore.validateRecoveryCode('CODE-XYZ', false);

      expect(authService.validateRecoveryCode).toHaveBeenCalledWith('CODE-XYZ', 'tok-rec', false);
      expect(authStore.finalizeLogin).toHaveBeenCalledWith(tokenResp);
      expect(result).toEqual({ success: true, user: userData });
      expect(mfaStore.requiresMfa).toBe(false);
      // Both the success notification and the recovery-code-used warning fire
      const calls = vi.mocked(notifications.add).mock.calls.map((c) => c[0].type);
      expect(calls).toEqual(expect.arrayContaining(['success', 'warning']));
    });

    it('reports failure when authService rejects', async () => {
      mfaStore.setChallenge('tok-rec-fail', 'rf@example.com');
      vi.mocked(authService.validateRecoveryCode).mockResolvedValue({
        success: false,
        error: 'Invalid recovery code',
      });

      const result = await mfaStore.validateRecoveryCode('BAD-CODE');

      expect(result.success).toBe(false);
      expect(notifications.add).toHaveBeenCalledWith(expect.objectContaining({ type: 'error' }));
      // Challenge stays so user can retry with a different code
      expect(mfaStore.requiresMfa).toBe(true);
    });
  });

  describe('cancelMfa', () => {
    it('clears state and resets loading', () => {
      mfaStore.setChallenge('tok-cancel', 'c@example.com');
      mfaStore.cancelMfa();
      expect(mfaStore.requiresMfa).toBe(false);
      expect(mfaStore.mfaToken).toBeNull();
      expect(mfaStore.isLoading).toBe(false);
    });
  });

  describe('restoreMfaState', () => {
    it('returns true and rehydrates from sessionStorage', () => {
      sessionStorage.setItem(SESSION_KEYS.Required, 'true');
      sessionStorage.setItem(SESSION_KEYS.Token, 'persisted-tok');
      sessionStorage.setItem(SESSION_KEYS.PendingEmail, 'persisted@example.com');

      const restored = mfaStore.restoreMfaState();

      expect(restored).toBe(true);
      expect(mfaStore.requiresMfa).toBe(true);
      expect(mfaStore.mfaToken).toBe('persisted-tok');
      expect(mfaStore.mfaPendingEmail).toBe('persisted@example.com');
    });

    it('returns true without touching state when already in memory', () => {
      mfaStore.setChallenge('inmem', 'inmem@example.com');
      sessionStorage.setItem(SESSION_KEYS.Token, 'do-not-overwrite');

      const restored = mfaStore.restoreMfaState();

      expect(restored).toBe(true);
      expect(mfaStore.mfaToken).toBe('inmem');
    });

    it('returns false when no challenge data is available', () => {
      const restored = mfaStore.restoreMfaState();
      expect(restored).toBe(false);
      expect(mfaStore.requiresMfa).toBe(false);
    });
  });

  describe('hydrateFromSession', () => {
    it('writes session-stored challenge into memory when memory is empty', () => {
      sessionStorage.setItem(SESSION_KEYS.Required, 'true');
      sessionStorage.setItem(SESSION_KEYS.Token, 'session-tok');
      sessionStorage.setItem(SESSION_KEYS.PendingEmail, 'session@example.com');

      mfaStore.hydrateFromSession();

      expect(mfaStore.requiresMfa).toBe(true);
      expect(mfaStore.mfaToken).toBe('session-tok');
      expect(mfaStore.mfaPendingEmail).toBe('session@example.com');
    });

    it('is a no-op when memory already has a challenge', () => {
      mfaStore.setChallenge('keep-me', 'keep@example.com');
      sessionStorage.setItem(SESSION_KEYS.Token, 'should-not-overwrite');

      mfaStore.hydrateFromSession();

      expect(mfaStore.mfaToken).toBe('keep-me');
    });

    it('is a no-op when sessionStorage has no challenge data', () => {
      mfaStore.hydrateFromSession();
      expect(mfaStore.requiresMfa).toBe(false);
      expect(mfaStore.mfaToken).toBeNull();
    });
  });
});
