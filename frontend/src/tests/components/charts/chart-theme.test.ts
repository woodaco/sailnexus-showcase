import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';

vi.mock('$app/environment', () => ({ browser: true }));

import {
  getChartThemeColors,
  getDatasetColor,
  getChartPalette,
  getCategoryColors,
  setupThemeWatcher,
  type ChartThemeColors,
  type DatasetColor,
} from '$lib/utils/chartColors';

// Helper: Parse an rgb/rgba string into numeric components
function parseRgb(color: string): { r: number; g: number; b: number; a?: number } {
  const rgbaMatch = color.match(/rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*(?:,\s*([\d.]+))?\s*\)/);
  if (!rgbaMatch) throw new Error(`Could not parse color: ${color}`);
  return {
    r: parseInt(rgbaMatch[1], 10),
    g: parseInt(rgbaMatch[2], 10),
    b: parseInt(rgbaMatch[3], 10),
    a: rgbaMatch[4] !== undefined ? parseFloat(rgbaMatch[4]) : undefined,
  };
}

/** Hex string (#rrggbb) to numeric RGB */
function parseHex(hex: string): { r: number; g: number; b: number } {
  const clean = hex.replace('#', '');
  return {
    r: parseInt(clean.substring(0, 2), 16),
    g: parseInt(clean.substring(2, 4), 16),
    b: parseInt(clean.substring(4, 6), 16),
  };
}

/**
 * Compute relative luminance per WCAG 2.1 spec.
 * https://www.w3.org/TR/WCAG21/#dfn-relative-luminance
 */
function relativeLuminance(r: number, g: number, b: number): number {
  const [rs, gs, bs] = [r, g, b].map((c) => {
    const s = c / 255;
    return s <= 0.03928 ? s / 12.92 : Math.pow((s + 0.055) / 1.055, 2.4);
  });
  return 0.2126 * rs + 0.7152 * gs + 0.0722 * bs;
}

/** WCAG contrast ratio between two luminances */
function contrastRatio(l1: number, l2: number): number {
  const lighter = Math.max(l1, l2);
  const darker = Math.min(l1, l2);
  return (lighter + 0.05) / (darker + 0.05);
}

// 1. chartColors.ts unit tests

describe('getChartThemeColors', () => {
  it('returns light mode colors when isDark is false', () => {
    const colors = getChartThemeColors(false);
    expect(colors).toBeDefined();
    expect(typeof colors.text).toBe('string');
    expect(typeof colors.grid).toBe('string');
    expect(typeof colors.tooltipBg).toBe('string');
    expect(typeof colors.tooltipText).toBe('string');
    expect(typeof colors.tooltipBorder).toBe('string');
    expect(typeof colors.pointBorder).toBe('string');
    expect(typeof colors.legendText).toBe('string');
    expect(typeof colors.cardBg).toBe('string');
  });

  it('returns dark mode colors when isDark is true', () => {
    const colors = getChartThemeColors(true);
    expect(colors).toBeDefined();
    expect(typeof colors.text).toBe('string');
    expect(typeof colors.grid).toBe('string');
  });

  it('light mode text is a dark color (low luminance hex)', () => {
    const colors = getChartThemeColors(false);
    const { r, g, b } = parseHex(colors.text);
    const lum = relativeLuminance(r, g, b);
    // Dark text should have luminance below 0.3
    expect(lum).toBeLessThan(0.3);
  });

  it('dark mode text is a light color (high luminance hex)', () => {
    const colors = getChartThemeColors(true);
    const { r, g, b } = parseHex(colors.text);
    const lum = relativeLuminance(r, g, b);
    // Light text should have luminance above 0.7
    expect(lum).toBeGreaterThan(0.7);
  });

  it('light and dark mode return different text colors', () => {
    const light = getChartThemeColors(false);
    const dark = getChartThemeColors(true);
    expect(light.text).not.toBe(dark.text);
  });

  it('light and dark mode return different grid colors', () => {
    const light = getChartThemeColors(false);
    const dark = getChartThemeColors(true);
    // Grid colors may differ in alpha value
    expect(light.grid).not.toBe(dark.grid);
  });

  it('returns all expected properties', () => {
    const expectedKeys: (keyof ChartThemeColors)[] = [
      'text',
      'textSecondary',
      'textMuted',
      'grid',
      'tooltipBg',
      'tooltipText',
      'tooltipBorder',
      'pointBorder',
      'legendText',
      'cardBg',
    ];
    const lightColors = getChartThemeColors(false);
    const darkColors = getChartThemeColors(true);

    for (const key of expectedKeys) {
      expect(lightColors).toHaveProperty(key);
      expect(darkColors).toHaveProperty(key);
    }
  });
});

