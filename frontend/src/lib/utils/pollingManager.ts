/**
 * Shared Polling Manager
 *
 * Consolidates polling intervals across admin components into configurable
 * refresh groups. Uses a single setInterval per group and automatically pauses
 * when the browser tab is not visible to reduce unnecessary API calls.
 *
 * Groups:
 *   - 'fast'    : 10 seconds  (real-time system metrics, scheduling status)
 *   - 'medium'  : 30 seconds  (dashboard stats, scraper health, activity)
 *   - 'slow'    : 2 minutes   (listings, log panels)
 *   - 'glacial' : 5 minutes   (database status, infrequent data)
 */

import { logger } from './logger';

const log = logger.scoped('pollingManager');

export type PollGroup = 'fast' | 'medium' | 'slow' | 'glacial';

type PollCallback = () => void | Promise<void>;

interface GroupState {
	intervalMs: number;
	intervalId: ReturnType<typeof setInterval> | null;
	callbacks: Set<PollCallback>;
}

const GROUP_INTERVALS: Record<PollGroup, number> = {
	fast: 10_000,
	medium: 30_000,
	slow: 2 * 60_000,
	glacial: 5 * 60_000
};

const groups: Record<PollGroup, GroupState> = {
	fast: { intervalMs: GROUP_INTERVALS.fast, intervalId: null, callbacks: new Set() },
	medium: { intervalMs: GROUP_INTERVALS.medium, intervalId: null, callbacks: new Set() },
	slow: { intervalMs: GROUP_INTERVALS.slow, intervalId: null, callbacks: new Set() },
	glacial: { intervalMs: GROUP_INTERVALS.glacial, intervalId: null, callbacks: new Set() }
};

let visibilityListenerAttached = false;
let tabVisible = true;

/**
 * Attach the visibility change listener once on first use.
 * When the tab becomes hidden, all group intervals are cleared.
 * When it becomes visible again, intervals are restarted and all
 * callbacks fire immediately so the UI shows fresh data.
 */
function ensureVisibilityListener(): void {
	if (visibilityListenerAttached) return;
	if (typeof document === 'undefined') return; // SSR guard

	document.addEventListener('visibilitychange', () => {
		if (document.visibilityState === 'hidden') {
			tabVisible = false;
			for (const group of Object.values(groups)) {
				stopGroupInterval(group);
			}
		} else {
			tabVisible = true;
			for (const group of Object.values(groups)) {
				if (group.callbacks.size > 0) {
					// Fire all callbacks immediately on tab re-focus
					tickGroup(group);
					startGroupInterval(group);
				}
			}
		}
	});

	visibilityListenerAttached = true;
}

function tickGroup(group: GroupState): void {
	for (const cb of group.callbacks) {
		try {
			cb();
		} catch (err) {
			// Swallow errors from individual callbacks so one failure
			// doesn't prevent others from running — but log so a
			// persistently-failing poll callback isn't invisible.
			log.warn('poll callback threw, continuing', { error: err });
		}
	}
}

function startGroupInterval(group: GroupState): void {
	if (group.intervalId !== null) return; // already running
	group.intervalId = setInterval(() => tickGroup(group), group.intervalMs);
}

function stopGroupInterval(group: GroupState): void {
	if (group.intervalId !== null) {
		clearInterval(group.intervalId);
		group.intervalId = null;
	}
}

/**
 * Register a callback to be called on every tick of the given poll group.
 *
 * Returns an unsubscribe function that removes the callback and stops the
 * group interval if no more callbacks remain.
 *
 * Usage:
 * ```ts
 * import { onPoll } from '$lib/utils/pollingManager';
 * import { onMount } from 'svelte';
 *
 * onMount(() => {
 *     const unsubscribe = onPoll('medium', loadData);
 *     return unsubscribe;
 * });
 * ```
 */
export function onPoll(group: PollGroup, callback: PollCallback): () => void {
	ensureVisibilityListener();

	const state = groups[group];
	state.callbacks.add(callback);

	// Start the interval if this is the first subscriber and tab is visible
	if (state.callbacks.size === 1 && tabVisible) {
		startGroupInterval(state);
	}

	return () => {
		state.callbacks.delete(callback);
		if (state.callbacks.size === 0) {
			stopGroupInterval(state);
		}
	};
}

/**
 * Alias for the unsubscribe function returned by onPoll. Provided for
 * symmetry if callers prefer an explicit offPoll call.
 *
 * Usage:
 * ```ts
 * const unsub = onPoll('medium', loadData);
 * // later:
 * offPoll(unsub);
 * ```
 */
export function offPoll(unsubscribe: () => void): void {
	unsubscribe();
}
