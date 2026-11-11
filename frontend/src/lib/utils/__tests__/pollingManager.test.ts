/**
 * pollingManager owns module-level Sets, intervals, and a one-shot
 * visibility listener. Each test calls vi.resetModules() and re-imports
 * to get a clean container — without that, state bleeds between tests
 * and the visibility listener accumulates handlers.
 */

type PollingManagerModule = typeof import('../pollingManager');

async function freshModule(): Promise<PollingManagerModule> {
  vi.resetModules();
  return import('../pollingManager');
}

function setVisibility(state: 'visible' | 'hidden'): void {
  Object.defineProperty(document, 'visibilityState', {
    configurable: true,
    get: () => state,
  });
  document.dispatchEvent(new Event('visibilitychange'));
}

describe('pollingManager', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    setVisibility('visible');
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  describe('onPoll — basic interval semantics', () => {
    it('fires the callback on every tick of the group interval', async () => {
      const { onPoll } = await freshModule();
      const cb = vi.fn();
      onPoll('fast', cb);

      // 'fast' = 10 seconds
      vi.advanceTimersByTime(10_000);
      expect(cb).toHaveBeenCalledTimes(1);
      vi.advanceTimersByTime(10_000);
      expect(cb).toHaveBeenCalledTimes(2);
      vi.advanceTimersByTime(10_000);
      expect(cb).toHaveBeenCalledTimes(3);
    });

    it('uses the documented intervals per group (10s/30s/2min/5min)', async () => {
      const { onPoll } = await freshModule();
      const fast = vi.fn();
      const medium = vi.fn();
      const slow = vi.fn();
      const glacial = vi.fn();
      onPoll('fast', fast);
      onPoll('medium', medium);
      onPoll('slow', slow);
      onPoll('glacial', glacial);

      vi.advanceTimersByTime(9_999);
      expect(fast).not.toHaveBeenCalled();
      vi.advanceTimersByTime(1);
      expect(fast).toHaveBeenCalledTimes(1);
      expect(medium).not.toHaveBeenCalled();

      vi.advanceTimersByTime(20_000); // total 30s
      expect(medium).toHaveBeenCalledTimes(1);
      expect(slow).not.toHaveBeenCalled();

      vi.advanceTimersByTime(2 * 60_000 - 30_000); // total 2 min
      expect(slow).toHaveBeenCalledTimes(1);
      expect(glacial).not.toHaveBeenCalled();

      vi.advanceTimersByTime(5 * 60_000 - 2 * 60_000); // total 5 min
      expect(glacial).toHaveBeenCalledTimes(1);
    });

    it('does NOT fire the callback synchronously on subscribe', async () => {
      const { onPoll } = await freshModule();
      const cb = vi.fn();
      onPoll('fast', cb);
      expect(cb).not.toHaveBeenCalled();
    });

    it('shares one interval across multiple callbacks in the same group', async () => {
      const { onPoll } = await freshModule();
      const a = vi.fn();
      const b = vi.fn();
      const c = vi.fn();
      onPoll('medium', a);
      onPoll('medium', b);
      onPoll('medium', c);

      vi.advanceTimersByTime(30_000);

      expect(a).toHaveBeenCalledTimes(1);
      expect(b).toHaveBeenCalledTimes(1);
      expect(c).toHaveBeenCalledTimes(1);
    });
  });

  describe('unsubscribe', () => {
    it('returned function stops further ticks for that callback', async () => {
      const { onPoll } = await freshModule();
      const cb = vi.fn();
      const unsub = onPoll('fast', cb);

      vi.advanceTimersByTime(10_000);
      expect(cb).toHaveBeenCalledTimes(1);

      unsub();
      vi.advanceTimersByTime(30_000);
      expect(cb).toHaveBeenCalledTimes(1);
    });

    it('does not stop ticks for sibling callbacks in the same group', async () => {
      const { onPoll } = await freshModule();
      const a = vi.fn();
      const b = vi.fn();
      const unsubA = onPoll('fast', a);
      onPoll('fast', b);

      unsubA();
      vi.advanceTimersByTime(10_000);

      expect(a).not.toHaveBeenCalled();
      expect(b).toHaveBeenCalledTimes(1);
    });

    it('stops the group interval entirely when the last callback unsubscribes', async () => {
      const { onPoll } = await freshModule();
      const cb = vi.fn();
      const unsub = onPoll('fast', cb);
      vi.advanceTimersByTime(10_000);
      expect(cb).toHaveBeenCalledTimes(1);

      unsub();
      // Re-subscribing the same callback should restart the interval.
      const cb2 = vi.fn();
      onPoll('fast', cb2);
      vi.advanceTimersByTime(10_000);
      expect(cb2).toHaveBeenCalledTimes(1);
      // Original cb stays at 1
      expect(cb).toHaveBeenCalledTimes(1);
    });
  });

  describe('offPoll', () => {
    it('invokes the unsubscribe function passed in', async () => {
      const { onPoll, offPoll } = await freshModule();
      const cb = vi.fn();
      const unsub = onPoll('fast', cb);

      offPoll(unsub);
      vi.advanceTimersByTime(10_000);
      expect(cb).not.toHaveBeenCalled();
    });
  });

  describe('error isolation', () => {
    it('a callback throw does not prevent siblings from firing', async () => {
      const { onPoll } = await freshModule();
      const bad = vi.fn(() => {
        throw new Error('boom');
      });
      const good = vi.fn();
      onPoll('fast', bad);
      onPoll('fast', good);

      vi.advanceTimersByTime(10_000);

      expect(bad).toHaveBeenCalledTimes(1);
      expect(good).toHaveBeenCalledTimes(1);
    });
  });

  describe('visibility integration', () => {
    it('clears all group intervals when the tab becomes hidden', async () => {
      const { onPoll } = await freshModule();
      const cb = vi.fn();
      onPoll('fast', cb);

      setVisibility('hidden');
      vi.advanceTimersByTime(60_000);
      expect(cb).not.toHaveBeenCalled();
    });

    it('restarts intervals AND fires every callback immediately on tab re-focus', async () => {
      const { onPoll } = await freshModule();
      const cb = vi.fn();
      onPoll('fast', cb);

      setVisibility('hidden');
      // Advance well past the interval — nothing should fire.
      vi.advanceTimersByTime(60_000);
      expect(cb).not.toHaveBeenCalled();

      setVisibility('visible');
      // Immediate fire on re-focus
      expect(cb).toHaveBeenCalledTimes(1);

      // Interval resumed — next tick at +10s
      vi.advanceTimersByTime(10_000);
      expect(cb).toHaveBeenCalledTimes(2);
    });

    it('does not start an interval when subscribing while the tab is hidden', async () => {
      const mod = await freshModule();
      // First subscribe a noop to attach the visibility listener while visible.
      const noopUnsub = mod.onPoll('fast', () => {});
      noopUnsub();

      // Now hide the tab and subscribe again — should NOT start an interval.
      setVisibility('hidden');
      const cb = vi.fn();
      mod.onPoll('fast', cb);
      vi.advanceTimersByTime(30_000);
      expect(cb).not.toHaveBeenCalled();

      // Re-focus → immediate fire + interval resumes
      setVisibility('visible');
      expect(cb).toHaveBeenCalledTimes(1);
    });

    it('does not fire callbacks for groups with no subscribers on tab re-focus', async () => {
      const { onPoll } = await freshModule();
      const fastCb = vi.fn();
      const mediumCb = vi.fn();
      const unsubFast = onPoll('fast', fastCb);
      onPoll('medium', mediumCb);

      // Drop fast subscriber so its group is empty
      unsubFast();

      setVisibility('hidden');
      setVisibility('visible');

      expect(fastCb).not.toHaveBeenCalled();
      expect(mediumCb).toHaveBeenCalledTimes(1);
    });
  });
});