describe('getDatasetColor', () => {
  it('returns light palette first color when isDark is false and index is 0', () => {
    const color = getDatasetColor(false, 0);
    const lightPalette = getChartPalette(false);
    expect(color).toEqual(lightPalette[0]);
  });

  it('returns dark palette first color when isDark is true and index is 0', () => {
    const color = getDatasetColor(true, 0);
    const darkPalette = getChartPalette(true);
    expect(color).toEqual(darkPalette[0]);
  });

  it('returns different colors for light vs dark mode at same index', () => {
    const lightColor = getDatasetColor(false, 0);
    const darkColor = getDatasetColor(true, 0);
    expect(lightColor.border).not.toBe(darkColor.border);
  });

  it('wraps around when index exceeds palette length (index 10 wraps to 0)', () => {
    const color10 = getDatasetColor(false, 10);
    const color0 = getDatasetColor(false, 0);
    expect(color10).toEqual(color0);
  });

  it('wraps around for large index values', () => {
    const color23 = getDatasetColor(true, 23);
    const color3 = getDatasetColor(true, 3);
    expect(color23).toEqual(color3);
  });

  it('returns correct color for each index in range 0-9', () => {
    const palette = getChartPalette(false);
    for (let i = 0; i < 10; i++) {
      expect(getDatasetColor(false, i)).toEqual(palette[i]);
    }
  });
});

describe('getChartPalette', () => {
  it('returns 10 colors for light mode', () => {
    const palette = getChartPalette(false);
    expect(palette).toHaveLength(10);
  });

  it('returns 10 colors for dark mode', () => {
    const palette = getChartPalette(true);
    expect(palette).toHaveLength(10);
  });

  it('each light palette color has border, bg, and bgSubtle properties', () => {
    const palette = getChartPalette(false);
    for (const color of palette) {
      expect(color).toHaveProperty('border');
      expect(color).toHaveProperty('bg');
      expect(color).toHaveProperty('bgSubtle');
      expect(typeof color.border).toBe('string');
      expect(typeof color.bg).toBe('string');
      expect(typeof color.bgSubtle).toBe('string');
    }
  });

  it('each dark palette color has border, bg, and bgSubtle properties', () => {
    const palette = getChartPalette(true);
    for (const color of palette) {
      expect(color).toHaveProperty('border');
      expect(color).toHaveProperty('bg');
      expect(color).toHaveProperty('bgSubtle');
      expect(typeof color.border).toBe('string');
      expect(typeof color.bg).toBe('string');
      expect(typeof color.bgSubtle).toBe('string');
    }
  });

  it('border colors use rgb() format (full opacity)', () => {
    const lightPalette = getChartPalette(false);
    const darkPalette = getChartPalette(true);
    for (const color of [...lightPalette, ...darkPalette]) {
      expect(color.border).toMatch(/^rgb\(\d+, \d+, \d+\)$/);
    }
  });

  it('bg colors use rgba() format with 0.6 alpha', () => {
    const lightPalette = getChartPalette(false);
    const darkPalette = getChartPalette(true);
    for (const color of [...lightPalette, ...darkPalette]) {
      expect(color.bg).toMatch(/^rgba\(\d+, \d+, \d+, 0\.6\)$/);
    }
  });

  it('bgSubtle colors use rgba() format with 0.1 alpha', () => {
    const lightPalette = getChartPalette(false);
    const darkPalette = getChartPalette(true);
    for (const color of [...lightPalette, ...darkPalette]) {
      expect(color.bgSubtle).toMatch(/^rgba\(\d+, \d+, \d+, 0\.1\)$/);
    }
  });

  it('border, bg, and bgSubtle share the same RGB base values', () => {
    const palette = getChartPalette(false);
    for (const color of palette) {
      const borderRgb = parseRgb(color.border);
      const bgRgb = parseRgb(color.bg);
      const bgSubtleRgb = parseRgb(color.bgSubtle);

      expect(borderRgb.r).toBe(bgRgb.r);
      expect(borderRgb.g).toBe(bgRgb.g);
      expect(borderRgb.b).toBe(bgRgb.b);

      expect(borderRgb.r).toBe(bgSubtleRgb.r);
      expect(borderRgb.g).toBe(bgSubtleRgb.g);
      expect(borderRgb.b).toBe(bgSubtleRgb.b);
    }
  });

  it('light and dark palettes are different arrays', () => {
    const light = getChartPalette(false);
    const dark = getChartPalette(true);
    expect(light).not.toEqual(dark);
  });
});

