import { get } from 'svelte/store';
import { createSwr, type SwrSnapshot } from '../swr';

// Helper: create a fetcher that resolves with sequential values on each call
function sequentialFetcher<T>(values: T[]): () => Promise<T> {
  let i = 0;
  return () => Promise.resolve(values[i++]);
}

// Helper: create a fetcher backed by an externally-resolvable promise so tests
// can interleave concurrent refreshes deterministically.
function deferredFetcher<T>() {
  type Deferred = { promise: Promise<T>; resolve: (v: T) => void; reject: (err: unknown) => void };
  const deferreds: Deferred[] = [];
  const fetcher = (): Promise<T> => {
    let resolve!: (v: T) => void;
    let reject!: (err: unknown) => void;
    const promise = new Promise<T>((res, rej) => {
      resolve = res;
      reject = rej;
    });
    deferreds.push({ promise, resolve, reject });
    return promise;
  };
  return { fetcher, deferreds };
}

describe('createSwr', () => {
  describe('initial state', () => {
    it('starts undefined / not loading / no error / no timestamp', () => {
      const swr = createSwr(() => Promise.resolve('x'));
      expect(swr.data).toBeUndefined();
      expect(swr.loading).toBe(false);
      expect(swr.error).toBeNull();
      expect(swr.lastUpdatedAt).toBeNull();
    });

    it('seeds with initialData and sets lastUpdatedAt to "now"', () => {
      const before = Date.now();
      const swr = createSwr(() => Promise.resolve('x'), { initialData: 'seeded' });
      const after = Date.now();
      expect(swr.data).toBe('seeded');
      expect(swr.lastUpdatedAt).not.toBeNull();
      expect(swr.lastUpdatedAt!).toBeGreaterThanOrEqual(before);
      expect(swr.lastUpdatedAt!).toBeLessThanOrEqual(after);
    });
  });

  describe('refresh — single fetch', () => {
    it('resolves with the fetched value and updates data + lastUpdatedAt', async () => {
      const swr = createSwr(() => Promise.resolve(42));
      const before = Date.now();
      const result = await swr.refresh();
      expect(result).toBe(42);
      expect(swr.data).toBe(42);
      expect(swr.error).toBeNull();
      expect(swr.lastUpdatedAt!).toBeGreaterThanOrEqual(before);
      expect(swr.loading).toBe(false);
    });

    it('flips loading=true while in flight and back to false on success', async () => {
      const { fetcher, deferreds } = deferredFetcher<string>();
      const swr = createSwr(fetcher);
      const promise = swr.refresh();
      expect(swr.loading).toBe(true);
      deferreds[0].resolve('ok');
      await promise;
      expect(swr.loading).toBe(false);
    });
  });

  describe('subscribe — Svelte store contract', () => {
    it('emits the initial snapshot synchronously', () => {
      const swr = createSwr(() => Promise.resolve('x'));
      const snap = get(swr);
      expect(snap).toEqual<SwrSnapshot<string>>({
        data: undefined,
        loading: false,
        error: null,
        lastUpdatedAt: null,
      });
    });

    it('pushes updates to subscribers as state transitions', async () => {
      const { fetcher, deferreds } = deferredFetcher<string>();
      const swr = createSwr(fetcher);
      const seen: SwrSnapshot<string>[] = [];
      const unsub = swr.subscribe((s) => seen.push({ ...s }));

      const p = swr.refresh();
      // After the synchronous loading=true commit
      expect(seen.at(-1)?.loading).toBe(true);

      deferreds[0].resolve('done');
      await p;

      expect(seen.at(-1)).toMatchObject({ data: 'done', loading: false, error: null });
      unsub();
    });
  });

  describe('refresh — concurrent dedupe', () => {
    it('deduplicates concurrent calls to a single in-flight promise', async () => {
      const fetcher = vi.fn(() => Promise.resolve('once'));
      const swr = createSwr(fetcher);
      const [a, b, c] = await Promise.all([swr.refresh(), swr.refresh(), swr.refresh()]);
      expect(a).toBe('once');
      expect(b).toBe('once');
      expect(c).toBe('once');
      expect(fetcher).toHaveBeenCalledTimes(1);
    });

    it('starts a fresh fetch on the next call after the previous one settles', async () => {
      const fetcher = vi.fn(sequentialFetcher(['v1', 'v2']));
      const swr = createSwr(fetcher);
      await swr.refresh();
      await swr.refresh();
      expect(fetcher).toHaveBeenCalledTimes(2);
      expect(swr.data).toBe('v2');
    });
  });

  describe('TTL gating', () => {
    beforeEach(() => {
      vi.useFakeTimers();
      vi.setSystemTime(new Date('2026-01-01T00:00:00Z'));
    });
    afterEach(() => {
      vi.useRealTimers();
    });

    it('returns cached data without calling the fetcher when within ttlMs', async () => {
      const fetcher = vi.fn(sequentialFetcher(['v1', 'v2']));
      const swr = createSwr(fetcher, { ttlMs: 60_000 });
      const first = await swr.refresh();
      expect(first).toBe('v1');

      vi.advanceTimersByTime(30_000);
      const second = await swr.refresh();
      expect(second).toBe('v1'); // cached
      expect(fetcher).toHaveBeenCalledTimes(1);
    });

    it('revalidates once ttlMs elapses', async () => {
      const fetcher = vi.fn(sequentialFetcher(['v1', 'v2']));
      const swr = createSwr(fetcher, { ttlMs: 60_000 });
      await swr.refresh();

      vi.advanceTimersByTime(60_001);
      const result = await swr.refresh();
      expect(result).toBe('v2');
      expect(fetcher).toHaveBeenCalledTimes(2);
    });

    it('force=true bypasses TTL gating', async () => {
      const fetcher = vi.fn(sequentialFetcher(['v1', 'v2']));
      const swr = createSwr(fetcher, { ttlMs: 60_000 });
      await swr.refresh();

      vi.advanceTimersByTime(1_000);
      const result = await swr.refresh({ force: true });
      expect(result).toBe('v2');
      expect(fetcher).toHaveBeenCalledTimes(2);
    });

    it('ttlMs=0 (default) revalidates on every call', async () => {
      const fetcher = vi.fn(sequentialFetcher(['v1', 'v2', 'v3']));
      const swr = createSwr(fetcher);
      await swr.refresh();
      await swr.refresh();
      await swr.refresh();
      expect(fetcher).toHaveBeenCalledTimes(3);
      expect(swr.data).toBe('v3');
    });

    it('initialData participates in TTL gating from creation time', async () => {
      const fetcher = vi.fn(() => Promise.resolve('fetched'));
      const swr = createSwr(fetcher, { ttlMs: 60_000, initialData: 'seeded' });

      // Within the TTL window, refresh should serve seeded data
      vi.advanceTimersByTime(30_000);
      const result = await swr.refresh();
      expect(result).toBe('seeded');
      expect(fetcher).not.toHaveBeenCalled();
    });
  });

  describe('error handling', () => {
    it('sets error and clears loading without clobbering existing data', async () => {
      const fetcher = vi.fn();
      fetcher.mockResolvedValueOnce('good');
      fetcher.mockRejectedValueOnce(new Error('boom'));
      const swr = createSwr(fetcher);

      await swr.refresh();
      expect(swr.data).toBe('good');

      await expect(swr.refresh()).rejects.toThrow('boom');
      expect(swr.data).toBe('good'); // stale data preserved
      expect((swr.error as Error).message).toBe('boom');
      expect(swr.loading).toBe(false);
    });

    it('invokes onError when the fetcher rejects', async () => {
      const onError = vi.fn();
      const swr = createSwr(() => Promise.reject(new Error('nope')), { onError });
      await expect(swr.refresh()).rejects.toThrow('nope');
      expect(onError).toHaveBeenCalledOnce();
      expect((onError.mock.calls[0][0] as Error).message).toBe('nope');
    });

    it('swallows errors thrown by the onError handler so they never mask the original', async () => {
      const onError = vi.fn(() => {
        throw new Error('handler explosion');
      });
      const swr = createSwr(() => Promise.reject(new Error('original')), { onError });

      // The original error must propagate, not the handler's error
      await expect(swr.refresh()).rejects.toThrow('original');
    });

    it('clears error on the next successful refresh', async () => {
      const fetcher = vi.fn();
      fetcher.mockRejectedValueOnce(new Error('first failure'));
      fetcher.mockResolvedValueOnce('recovered');
      const swr = createSwr(fetcher);

      await expect(swr.refresh()).rejects.toThrow();
      expect(swr.error).not.toBeNull();

      const result = await swr.refresh();
      expect(result).toBe('recovered');
      expect(swr.error).toBeNull();
    });

    it('keeps loading=false after a rejection (does not strand at true)', async () => {
      const swr = createSwr(() => Promise.reject(new Error('x')));
      await expect(swr.refresh()).rejects.toThrow();
      expect(swr.loading).toBe(false);
    });
  });

  describe('invalidate', () => {
    it('clears data, error, and lastUpdatedAt', async () => {
      const swr = createSwr(() => Promise.resolve('payload'));
      await swr.refresh();
      expect(swr.data).toBe('payload');
      expect(swr.lastUpdatedAt).not.toBeNull();

      swr.invalidate();
      expect(swr.data).toBeUndefined();
      expect(swr.error).toBeNull();
      expect(swr.lastUpdatedAt).toBeNull();
    });

    it('does not affect an in-flight fetch (resolves and commits regardless)', async () => {
      const { fetcher, deferreds } = deferredFetcher<string>();
      const swr = createSwr(fetcher);
      const promise = swr.refresh();
      swr.invalidate();
      deferreds[0].resolve('committed-anyway');
      await promise;
      expect(swr.data).toBe('committed-anyway');
    });

    it('forces the next refresh to re-fetch even within ttlMs', async () => {
      vi.useFakeTimers();
      vi.setSystemTime(new Date('2026-01-01T00:00:00Z'));
      try {
        const fetcher = vi.fn(sequentialFetcher(['v1', 'v2']));
        const swr = createSwr(fetcher, { ttlMs: 60_000 });
        await swr.refresh();

        vi.advanceTimersByTime(1_000);
        swr.invalidate();
        const result = await swr.refresh();
        expect(result).toBe('v2');
        expect(fetcher).toHaveBeenCalledTimes(2);
      } finally {
        vi.useRealTimers();
      }
    });
  });
});
