vi.mock('$app/environment', () => ({
  browser: true,
}));

import { getChartThemeColors, getChartPalette, getDatasetColor, getCategoryColors, setupThemeWatcher } from '../chartColors';

describe('getChartThemeColors', () => {
  it('returns the dark palette when isDark is true', () => {
    const colors = getChartThemeColors(true);
    expect(colors.text).toBe('#e5e5e5');
    expect(colors.tooltipBg).toMatch(/^rgba\(15, 23, 42/);
    expect(colors.cardBg).toMatch(/^rgba\(23, 23, 23/);
  });

  it('returns the light palette when isDark is false', () => {
    const colors = getChartThemeColors(false);
    expect(colors.text).toBe('#1e293b');
    expect(colors.tooltipText).toBe('#ffffff');
    expect(colors.cardBg).toBe('#ffffff');
  });

  it('shares the same shape across themes', () => {
    expect(Object.keys(getChartThemeColors(true)).sort()).toEqual(
      Object.keys(getChartThemeColors(false)).sort(),
    );
  });
});

describe('getChartPalette / getDatasetColor', () => {
  it('returns a 10-color palette for each theme', () => {
    expect(getChartPalette(true)).toHaveLength(10);
    expect(getChartPalette(false)).toHaveLength(10);
  });

  it('each dataset color exposes border, bg, and bgSubtle', () => {
    const c = getChartPalette(true)[0];
    expect(c).toEqual(
      expect.objectContaining({
        border: expect.stringMatching(/^rgb\(/),
        bg: expect.stringMatching(/^rgba\(/),
        bgSubtle: expect.stringMatching(/^rgba\(/),
      }),
    );
  });

  it('bg uses 0.6 alpha and bgSubtle uses 0.1 alpha', () => {
    const c = getChartPalette(false)[0];
    expect(c.bg).toMatch(/0\.6\)$/);
    expect(c.bgSubtle).toMatch(/0\.1\)$/);
  });

  it('dark palette colors differ from light palette colors at every index', () => {
    const dark = getChartPalette(true);
    const light = getChartPalette(false);
    for (let i = 0; i < dark.length; i++) {
      expect(dark[i].border).not.toBe(light[i].border);
    }
  });

  it('getDatasetColor wraps around when index exceeds palette length', () => {
    const palette = getChartPalette(false);
    expect(getDatasetColor(false, 0)).toEqual(palette[0]);
    expect(getDatasetColor(false, 10)).toEqual(palette[0]);
    expect(getDatasetColor(false, 21)).toEqual(palette[1]);
  });
});

describe('getCategoryColors', () => {
  it('exposes the documented category names for both themes', () => {
    const expectedKeys = ['Sailboats', 'Motorboats', 'Catamarans', 'Yachts', 'General', 'Default'];
    expect(Object.keys(getCategoryColors(true)).sort()).toEqual(expectedKeys.sort());
    expect(Object.keys(getCategoryColors(false)).sort()).toEqual(expectedKeys.sort());
  });

  it('General color uses gray RGB tones in both themes', () => {
    expect(getCategoryColors(true).General.border).toMatch(/156, 163, 175/);
    expect(getCategoryColors(false).General.border).toMatch(/107, 114, 128/);
  });
});

describe('setupThemeWatcher', () => {
  beforeEach(() => {
    document.documentElement.className = '';
  });

  it('returns the current dark state from the <html> class', () => {
    document.documentElement.classList.add('dark');
    const result = setupThemeWatcher(() => {});
    expect(result.isDark).toBe(true);
    result.cleanup();
  });

  it('returns isDark=false when the dark class is absent', () => {
    const result = setupThemeWatcher(() => {});
    expect(result.isDark).toBe(false);
    result.cleanup();
  });

  it('invokes the callback when the dark class is toggled', async () => {
    const cb = vi.fn();
    const result = setupThemeWatcher(cb);

    document.documentElement.classList.add('dark');
    // MutationObserver delivery is async; poll instead of a fixed setTimeout(0)
    // so the assertion isn't racy under full-suite load (this test flaked at
    // the fixed wait when the runner was contended).
    await vi.waitFor(() => expect(cb).toHaveBeenCalledWith(true));

    document.documentElement.classList.remove('dark');
    await vi.waitFor(() => expect(cb).toHaveBeenCalledWith(false));

    result.cleanup();
  });

  it('cleanup() disconnects the observer (no further callbacks)', async () => {
    const cb = vi.fn();
    const result = setupThemeWatcher(cb);
    result.cleanup();

    document.documentElement.classList.add('dark');
    await new Promise((r) => setTimeout(r, 0));

    expect(cb).not.toHaveBeenCalled();
  });
});