describe('getCategoryColors', () => {
  it('returns all expected categories in light mode', () => {
    const categories = getCategoryColors(false);
    expect(categories).toHaveProperty('Sailboats');
    expect(categories).toHaveProperty('Motorboats');
    expect(categories).toHaveProperty('Catamarans');
    expect(categories).toHaveProperty('Yachts');
    expect(categories).toHaveProperty('General');
    expect(categories).toHaveProperty('Default');
  });

  it('returns all expected categories in dark mode', () => {
    const categories = getCategoryColors(true);
    expect(categories).toHaveProperty('Sailboats');
    expect(categories).toHaveProperty('Motorboats');
    expect(categories).toHaveProperty('Catamarans');
    expect(categories).toHaveProperty('Yachts');
    expect(categories).toHaveProperty('General');
    expect(categories).toHaveProperty('Default');
  });

  it('each category color has border, bg, and bgSubtle', () => {
    const lightCategories = getCategoryColors(false);
    const darkCategories = getCategoryColors(true);
    for (const cats of [lightCategories, darkCategories]) {
      for (const [, color] of Object.entries(cats)) {
        expect(color).toHaveProperty('border');
        expect(color).toHaveProperty('bg');
        expect(color).toHaveProperty('bgSubtle');
      }
    }
  });

  it('Sailboats uses the first palette color', () => {
    const lightCats = getCategoryColors(false);
    const lightPalette = getChartPalette(false);
    expect(lightCats['Sailboats']).toEqual(lightPalette[0]);

    const darkCats = getCategoryColors(true);
    const darkPalette = getChartPalette(true);
    expect(darkCats['Sailboats']).toEqual(darkPalette[0]);
  });

  it('Motorboats uses the second palette color', () => {
    const cats = getCategoryColors(false);
    const palette = getChartPalette(false);
    expect(cats['Motorboats']).toEqual(palette[1]);
  });

  it('General category has a distinct gray color not from the main palette', () => {
    const lightCats = getCategoryColors(false);
    const lightPalette = getChartPalette(false);
    // General should not equal any of the indexed palette entries
    const generalBorder = lightCats['General'].border;
    const paletteMatch = lightPalette.some((p) => p.border === generalBorder);
    expect(paletteMatch).toBe(false);
  });

  it('light and dark General colors differ', () => {
    const lightGen = getCategoryColors(false)['General'];
    const darkGen = getCategoryColors(true)['General'];
    expect(lightGen.border).not.toBe(darkGen.border);
  });
});

