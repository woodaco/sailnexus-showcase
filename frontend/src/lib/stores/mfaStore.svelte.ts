/**
 * Svelte 5 runes-based store for Multi-Factor Authentication.
 *
 * Two concerns live here:
 *   1. **Login-time MFA challenge state** — populated when /api/auth/login
 *      returns `requiresMfa: true`. The MFA page reads `requiresMfa`,
 *      `mfaToken`, and `mfaPendingEmail` to render the challenge form,
 *      then calls `validateMfa` or `validateRecoveryCode` to finish login.
 *   2. **Authenticated MFA management** — setup QR / enable / disable /
 *      generate recovery codes for users that already have a session.
 *
 * State is mirrored into sessionStorage so the MFA page survives a hard
 * client-side navigation between /login and /mfa.
 */

import { authService } from '../services/authService';
import { notifications } from './toastStore.svelte';
import { authStore } from './authStore.svelte';
import type { User } from './authStore.svelte';

export interface MfaLoginResult {
  success: boolean;
  requiresMfa?: boolean;
  mfaToken?: string;
  email?: string;
  user?: User;
  error?: string;
  remainingAttempts?: number;
}

const SESSION_KEYS = {
  Required: 'mfa_required',
  Token: 'mfa_token',
  PendingEmail: 'mfa_pending_email'
} as const;

class MfaStore {
  // Login-challenge state
  requiresMfa = $state(false);
  mfaToken = $state<string | null>(null);
  mfaPendingEmail = $state<string | null>(null);
  isLoading = $state(false);

  /**
   * Persist a fresh MFA challenge into the store + sessionStorage.
   * Called by authStore.login when the backend returns requiresMfa.
   */
  setChallenge(mfaToken: string, email: string): void {
    this.requiresMfa = true;
    this.mfaToken = mfaToken;
    this.mfaPendingEmail = email;
    if (typeof window !== 'undefined') {
      sessionStorage.setItem(SESSION_KEYS.Required, 'true');
      sessionStorage.setItem(SESSION_KEYS.Token, mfaToken);
      sessionStorage.setItem(SESSION_KEYS.PendingEmail, email);
    }
  }

  /**
   * Clear MFA challenge state (memory + sessionStorage). Used after a
   * successful validation, an explicit cancel, or a logout.
   */
  clearChallenge(): void {
    this.requiresMfa = false;
    this.mfaToken = null;
    this.mfaPendingEmail = null;
    if (typeof window !== 'undefined') {
      sessionStorage.removeItem(SESSION_KEYS.Required);
      sessionStorage.removeItem(SESSION_KEYS.Token);
      sessionStorage.removeItem(SESSION_KEYS.PendingEmail);
    }
  }

  /**
   * Validate MFA code during login.
   * Call this after login returns requiresMfa: true.
   */
  async validateMfa(code: string, rememberDevice: boolean = false): Promise<MfaLoginResult> {
    if (!this.mfaToken) {
      return { success: false, error: 'No MFA session active' };
    }

    this.isLoading = true;

    try {
      const response = await authService.validateMfa(code, this.mfaToken, rememberDevice);

      if (!response.success) {
        const responseData = response.data as { remainingAttempts?: unknown } | null;
        const remaining = responseData?.remainingAttempts;
        const remainingAttempts = typeof remaining === 'number' ? remaining : undefined;
        return {
          success: false,
          error: response.error || 'MFA validation failed',
          remainingAttempts
        };
      }

      if (!response.data) {
        return { success: false, error: response.error || 'MFA validation failed' };
      }

      const tokenRefreshResponse = response.data as Parameters<typeof authStore.finalizeLogin>[0];
      const userData = await authStore.finalizeLogin(tokenRefreshResponse);

      this.clearChallenge();

      notifications.add({
        type: 'success',
        title: 'Welcome back!',
        message: `Logged in as ${userData.firstName || userData.email}`,
        duration: 3000
      });

      return { success: true, user: userData };
    } catch (error) {
      notifications.add({
        type: 'error',
        title: 'MFA Validation Failed',
        message: error instanceof Error ? error.message : 'Invalid code. Please try again.',
        duration: 5000
      });
      return { success: false, error: error instanceof Error ? error.message : 'MFA validation failed' };
    } finally {
      this.isLoading = false;
    }
  }

  /**
   * Validate recovery code during login (when authenticator is unavailable).
   */
  async validateRecoveryCode(code: string, rememberDevice: boolean = false): Promise<MfaLoginResult> {
    if (!this.mfaToken) {
      return { success: false, error: 'No MFA session active' };
    }

    this.isLoading = true;

    try {
      const response = await authService.validateRecoveryCode(code, this.mfaToken, rememberDevice);

      if (!response.success || !response.data) {
        throw new Error(response.error || 'Recovery code validation failed');
      }

      const tokenRefreshResponse = response.data as Parameters<typeof authStore.finalizeLogin>[0];
      const userData = await authStore.finalizeLogin(tokenRefreshResponse);

      this.clearChallenge();

      notifications.add({
        type: 'success',
        title: 'Welcome back!',
        message: `Logged in as ${userData.firstName || userData.email}`,
        duration: 3000
      });

      notifications.add({
        type: 'warning',
        title: 'Recovery Code Used',
        message: 'Consider generating new recovery codes in your security settings.',
        duration: 8000
      });

      return { success: true, user: userData };
    } catch (error) {
      notifications.add({
        type: 'error',
        title: 'Recovery Code Failed',
        message: error instanceof Error ? error.message : 'Invalid recovery code. Please try again.',
        duration: 5000
      });
      return { success: false, error: error instanceof Error ? error.message : 'Recovery code validation failed' };
    } finally {
      this.isLoading = false;
    }
  }

  /**
   * Cancel the in-flight MFA login challenge.
   */
  cancelMfa(): void {
    this.clearChallenge();
    this.isLoading = false;
  }

  /**
   * Restore MFA challenge state from sessionStorage if available.
   * Used by the MFA page to recover state lost during client-side
   * navigation or Svelte reactivity timing issues. Returns true if MFA
   * state was restored or already in memory, false otherwise.
   */
  restoreMfaState(): boolean {
    if (typeof window === 'undefined') return false;

    if (this.requiresMfa && this.mfaToken) return true;

    const required = sessionStorage.getItem(SESSION_KEYS.Required);
    const token = sessionStorage.getItem(SESSION_KEYS.Token);
    const email = sessionStorage.getItem(SESSION_KEYS.PendingEmail);

    if (required === 'true' && token) {
      this.requiresMfa = true;
      this.mfaToken = token;
      this.mfaPendingEmail = email;
      return true;
    }

    return false;
  }

  /**
   * Hydrate MFA challenge state from sessionStorage during checkAuth when
   * no stored auth token is found. Differs from restoreMfaState in that
   * it never returns a boolean — it only writes to in-memory state if
   * sessionStorage has values and in-memory does not.
   */
  hydrateFromSession(): void {
    if (typeof window === 'undefined') return;
    if (this.requiresMfa) return;

    const required = sessionStorage.getItem(SESSION_KEYS.Required);
    const token = sessionStorage.getItem(SESSION_KEYS.Token);
    const email = sessionStorage.getItem(SESSION_KEYS.PendingEmail);

    if (required === 'true' && token) {
      this.requiresMfa = true;
      this.mfaToken = token;
      this.mfaPendingEmail = email;
    }
  }
}

export const mfaStore = new MfaStore();
