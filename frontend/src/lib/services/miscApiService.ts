/**
 * Misc HTTP wrappers that don't justify their own service file:
 *   - VAPID key fetch for browser push registration
 *   - Authenticated user data export (returns a Blob)
 *   - Managed-instance SSE log stream (returns a Response so the caller
 *     can read the streaming body)
 *   - Admin: reset stuck scheduled jobs
 */

import { config } from '$lib/config';
import { LocalStorageKeys } from '$lib/constants/localStorage';
import { authStore } from '$lib/stores/authStore.svelte';
import { apiService } from '$lib/services/apiService';

export interface VapidKeyResponse {
  publicKey?: string;
  data?: { publicKey?: string };
}

/**
 * Fetches the VAPID public key from the notifications endpoint. Returns
 * the parsed JSON. Throws on non-OK so the caller can fall back to an
 * empty key (push subscribe will fail gracefully).
 */
export async function getVapidPublicKey(): Promise<VapidKeyResponse> {
  const response = await fetch('/api/notifications/vapid-key');
  if (!response.ok) {
    throw new Error(`VAPID key fetch failed: ${response.status} ${response.statusText}`);
  }
  return (await response.json()) as VapidKeyResponse;
}

/**
 * Triggers an authenticated GDPR-style data export and returns the raw
 * Blob so the caller can save-as.
 */
export async function exportUserData(): Promise<Blob> {
  const token = authStore.token;
  const response = await fetch('/api/auth/export-data', {
    headers: token ? { Authorization: `Bearer ${token}` } : undefined
  });
  if (!response.ok) {
    throw new Error('Export failed');
  }
  return await response.blob();
}

/**
 * Opens a streaming SSE response for a managed LLM instance's logs.
 * Returns the raw `Response` — caller is responsible for reading the
 * body via `response.body.getReader()` and for owning the abort signal.
 */
export async function openManagedInstanceLogStream(
  instanceId: number,
  signal: AbortSignal
): Promise<Response> {
  const base = config.apiUrl ?? '';
  const token = typeof window !== 'undefined'
    ? localStorage.getItem(LocalStorageKeys.AuthToken)
    : null;
  return fetch(`${base}/api/llm/managed-instances/${instanceId}/logs`, {
    headers: token ? { Authorization: `Bearer ${token}` } : undefined,
    signal
  });
}

/**
 * Opens a streaming SSE response for any stack container's logs by name.
 * Backed by `SystemContainersController.Logs` which validates the name
 * against the sailnexus-only allowlist server-side.
 */
export async function openSystemContainerLogStream(
  containerName: string,
  signal: AbortSignal
): Promise<Response> {
  const base = config.apiUrl ?? '';
  const token = typeof window !== 'undefined'
    ? localStorage.getItem(LocalStorageKeys.AuthToken)
    : null;
  return fetch(
    `${base}/api/admin/system/containers/${encodeURIComponent(containerName)}/logs`,
    {
      headers: token ? { Authorization: `Bearer ${token}` } : undefined,
      signal
    }
  );
}

export interface ResetStuckJobsResponse {
  success: boolean;
  resetCount?: number;
  message?: string;
  error?: string;
}

/**
 * Admin: resets all stuck scheduled jobs. Uses cookie auth
 * (`credentials: 'include'`) since this endpoint is admin-cookie-gated.
 */
export async function resetStuckScheduledJobs(): Promise<ResetStuckJobsResponse> {
  const csrfHeaders = await apiService.getCsrfHeaders();
  const response = await fetch('/api/admin/schedule/jobs/reset-stuck', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...csrfHeaders },
    credentials: 'include'
  });
  return ((await response.json()) as { data?: ResetStuckJobsResponse })?.data as ResetStuckJobsResponse;
}