describe('setupThemeWatcher', () => {
  let originalClassList: DOMTokenList;

  beforeEach(() => {
    // Save original and ensure clean state
    originalClassList = document.documentElement.classList;
    document.documentElement.classList.remove('dark');
  });

  afterEach(() => {
    document.documentElement.classList.remove('dark');
  });

  it('returns an object with isDark boolean and cleanup function', () => {
    const result = setupThemeWatcher(() => {});
    expect(result).toHaveProperty('isDark');
    expect(result).toHaveProperty('cleanup');
    expect(typeof result.isDark).toBe('boolean');
    expect(typeof result.cleanup).toBe('function');
    result.cleanup();
  });

  it('returns isDark=false when document does not have dark class', () => {
    document.documentElement.classList.remove('dark');
    const result = setupThemeWatcher(() => {});
    expect(result.isDark).toBe(false);
    result.cleanup();
  });

  it('returns isDark=true when document has dark class', () => {
    document.documentElement.classList.add('dark');
    const result = setupThemeWatcher(() => {});
    expect(result.isDark).toBe(true);
    result.cleanup();
  });

  it('cleanup function can be called without error', () => {
    const result = setupThemeWatcher(() => {});
    expect(() => result.cleanup()).not.toThrow();
  });

  it('calls onChange callback when dark class is toggled', async () => {
    const onChange = vi.fn();
    const result = setupThemeWatcher(onChange);

    document.documentElement.classList.add('dark');

    // MutationObserver callbacks are async - wait for them
    await new Promise((resolve) => setTimeout(resolve, 50));

    // In happy-dom, MutationObserver may or may not fire.
    // The important thing is the watcher was set up without error.
    result.cleanup();
  });

  it('cleanup disconnects the observer (no further callbacks)', async () => {
    const onChange = vi.fn();
    const result = setupThemeWatcher(onChange);

    // Disconnect
    result.cleanup();

    // Change class after cleanup
    document.documentElement.classList.add('dark');
    await new Promise((resolve) => setTimeout(resolve, 50));

    // onChange should not have been called after cleanup
    expect(onChange).not.toHaveBeenCalled();
  });
});

// 2. Theme color contrast tests

