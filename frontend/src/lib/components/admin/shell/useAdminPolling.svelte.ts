import { onMount } from 'svelte';
import { onPoll, type PollGroup } from '$lib/utils/pollingManager';

export interface AdminPollingHandle {
	/** Force an immediate refresh outside of the regular interval. */
	refresh: () => Promise<void>;
}

/**
 * Drop-in replacement for the ad-hoc `setInterval` polling that several
 * admin pages copy-paste. Wraps `onPoll` with two improvements:
 *   1. Auto-pauses while `document.visibilityState !== 'visible'` so the
 *      stack isn't hammered while the tab is in the background.
 *   2. Runs an immediate first invocation on mount, then on the cadence.
 *
 * Call inside a Svelte component (uses `onMount`).
 */
export function useAdminPolling(
	priority: PollGroup,
	fn: () => void | Promise<void>
): AdminPollingHandle {
	let unsubscribe: (() => void) | null = null;
	let visHandler: (() => void) | null = null;
	let stopped = false;

	const safeInvoke = async () => {
		if (stopped) return;
		if (typeof document !== 'undefined' && document.visibilityState !== 'visible') return;
		try {
			await fn();
		} catch (err) {
			// Polling errors should never crash the page; surface via the caller's
			// own state. Logged once for diagnosability.
			if (typeof console !== 'undefined') {
				console.warn('[useAdminPolling] tick failed', err);
			}
		}
	};

	onMount(() => {
		// First invocation immediately so the UI populates without waiting one
		// interval.
		void safeInvoke();

		unsubscribe = onPoll(priority, safeInvoke);

		if (typeof document !== 'undefined') {
			visHandler = () => {
				if (document.visibilityState === 'visible') void safeInvoke();
			};
			document.addEventListener('visibilitychange', visHandler);
		}

		return () => {
			stopped = true;
			unsubscribe?.();
			if (visHandler) document.removeEventListener('visibilitychange', visHandler);
		};
	});

	return {
		refresh: safeInvoke
	};
}
