/**
 * Svelte 5 runes-based store for user profile management.
 * Handles profile updates, password changes, password reset flows, and
 * data export. Profile state that lives on the authenticated User object
 * (firstName, lastName, avatar, preferences) is read from authStore;
 * mutations write through the API and update authStore.user in place.
 */

import { authService } from '../services/authService';
import { logger } from '../utils/logger';
import { LocalStorageKeys } from '../constants/localStorage';
import { notifications } from './toastStore.svelte';
import { authStore } from './authStore.svelte';
import type { User } from './authStore.svelte';

const log = logger.scoped('ProfileStore');

class ProfileStore {
  isLoading = $state(false);

  /**
   * Update the authenticated user's profile fields. Merges submitted
   * updates and any data returned by the API into authStore.user, then
   * persists to localStorage.
   */
  async updateProfile(updates: Partial<User>): Promise<{ success: boolean; error?: string }> {
    if (!authStore.token || !authStore.user) {
      throw new Error('Not authenticated');
    }

    this.isLoading = true;

    try {
      const response = await authService.updateUserProfile(updates);

      if (!response.success || !response.data) {
        throw new Error(response.error || 'Failed to update profile');
      }

      // Merge the submitted updates AND the API response into local state.
      // The API may return only { message: "..." } rather than the full updated user,
      // so we also apply the submitted updates to ensure fields like phone, location,
      // bio, etc. are reflected in the local user state immediately.
      const merged: User = { ...authStore.user, ...updates, ...(response.data as Partial<User>) };
      authStore.setUser(merged);

      localStorage.setItem(LocalStorageKeys.UserData, JSON.stringify(merged));

      notifications.add({
        type: 'success',
        title: 'Profile Updated',
        message: 'Your profile has been successfully updated',
        duration: 3000
      });

      return { success: true };
    } catch (error) {
      notifications.add({
        type: 'error',
        title: 'Update Failed',
        message: error instanceof Error ? error.message : 'Failed to update profile',
        duration: 5000
      });
      return { success: false, error: error instanceof Error ? error.message : 'Update failed' };
    } finally {
      this.isLoading = false;
    }
  }

  async changePassword(currentPassword: string, newPassword: string, confirmPassword?: string): Promise<{ success: boolean; error?: string }> {
    if (!authStore.token) {
      throw new Error('Not authenticated');
    }

    this.isLoading = true;

    try {
      const response = await authService.changeUserPassword({
        currentPassword,
        newPassword,
        confirmPassword: confirmPassword ?? newPassword
      });

      if (!response.success) {
        throw new Error(response.error || 'Failed to change password');
      }

      // S19 / FIND-078: the password change ended every session, this one included, and the
      // response carries this device's new session. Storing it keeps the actor signed in.
      if (response.data?.token) {
        authStore.applySessionTokens(response.data);
      }

      notifications.add({
        type: 'success',
        title: 'Password Changed',
        message: 'Your password has been successfully updated',
        duration: 3000
      });

      return { success: true };
    } catch (error) {
      notifications.add({
        type: 'error',
        title: 'Password Change Failed',
        message: error instanceof Error ? error.message : 'Failed to change password',
        duration: 5000
      });
      return { success: false, error: error instanceof Error ? error.message : 'Password change failed' };
    } finally {
      this.isLoading = false;
    }
  }

  async requestPasswordReset(email: string): Promise<{ success: boolean; error?: string }> {
    this.isLoading = true;

    try {
      const response = await authService.requestPasswordReset(email);

      if (!response.success) {
        throw new Error(response.error || 'Failed to send reset email');
      }

      notifications.add({
        type: 'success',
        title: 'Reset Email Sent',
        message: 'Please check your email for password reset instructions',
        duration: 5000
      });

      return { success: true };
    } catch (error) {
      // Anti-enumeration (T-0129 / T-0673): a client-visible failure for the
      // reset request is a differential signal about the account. Suppress the
      // error UI and log silently for diagnostics; the page shows the same
      // "check your email" outcome regardless of backend status.
      log.warn(`Password reset request failed: ${error instanceof Error ? error.message : String(error)}`);
      return { success: false, error: error instanceof Error ? error.message : 'Reset failed' };
    } finally {
      this.isLoading = false;
    }
  }

  async resetPassword(token: string, email: string, newPassword: string): Promise<{ success: boolean; error?: string }> {
    this.isLoading = true;

    try {
      const response = await authService.resetPassword(token, email, newPassword);

      if (!response.success) {
        throw new Error(response.error || 'Failed to reset password');
      }

      notifications.add({
        type: 'success',
        title: 'Password Reset',
        message: 'Your password has been successfully reset',
        duration: 3000
      });

      return { success: true };
    } catch (error) {
      notifications.add({
        type: 'error',
        title: 'Reset Failed',
        message: error instanceof Error ? error.message : 'Failed to reset password',
        duration: 5000
      });
      return { success: false, error: error instanceof Error ? error.message : 'Reset failed' };
    } finally {
      this.isLoading = false;
    }
  }

  /**
   * Trigger a download of the authenticated user's exported data.
   * The browser receives a binary stream from the API and saves it.
   */
  async exportUserData(): Promise<Response> {
    if (!authStore.token) {
      throw new Error('Not authenticated');
    }
    log.info('Exporting user data');
    return authService.exportUserData();
  }
}

export const profileStore = new ProfileStore();