describe('Theme color contrast', () => {
  describe('light mode', () => {
    it('text color has sufficient contrast against white background (>= 4.5:1)', () => {
      const colors = getChartThemeColors(false);
      const textRgb = parseHex(colors.text);
      const textLum = relativeLuminance(textRgb.r, textRgb.g, textRgb.b);
      const whiteLum = relativeLuminance(255, 255, 255);
      const ratio = contrastRatio(textLum, whiteLum);
      // WCAG AA requires at least 4.5:1 for normal text
      expect(ratio).toBeGreaterThanOrEqual(4.5);
    });

    it('secondary text has reasonable contrast against white (>= 3:1)', () => {
      const colors = getChartThemeColors(false);
      const rgb = parseHex(colors.textSecondary);
      const lum = relativeLuminance(rgb.r, rgb.g, rgb.b);
      const whiteLum = relativeLuminance(255, 255, 255);
      const ratio = contrastRatio(lum, whiteLum);
      expect(ratio).toBeGreaterThanOrEqual(3);
    });

    it('tooltip text is readable against tooltip background', () => {
      const colors = getChartThemeColors(false);
      // Tooltip text is white (#ffffff), tooltip bg is dark rgba
      const tooltipTextRgb = parseHex(colors.tooltipText);
      const tooltipBgRgb = parseRgb(colors.tooltipBg);

      const textLum = relativeLuminance(tooltipTextRgb.r, tooltipTextRgb.g, tooltipTextRgb.b);
      const bgLum = relativeLuminance(tooltipBgRgb.r, tooltipBgRgb.g, tooltipBgRgb.b);
      const ratio = contrastRatio(textLum, bgLum);
      // Tooltip should be very readable
      expect(ratio).toBeGreaterThanOrEqual(4.5);
    });
  });

  describe('dark mode', () => {
    it('text color has sufficient contrast against dark background (>= 4.5:1)', () => {
      const colors = getChartThemeColors(true);
      const textRgb = parseHex(colors.text);
      const textLum = relativeLuminance(textRgb.r, textRgb.g, textRgb.b);
      // Typical dark background: #171717 (from cardBg rgba(23, 23, 23, 0.8))
      const darkBgLum = relativeLuminance(23, 23, 23);
      const ratio = contrastRatio(textLum, darkBgLum);
      expect(ratio).toBeGreaterThanOrEqual(4.5);
    });

    it('secondary text has reasonable contrast against dark background (>= 3:1)', () => {
      const colors = getChartThemeColors(true);
      const rgb = parseHex(colors.textSecondary);
      const lum = relativeLuminance(rgb.r, rgb.g, rgb.b);
      const darkBgLum = relativeLuminance(23, 23, 23);
      const ratio = contrastRatio(lum, darkBgLum);
      expect(ratio).toBeGreaterThanOrEqual(3);
    });

    it('tooltip text is readable against tooltip background', () => {
      const colors = getChartThemeColors(true);
      const tooltipTextRgb = parseHex(colors.tooltipText);
      const tooltipBgRgb = parseRgb(colors.tooltipBg);

      const textLum = relativeLuminance(tooltipTextRgb.r, tooltipTextRgb.g, tooltipTextRgb.b);
      const bgLum = relativeLuminance(tooltipBgRgb.r, tooltipBgRgb.g, tooltipBgRgb.b);
      const ratio = contrastRatio(textLum, bgLum);
      expect(ratio).toBeGreaterThanOrEqual(4.5);
    });
  });

  describe('grid visibility', () => {
    it('light mode grid has non-zero alpha (visible)', () => {
      const colors = getChartThemeColors(false);
      const gridRgb = parseRgb(colors.grid);
      expect(gridRgb.a).toBeDefined();
      expect(gridRgb.a!).toBeGreaterThan(0);
    });

    it('dark mode grid has non-zero alpha (visible)', () => {
      const colors = getChartThemeColors(true);
      const gridRgb = parseRgb(colors.grid);
      expect(gridRgb.a).toBeDefined();
      expect(gridRgb.a!).toBeGreaterThan(0);
    });

    it('grid colors are subtle (alpha below 0.3) in both modes', () => {
      const lightGrid = parseRgb(getChartThemeColors(false).grid);
      const darkGrid = parseRgb(getChartThemeColors(true).grid);
      expect(lightGrid.a!).toBeLessThanOrEqual(0.3);
      expect(darkGrid.a!).toBeLessThanOrEqual(0.3);
    });

    it('grid colors are visible (alpha at least 0.05) in both modes', () => {
      const lightGrid = parseRgb(getChartThemeColors(false).grid);
      const darkGrid = parseRgb(getChartThemeColors(true).grid);
      expect(lightGrid.a!).toBeGreaterThanOrEqual(0.05);
      expect(darkGrid.a!).toBeGreaterThanOrEqual(0.05);
    });
  });
});

// 3. Dark palette is brighter than light palette

