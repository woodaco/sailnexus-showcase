/**
 * Base API Service - Core HTTP functionality and authentication
 * Split from monolithic apiService.ts for better maintainability
 */

import { notifications } from '../../stores/toastStore.svelte';
import { config } from '../../config';
import { LocalStorageKeys } from '../../constants/localStorage';

export const API_BASE_URL = config.apiUrl;

// Core response interfaces
export interface ApiResponse<T> {
  success: boolean;
  data?: T;
  error?: string;
  statusCode?: number;
}

// Utility function to handle nested C# ApiResponse<T> structure
export function extractResponseData<T>(response: ApiResponse<unknown>): T | null {
  if (!response.success || !response.data) {
    return null;
  }

  // Direct response data (the ApiResponse wrapper is already unwrapped
  // in the request() method below)
  return response.data as T;
}

export type { PagedResult } from '../../types/common';

/**
 * Base API Service class with core HTTP functionality
 */
export class BaseApiService {
  private authToken: string | null = null;

  constructor() {
    if (typeof window !== 'undefined') {
      this.authToken = localStorage.getItem(LocalStorageKeys.AuthToken);
    }
  }

  /**
   * Get the fetch function - must be called at request time, not stored
   * to avoid SSR/hydration issues
   */
  private getFetch(): typeof fetch {
    if (typeof window === 'undefined') {
      throw new Error('fetch is not available during server-side rendering');
    }
    return window.fetch.bind(window);
  }

  public setAuthToken(token: string | null) {
    this.authToken = token;
    if (token) {
      localStorage.setItem(LocalStorageKeys.AuthToken, token);
    } else {
      localStorage.removeItem(LocalStorageKeys.AuthToken);
    }
  }

  public getAuthToken(): string | null {
    // Always check localStorage for the latest token as a fallback
    return this.authToken || (typeof window !== 'undefined' ? localStorage.getItem(LocalStorageKeys.AuthToken) : null);
  }

  public clearAuthToken() {
    this.setAuthToken(null);
  }

  /**
   * Clear all authentication data from localStorage and memory.
   * This ensures a clean logout state without partial auth data remaining.
   */
  public clearAllAuthData() {
    this.authToken = null;
    if (typeof window !== 'undefined') {
      localStorage.removeItem(LocalStorageKeys.AuthToken);
      localStorage.removeItem(LocalStorageKeys.RefreshToken);
      localStorage.removeItem(LocalStorageKeys.UserData);
    }
  }

  public getAuthHeaders(): Record<string, string> {
    // Always check localStorage for the latest token as a fallback
    const token = this.authToken || (typeof window !== 'undefined' ? localStorage.getItem(LocalStorageKeys.AuthToken) : null);
    if (token) {
      return {
        Authorization: `Bearer ${token}`,
      };
    }
    return {};
  }

  /**
   * Attempt to refresh the auth token.
   * Delegates to apiService which has proper deduplication to prevent
   * multiple concurrent refresh requests from racing.
   */
  private async attemptTokenRefresh(): Promise<boolean> {
    if (typeof window === 'undefined') return false;

    // Delegate to the main apiService which has proper deduplication
    try {
      const { apiService } = await import('../apiService');
      return await apiService.attemptTokenRefresh();
    } catch {
      return false;
    }
  }

