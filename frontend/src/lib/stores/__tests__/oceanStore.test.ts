import { describe, it, expect, beforeEach, vi } from 'vitest';

async function freshStore() {
  vi.resetModules();
  return (await import('../oceanStore.svelte')).oceanState;
}

describe('oceanState', () => {
  describe('initial state', () => {
    it('starts with zero energy and no tint', async () => {
      const ocean = await freshStore();
      expect(ocean.energy).toBe(0);
      expect(ocean.tintColor).toBeNull();
      expect(ocean.tintOpacity).toBe(0);
    });
  });

  describe('pulse', () => {
    it('adds energy', async () => {
      const ocean = await freshStore();
      ocean.pulse(0.3);
      expect(ocean.energy).toBeCloseTo(0.3);
    });

    it('clamps energy to a maximum of 1', async () => {
      const ocean = await freshStore();
      ocean.pulse(0.7);
      ocean.pulse(0.5);
      expect(ocean.energy).toBe(1);
    });

    it('sets tint color and full opacity when color provided', async () => {
      const ocean = await freshStore();
      ocean.pulse(0.2, '#0066ff');
      expect(ocean.tintColor).toBe('#0066ff');
      expect(ocean.tintOpacity).toBe(1);
    });

    it('leaves existing tint untouched when no color is provided', async () => {
      const ocean = await freshStore();
      ocean.pulse(0.2, '#ff0000');
      ocean.pulse(0.2);
      expect(ocean.tintColor).toBe('#ff0000');
      expect(ocean.tintOpacity).toBe(1);
    });
  });

  describe('tick', () => {
    it('decays energy multiplicatively', async () => {
      const ocean = await freshStore();
      ocean.pulse(0.5);
      ocean.tick();
      // Decay factor is 0.997, so 0.5 → 0.4985
      expect(ocean.energy).toBeCloseTo(0.5 * 0.997, 5);
    });

    it('decays tint opacity faster than energy', async () => {
      const ocean = await freshStore();
      ocean.pulse(0.5, '#fff');
      ocean.tick();
      // tintOpacity decay factor is 0.96, faster than 0.997
      expect(ocean.tintOpacity).toBeCloseTo(0.96, 5);
    });

    it('zeroes energy when below 0.001', async () => {
      const ocean = await freshStore();
      ocean.pulse(0.001);
      // After one tick the value would be 0.000997 — below threshold, snaps to 0.
      ocean.tick();
      expect(ocean.energy).toBe(0);
    });

    it('zeroes tint opacity when below 0.01', async () => {
      const ocean = await freshStore();
      ocean.pulse(0.5, '#fff');
      // tintOpacity starts at 1, decays by 0.96 per tick.
      // 0.96^N < 0.01 first crosses at N=113. Drive enough ticks to
      // guarantee the snap-to-zero branch fires.
      for (let i = 0; i < 200; i++) ocean.tick();
      expect(ocean.tintOpacity).toBe(0);
    });

    it('many ticks of an empty store stay at zero', async () => {
      const ocean = await freshStore();
      for (let i = 0; i < 100; i++) ocean.tick();
      expect(ocean.energy).toBe(0);
      expect(ocean.tintOpacity).toBe(0);
    });
  });
});