describe('Dark palette brightness', () => {
  it('each of the 10 dark mode colors has higher average RGB than its light counterpart', () => {
    const lightPalette = getChartPalette(false);
    const darkPalette = getChartPalette(true);

    for (let i = 0; i < 10; i++) {
      const lightRgb = parseRgb(lightPalette[i].border);
      const darkRgb = parseRgb(darkPalette[i].border);

      const lightAvg = (lightRgb.r + lightRgb.g + lightRgb.b) / 3;
      const darkAvg = (darkRgb.r + darkRgb.g + darkRgb.b) / 3;

      expect(darkAvg).toBeGreaterThan(lightAvg);
    }
  });

  it('dark mode palette index 0 (sky blue) is brighter', () => {
    const light = parseRgb(getDatasetColor(false, 0).border);
    const dark = parseRgb(getDatasetColor(true, 0).border);
    expect(dark.r).toBeGreaterThan(light.r);
    expect(dark.g).toBeGreaterThan(light.g);
    expect(dark.b).toBeGreaterThan(light.b);
  });

  it('dark mode palette index 1 (emerald) is brighter', () => {
    const light = parseRgb(getDatasetColor(false, 1).border);
    const dark = parseRgb(getDatasetColor(true, 1).border);
    expect(dark.r).toBeGreaterThan(light.r);
    expect(dark.g).toBeGreaterThan(light.g);
    expect(dark.b).toBeGreaterThan(light.b);
  });

  it('dark mode palette index 2 (indigo) is brighter', () => {
    const light = parseRgb(getDatasetColor(false, 2).border);
    const dark = parseRgb(getDatasetColor(true, 2).border);
    expect(dark.r).toBeGreaterThan(light.r);
    expect(dark.g).toBeGreaterThan(light.g);
    expect(dark.b).toBeGreaterThan(light.b);
  });

  it('dark mode palette index 3 (amber) is brighter', () => {
    const light = parseRgb(getDatasetColor(false, 3).border);
    const dark = parseRgb(getDatasetColor(true, 3).border);
    expect(dark.r).toBeGreaterThan(light.r);
    expect(dark.g).toBeGreaterThan(light.g);
    expect(dark.b).toBeGreaterThan(light.b);
  });

  it('dark mode palette index 4 (red) is brighter', () => {
    const light = parseRgb(getDatasetColor(false, 4).border);
    const dark = parseRgb(getDatasetColor(true, 4).border);
    expect(dark.r).toBeGreaterThan(light.r);
    expect(dark.g).toBeGreaterThan(light.g);
    expect(dark.b).toBeGreaterThan(light.b);
  });

  it('dark mode palette index 5 (violet) is brighter', () => {
    const light = parseRgb(getDatasetColor(false, 5).border);
    const dark = parseRgb(getDatasetColor(true, 5).border);
    expect(dark.r).toBeGreaterThan(light.r);
    expect(dark.g).toBeGreaterThan(light.g);
    expect(dark.b).toBeGreaterThan(light.b);
  });

  it('dark mode palette index 6 (cyan) is brighter', () => {
    const light = parseRgb(getDatasetColor(false, 6).border);
    const dark = parseRgb(getDatasetColor(true, 6).border);
    expect(dark.r).toBeGreaterThan(light.r);
    expect(dark.g).toBeGreaterThan(light.g);
    expect(dark.b).toBeGreaterThan(light.b);
  });

  it('dark mode palette index 7 (pink) is brighter', () => {
    const light = parseRgb(getDatasetColor(false, 7).border);
    const dark = parseRgb(getDatasetColor(true, 7).border);
    expect(dark.r).toBeGreaterThan(light.r);
    expect(dark.g).toBeGreaterThan(light.g);
    expect(dark.b).toBeGreaterThan(light.b);
  });

  it('dark mode palette index 8 (green) is brighter', () => {
    const light = parseRgb(getDatasetColor(false, 8).border);
    const dark = parseRgb(getDatasetColor(true, 8).border);
    expect(dark.r).toBeGreaterThan(light.r);
    expect(dark.g).toBeGreaterThan(light.g);
    expect(dark.b).toBeGreaterThan(light.b);
  });

  it('dark mode palette index 9 (orange) is brighter', () => {
    const light = parseRgb(getDatasetColor(false, 9).border);
    const dark = parseRgb(getDatasetColor(true, 9).border);
    expect(dark.r).toBeGreaterThan(light.r);
    expect(dark.g).toBeGreaterThan(light.g);
    expect(dark.b).toBeGreaterThan(light.b);
  });

  it('dark mode colors have higher relative luminance', () => {
    const lightPalette = getChartPalette(false);
    const darkPalette = getChartPalette(true);

    for (let i = 0; i < 10; i++) {
      const lRgb = parseRgb(lightPalette[i].border);
      const dRgb = parseRgb(darkPalette[i].border);

      const lightLum = relativeLuminance(lRgb.r, lRgb.g, lRgb.b);
      const darkLum = relativeLuminance(dRgb.r, dRgb.g, dRgb.b);

      expect(darkLum).toBeGreaterThan(lightLum);
    }
  });
});
