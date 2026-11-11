/**
 * Autonomy admin page — talks directly to the locally-bound autonomy
 * service (default `http://127.0.0.1:9191`) for healthz probe and cost
 * stats. Not routed through the SailNexus backend.
 */

export const AUTONOMY_URL = 'http://127.0.0.1:9191';

export type RawAutonomyCosts = Record<string, unknown>;

/**
 * No-cors liveness probe. Resolves true if any HTTP response is
 * received, false on network/DNS failure or timeout.
 */
export async function probeAutonomyHealth(timeoutMs = 2500): Promise<boolean> {
  try {
    await fetch(`${AUTONOMY_URL}/healthz`, {
      mode: 'no-cors',
      signal: AbortSignal.timeout(timeoutMs)
    });
    return true;
  } catch {
    return false;
  }
}

/**
 * Fetches `/api/costs` from the autonomy service. Returns the raw JSON
 * payload so callers can do their own snake_case/camelCase tolerance.
 * Throws on non-OK or fetch failure (caller surfaces via UI).
 */
export async function fetchAutonomyCosts(timeoutMs = 3000): Promise<RawAutonomyCosts> {
  const resp = await fetch(`${AUTONOMY_URL}/api/costs`, {
    signal: AbortSignal.timeout(timeoutMs),
    headers: { Accept: 'application/json' }
  });
  if (!resp.ok) {
    throw new Error(`HTTP ${resp.status}`);
  }
  return (await resp.json()) as RawAutonomyCosts;
}
