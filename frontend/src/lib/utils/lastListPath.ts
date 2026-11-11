/**
 * Tracks the last list-style page (boat listings, deals, favorites, etc.)
 * the user visited so detail pages can return to it reliably even when
 * the user arrived via deep link, share URL, or notification.
 *
 * Storage is per-tab via sessionStorage so concurrent browsing sessions
 * don't bleed return paths into each other.
 */

const STORAGE_KEY = 'lastListPath';

function hasSessionStorage(): boolean {
	if (typeof window === 'undefined') return false;
	try {
		return typeof window.sessionStorage !== 'undefined';
	} catch {
		return false;
	}
}

/**
 * Record a list page path so subsequent detail pages can return here.
 * Should be called from list pages (boat-listings, deals, favorites)
 * on mount.
 */
export function recordListPath(path: string): void {
	if (!hasSessionStorage()) return;
	if (!path || typeof path !== 'string') return;
	try {
		window.sessionStorage.setItem(STORAGE_KEY, path);
	} catch {
		// Quota or privacy-mode failure — the fallback path covers us.
	}
}

/**
 * Resolve the last recorded list path, or `fallback` if none was recorded
 * (deep link, fresh tab, or storage unavailable).
 */
export function getLastListPath(fallback: string): string {
	if (!hasSessionStorage()) return fallback;
	try {
		const value = window.sessionStorage.getItem(STORAGE_KEY);
		return value && value.length > 0 ? value : fallback;
	} catch {
		return fallback;
	}
}
