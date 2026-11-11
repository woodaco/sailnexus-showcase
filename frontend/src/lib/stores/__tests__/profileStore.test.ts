// Tests for profileStore — profile updates, password flows, and export.

import { describe, it, expect, beforeEach, vi } from 'vitest';

vi.mock('$lib/services/authService', () => ({
  authService: {
    updateUserProfile: vi.fn(),
    changeUserPassword: vi.fn(),
    requestPasswordReset: vi.fn(),
    resetPassword: vi.fn(),
    exportUserData: vi.fn()
  }
}));

vi.mock('../authStore.svelte', () => ({
  authStore: {
    token: 'test-token',
    user: {
      id: 'user-1',
      email: 'sailor@example.com',
      firstName: 'Old',
      lastName: 'Name'
    },
    setUser: vi.fn(),
    applySessionTokens: vi.fn()
  }
}));

vi.mock('../toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: {
    success: vi.fn(),
    error: vi.fn(),
    warning: vi.fn(),
    info: vi.fn(),
    boat: vi.fn(),
    clear: vi.fn(),
    add: vi.fn()
  },
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
  boat: vi.fn(),
  clear: vi.fn()
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    info: vi.fn(),
    warn: vi.fn(),
    error: vi.fn(),
    debug: vi.fn(),
    scoped: vi.fn(() => ({
      info: vi.fn(),
      warn: vi.fn(),
      error: vi.fn(),
      debug: vi.fn()
    }))
  }
}));

import { authService } from '$lib/services/authService';
import { authStore } from '../authStore.svelte';
import { notifications } from '../toastStore.svelte';
import { profileStore } from '../profileStore.svelte';

const mockedAuthService = vi.mocked(authService);
const mockedAuthStore = vi.mocked(authStore);
const mockedNotifications = vi.mocked(notifications);

describe('profileStore', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    // Reset auth context to authenticated state for each test.
    mockedAuthStore.token = 'test-token';
    mockedAuthStore.user = {
      id: 'user-1',
      email: 'sailor@example.com',
      firstName: 'Old',
      lastName: 'Name'
    } as never;
  });

  describe('initial state', () => {
    it('starts with isLoading=false', () => {
      expect(profileStore.isLoading).toBe(false);
    });
  });

  describe('updateProfile', () => {
    it('merges submitted updates into authStore.user on success', async () => {
      mockedAuthService.updateUserProfile.mockResolvedValueOnce({
        success: true,
        data: { message: 'ok' }
      });

      const result = await profileStore.updateProfile({
        firstName: 'New',
        lastName: 'Sailor'
      });

      expect(result.success).toBe(true);
      expect(mockedAuthStore.setUser).toHaveBeenCalledTimes(1);
      const merged = mockedAuthStore.setUser.mock.calls[0][0];
      expect(merged.firstName).toBe('New');
      expect(merged.lastName).toBe('Sailor');
      expect(merged.email).toBe('sailor@example.com');
      expect(profileStore.isLoading).toBe(false);
    });

    it('returns failure and surfaces error notification on API failure', async () => {
      mockedAuthService.updateUserProfile.mockResolvedValueOnce({
        success: false,
        error: 'validation failed'
      });

      const result = await profileStore.updateProfile({ firstName: 'Bad' });

      expect(result.success).toBe(false);
      expect(result.error).toBe('validation failed');
      expect(mockedAuthStore.setUser).not.toHaveBeenCalled();
      expect(mockedNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error' })
      );
      expect(profileStore.isLoading).toBe(false);
    });

    it('throws when user is not authenticated', async () => {
      mockedAuthStore.token = null as never;
      mockedAuthStore.user = null as never;

      await expect(profileStore.updateProfile({ firstName: 'X' })).rejects.toThrow(
        'Not authenticated'
      );
    });
  });

  describe('changePassword', () => {
    it('returns success and adds confirmation notification on API success', async () => {
      mockedAuthService.changeUserPassword.mockResolvedValueOnce({
        success: true
      });

      const result = await profileStore.changePassword('old', 'new');

      expect(result.success).toBe(true);
      expect(mockedAuthService.changeUserPassword).toHaveBeenCalledWith({
        currentPassword: 'old',
        newPassword: 'new',
        confirmPassword: 'new'
      });
      expect(mockedNotifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success' })
      );
    });

    it('hands the returned session pair to authStore.applySessionTokens (S19)', async () => {
      const tokens = { token: 'new-access', refreshToken: 'new-refresh' };
      mockedAuthService.changeUserPassword.mockResolvedValueOnce({ success: true, data: tokens });

      const result = await profileStore.changePassword('old', 'new');

      expect(result.success).toBe(true);
      expect(authStore.applySessionTokens).toHaveBeenCalledWith(tokens);
    });

    it('returns failure on API failure', async () => {
      mockedAuthService.changeUserPassword.mockResolvedValueOnce({
        success: false,
        error: 'current password wrong'
      });

      const result = await profileStore.changePassword('old', 'new');

      expect(result.success).toBe(false);
      expect(result.error).toBe('current password wrong');
      expect(profileStore.isLoading).toBe(false);
    });
  });

  describe('requestPasswordReset', () => {
    it('returns success on API success', async () => {
      mockedAuthService.requestPasswordReset.mockResolvedValueOnce({
        success: true,
        data: { message: 'sent' }
      });

      const result = await profileStore.requestPasswordReset('user@example.com');

      expect(result.success).toBe(true);
      expect(mockedAuthService.requestPasswordReset).toHaveBeenCalledWith(
        'user@example.com'
      );
    });
  });

  describe('exportUserData', () => {
    it('returns the Response from authService when authenticated', async () => {
      const fakeResponse = new Response('blob', { status: 200 });
      mockedAuthService.exportUserData.mockResolvedValueOnce(fakeResponse);

      const result = await profileStore.exportUserData();

      expect(result).toBe(fakeResponse);
      expect(mockedAuthService.exportUserData).toHaveBeenCalledTimes(1);
    });

    it('throws when not authenticated', async () => {
      mockedAuthStore.token = null as never;

      await expect(profileStore.exportUserData()).rejects.toThrow('Not authenticated');
    });
  });
});