  public async request<T>(
    endpoint: string,
    options: RequestInit & { silent?: boolean } = {}
  ): Promise<ApiResponse<T>> {
    const { silent, ...fetchOptions } = options;
    // Ensure we're in browser context
    if (typeof window === 'undefined') {
      return {
        success: false,
        error: 'API calls not available during server-side rendering'
      };
    }

    const authHeaders = this.getAuthHeaders();

    // Don't set Content-Type for FormData - browser will set it with boundary
    const isFormData = fetchOptions.body instanceof FormData;
    const defaultHeaders: Record<string, string> = isFormData ? {} : { 'Content-Type': 'application/json' };

    const combinedHeaders: Record<string, string> = {
      ...defaultHeaders,
      ...authHeaders,
      ...(fetchOptions.headers as Record<string, string> || {}),
    };

    try {
      const url = `${API_BASE_URL}${endpoint}`;

      const response = await this.getFetch()(url, {
        ...fetchOptions,
        headers: combinedHeaders,
      });

      if (!response.ok) {
        const errorData = await response.json().catch(() => ({ message: response.statusText }));
        const errorMessage = errorData.message || `HTTP ${response.status}: ${response.statusText}`;

        if (response.status === 401) {
          // Try to refresh token if this is the first 401 and not a refresh attempt
          if (!endpoint.includes('/auth/refresh-token')) {
            const refreshSuccess = await this.attemptTokenRefresh();

            if (refreshSuccess) {
              // Retry the original request with the new token
              const retryHeaders = { ...combinedHeaders };
              const newToken = this.getAuthToken();
              if (newToken) {
                retryHeaders['Authorization'] = `Bearer ${newToken}`;
              }

              const retryResponse = await this.getFetch()(`${API_BASE_URL}${endpoint}`, {
                ...fetchOptions,
                headers: retryHeaders,
              });

              if (retryResponse.ok) {
                const retryData = await retryResponse.json();
                return {
                  success: true,
                  data: retryData as T,
                  statusCode: retryResponse.status,
                };
              }
              // If retry also fails, fall through to return error (don't force logout —
              // let the authStore's refresh retry logic handle session expiry properly)
            }
          } else if (typeof window !== 'undefined') {
            // The refresh-token endpoint itself returned 401 — the session
            // is irrecoverable, so kick the user to login with an explanation.
            if (!silent) {
              notifications.add({
                type: 'error',
                title: 'Session Expired',
                message: 'Your session has expired. Please log in again.',
                duration: 5000
              });
            }
            // Preserve the current location so the user lands back where
            // they were after re-authenticating (T-0466). Only attach the
            // redirect for in-app paths — never marketing/auth pages — so
            // session-expired from /login itself doesn't loop.
            const pathname = window.location?.pathname ?? '';
            const search = window.location?.search ?? '';
            const here = pathname + search;
            const preserve =
              !!pathname &&
              (pathname.startsWith('/app') ||
                pathname.startsWith('/admin') ||
                pathname.startsWith('/checkout'));
            const redirectQs = preserve ? `&redirect=${encodeURIComponent(here)}` : '';
            window.location.href = `/login?session=expired${redirectQs}`;
          }
        } else if (response.status === 429) {
          // Rate limited — parse retry info from response body
          const retryAfter = errorData.retryAfterSeconds || parseInt(response.headers.get('Retry-After') || '60');
          const minutes = Math.ceil(retryAfter / 60);
          const rateLimitMessage = `Too many requests. Please wait ${minutes} minute${minutes !== 1 ? 's' : ''} and try again.`;
          if (!silent) {
            notifications.add({
              type: 'warning',
              title: 'Rate Limited',
              message: rateLimitMessage,
              duration: Math.min(retryAfter * 1000, 30000)
            });
          }
          return {
            success: false,
            error: rateLimitMessage,
            statusCode: 429,
          };
        } else if (response.status === 403) {
          // Check if this is a subscription limit error
          if (errorData.error === 'subscription_limit_reached' && errorData.data) {
            // Dynamically import to avoid circular dependency
            const { subscriptionStore } = await import('../../stores/subscriptionStore.svelte');
            subscriptionStore.handleLimitError({
              success: false,
              error: 'subscription_limit_reached',
              data: errorData.data
            });
            // Don't show generic notification for subscription errors
          } else if (!silent) {
            notifications.add({
              type: 'error',
              title: 'Permission Denied',
              message: 'You do not have permission to perform this action.',
              duration: 5000
            });
          }
        } else {
          // Only show notification if not in silent mode
          if (!silent) {
            notifications.add({
              type: 'error',
              title: 'API Error',
              message: errorMessage,
              duration: 5000
            });
          }
        }

        return {
          success: false,
          error: errorMessage,
          statusCode: response.status,
        };
      }

      const data = await response.json();

      // Handle backend's ApiResponse<T> wrapper structure
      if (response.ok && data && typeof data === 'object') {
        const hasSuccess = 'success' in data;
        const hasData = 'data' in data;

        if (hasSuccess && hasData) {
          const isSuccess = data.success;
          const responseData = data.data;
          const errorMessage = data.error?.message || data.message;

          return {
            success: isSuccess,
            data: responseData as T,
            error: isSuccess ? undefined : (errorMessage || response.statusText),
            statusCode: response.status,
          };
        }
      }

      // Fallback for direct responses or non-ApiResponse structures
      return {
        success: response.ok,
        data: data as T,
        error: response.ok ? undefined : data.error || response.statusText,
        statusCode: response.status,
      };
    } catch (error) {
      return {
        success: false,
        error: error instanceof Error ? error.message : 'Unknown error occurred',
        statusCode: 0,
      };
    }
  }

  public async get<T>(endpoint: string, options?: RequestInit & { silent?: boolean }): Promise<ApiResponse<T>> {
    return this.request<T>(endpoint, { method: 'GET', ...options });
  }

  public async post<T>(endpoint: string, data?: unknown, options?: RequestInit & { silent?: boolean }): Promise<ApiResponse<T>> {
    return this.request<T>(endpoint, {
      method: 'POST',
      body: data ? JSON.stringify(data) : undefined,
      ...options,
    });
  }

  public async put<T>(endpoint: string, data?: unknown, options?: RequestInit): Promise<ApiResponse<T>> {
    return this.request<T>(endpoint, {
      method: 'PUT',
      body: data ? JSON.stringify(data) : undefined,
      ...options,
    });
  }

  public async patch<T>(endpoint: string, data?: unknown, options?: RequestInit): Promise<ApiResponse<T>> {
    return this.request<T>(endpoint, {
      method: 'PATCH',
      body: data ? JSON.stringify(data) : undefined,
      ...options,
    });
  }

  public async delete<T>(endpoint: string, options?: RequestInit): Promise<ApiResponse<T>> {
    return this.request<T>(endpoint, { method: 'DELETE', ...options });
  }
}

// Export singleton instance
export const baseApiService = new BaseApiService();
