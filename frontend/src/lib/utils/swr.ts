/**
 * Stale-While-Revalidate (SWR) helper for Svelte stores.
 *
 * `createSwr` returns a small container backed by a Svelte writable store that
 * exposes:
 *   - `data`           — last successful value (or `undefined` until first fetch)
 *   - `loading`        — true while a fetch is in flight
 *   - `error`          — last fetch error (or `null`)
 *   - `lastUpdatedAt`  — epoch ms of the last successful fetch (or `null`)
 *   - `refresh()`      — kick a (possibly cached) fetch; returns the in-flight promise
 *   - `invalidate()`   — clear cached data + error so the next `refresh` is "cold"
 *   - `subscribe()`    — Svelte store contract for `$swr.data` style usage
 *
 * Semantics (stale-while-revalidate):
 *   - First call to `refresh()` resolves once data is available.
 *   - Subsequent calls expose cached data immediately (still readable via `data`
 *     and the store snapshot) and start a background fetch. The fresh value
 *     replaces the cached one on success.
 *   - If a refresh is already in flight, concurrent `refresh()` calls dedupe
 *     onto that single in-flight promise.
 *   - Errors do not clobber the last good `data` — only `error` is updated, so
 *     UIs can keep rendering stale content while surfacing the error inline.
 *
 * This module is purely additive — adoption by individual stores is intentionally
 * left to follow-up tickets.
 */

import { writable, type Readable } from 'svelte/store';

export interface SwrSnapshot<T> {
	data: T | undefined;
	loading: boolean;
	error: unknown;
	lastUpdatedAt: number | null;
}

export interface SwrOptions<T> {
	/**
	 * Optional time-to-live in milliseconds. If set, `refresh()` calls made within
	 * `ttlMs` of the last successful fetch return cached data without hitting the
	 * fetcher (unless `force: true` is passed). Defaults to `0` (every call
	 * revalidates).
	 */
	ttlMs?: number;

	/**
	 * Initial data to seed the store with. When provided, `lastUpdatedAt` is set to
	 * the time the SWR instance was created so TTL gating behaves sensibly.
	 */
	initialData?: T;

	/**
	 * Optional error handler invoked whenever a fetch rejects. Useful for logging
	 * or telemetry; the error is still surfaced via the `error` property.
	 */
	onError?: (err: unknown) => void;
}

export interface SwrRefreshOptions {
	/** Bypass TTL gating and force a fresh fetch. */
	force?: boolean;
}

export interface Swr<T> extends Readable<SwrSnapshot<T>> {
	/** Last successful value, or `undefined` until the first fetch resolves. */
	readonly data: T | undefined;
	/** True while a fetch is currently in flight. */
	readonly loading: boolean;
	/** Last fetch error, or `null` if the most recent fetch succeeded (or none has run). */
	readonly error: unknown;
	/** Epoch ms of the last successful fetch, or `null` if no fetch has succeeded yet. */
	readonly lastUpdatedAt: number | null;
	/**
	 * Trigger a fetch. Returns the resolved value (or rejects with the fetch error).
	 * Multiple concurrent calls are deduped onto a single in-flight promise.
	 */
	refresh(options?: SwrRefreshOptions): Promise<T>;
	/** Clear cached `data`, `error`, and `lastUpdatedAt`. Does not cancel in-flight fetches. */
	invalidate(): void;
}

/**
 * Create a stale-while-revalidate container around an async fetcher.
 *
 * The returned object is a Svelte `Readable` store (so `$swr` works in components),
 * augmented with imperative `refresh()` / `invalidate()` methods and direct field
 * accessors for non-component callers.
 */
export function createSwr<T>(
	fetcher: () => Promise<T>,
	options: SwrOptions<T> = {}
): Swr<T> {
	const { ttlMs = 0, initialData, onError } = options;

	const initial: SwrSnapshot<T> = {
		data: initialData,
		loading: false,
		error: null,
		lastUpdatedAt: initialData !== undefined ? Date.now() : null,
	};

	let snapshot: SwrSnapshot<T> = initial;
	const store = writable<SwrSnapshot<T>>(initial);

	const commit = (next: Partial<SwrSnapshot<T>>): void => {
		snapshot = { ...snapshot, ...next };
		store.set(snapshot);
	};

	let inFlight: Promise<T> | null = null;

	const isFresh = (): boolean => {
		if (ttlMs <= 0 || snapshot.lastUpdatedAt === null) return false;
		return Date.now() - snapshot.lastUpdatedAt < ttlMs;
	};

	const refresh = (refreshOptions: SwrRefreshOptions = {}): Promise<T> => {
		const { force = false } = refreshOptions;

		if (inFlight) return inFlight;

		if (!force && isFresh() && snapshot.data !== undefined) {
			return Promise.resolve(snapshot.data);
		}

		commit({ loading: true });
		const promise = (async () => {
			try {
				const next = await fetcher();
				commit({
					data: next,
					error: null,
					lastUpdatedAt: Date.now(),
					loading: false,
				});
				return next;
			} catch (err) {
				commit({ error: err, loading: false });
				if (onError) {
					try {
						onError(err);
					} catch {
						// Swallow onError handler errors so they never mask the original.
					}
				}
				throw err;
			} finally {
				inFlight = null;
			}
		})();

		inFlight = promise;
		return promise;
	};

	const invalidate = (): void => {
		commit({ data: undefined, error: null, lastUpdatedAt: null });
	};

	return {
		subscribe: store.subscribe,
		get data() {
			return snapshot.data;
		},
		get loading() {
			return snapshot.loading;
		},
		get error() {
			return snapshot.error;
		},
		get lastUpdatedAt() {
			return snapshot.lastUpdatedAt;
		},
		refresh,
		invalidate,
	};
}
