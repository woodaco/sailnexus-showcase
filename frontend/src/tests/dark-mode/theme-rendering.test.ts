import { vi, describe, it, expect, beforeEach, afterEach } from 'vitest';

// Mock $app/environment before importing chartColors
vi.mock('$app/environment', () => ({ browser: true }));

import {
  getChartThemeColors,
  getChartPalette,
  getDatasetColor,
  getCategoryColors,
  setupThemeWatcher,
  type ChartThemeColors,
  type DatasetColor
} from '$lib/utils/chartColors';

// Helper Functions

/** Parse hex color to RGB components */
function hexToRgb(hex: string): { r: number; g: number; b: number } | null {
  const match = hex.match(/^#([0-9a-f]{2})([0-9a-f]{2})([0-9a-f]{2})$/i);
  if (!match) return null;
  return {
    r: parseInt(match[1], 16),
    g: parseInt(match[2], 16),
    b: parseInt(match[3], 16)
  };
}

/** Extract RGB from an rgb() or rgba() string */
function parseRgb(color: string): { r: number; g: number; b: number } | null {
  const match = color.match(/rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)/);
  if (!match) return null;
  return { r: parseInt(match[1]), g: parseInt(match[2]), b: parseInt(match[3]) };
}

/** Calculate relative luminance (WCAG formula) */
function getRelativeLuminance(r: number, g: number, b: number): number {
  const [rs, gs, bs] = [r / 255, g / 255, b / 255].map((c) =>
    c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4)
  );
  return 0.2126 * rs + 0.7152 * gs + 0.0722 * bs;
}

/** Calculate WCAG contrast ratio between two luminance values */
function getContrastRatio(l1: number, l2: number): number {
  const lighter = Math.max(l1, l2);
  const darker = Math.min(l1, l2);
  return (lighter + 0.05) / (darker + 0.05);
}

/** Check if a hex color string is valid */
function isValidHex(color: string): boolean {
  return /^#[0-9a-fA-F]{6}$/.test(color);
}

/** Check if a color string is a valid rgb/rgba format */
function isValidRgba(color: string): boolean {
  return /^rgba?\(\s*\d+\s*,\s*\d+\s*,\s*\d+/.test(color);
}

// Tests

describe('Chart Theme Color System', () => {
  describe('getChartThemeColors', () => {
    it('returns distinct colors for light and dark modes', () => {
      const light = getChartThemeColors(false);
      const dark = getChartThemeColors(true);
      expect(light.text).not.toBe(dark.text);
      expect(light.grid).not.toBe(dark.grid);
      expect(light.pointBorder).not.toBe(dark.pointBorder);
      expect(light.legendText).not.toBe(dark.legendText);
      expect(light.cardBg).not.toBe(dark.cardBg);
    });

    it('light mode text is dark colored for readability on light backgrounds', () => {
      const colors = getChartThemeColors(false);
      expect(colors.text).toMatch(/^#[0-3]/);
    });

    it('dark mode text is light colored for readability on dark backgrounds', () => {
      const colors = getChartThemeColors(true);
      expect(colors.text).toMatch(/^#[c-f]/i);
    });

    it('returns all required ChartThemeColors properties for light mode', () => {
      const colors = getChartThemeColors(false);
      const requiredKeys: (keyof ChartThemeColors)[] = [
        'text', 'textSecondary', 'textMuted', 'grid', 'tooltipBg',
        'tooltipText', 'tooltipBorder', 'pointBorder', 'legendText', 'cardBg'
      ];
      for (const key of requiredKeys) {
        expect(colors).toHaveProperty(key);
        expect(typeof colors[key]).toBe('string');
        expect(colors[key].length).toBeGreaterThan(0);
      }
    });

    it('returns all required ChartThemeColors properties for dark mode', () => {
      const colors = getChartThemeColors(true);
      const requiredKeys: (keyof ChartThemeColors)[] = [
        'text', 'textSecondary', 'textMuted', 'grid', 'tooltipBg',
        'tooltipText', 'tooltipBorder', 'pointBorder', 'legendText', 'cardBg'
      ];
      for (const key of requiredKeys) {
        expect(colors).toHaveProperty(key);
        expect(typeof colors[key]).toBe('string');
        expect(colors[key].length).toBeGreaterThan(0);
      }
    });

    it('hex text colors are valid hex format', () => {
      const light = getChartThemeColors(false);
      const dark = getChartThemeColors(true);
      expect(isValidHex(light.text)).toBe(true);
      expect(isValidHex(dark.text)).toBe(true);
      expect(isValidHex(light.textSecondary)).toBe(true);
      expect(isValidHex(dark.textSecondary)).toBe(true);
    });

    it('grid colors use rgba format for transparency', () => {
      const light = getChartThemeColors(false);
      const dark = getChartThemeColors(true);
      expect(isValidRgba(light.grid)).toBe(true);
      expect(isValidRgba(dark.grid)).toBe(true);
    });

    it('tooltip backgrounds use rgba format for transparency', () => {
      const light = getChartThemeColors(false);
      const dark = getChartThemeColors(true);
      expect(isValidRgba(light.tooltipBg)).toBe(true);
      expect(isValidRgba(dark.tooltipBg)).toBe(true);
    });

    it('light mode text has sufficient contrast against white background', () => {
      const colors = getChartThemeColors(false);
      const textRgb = hexToRgb(colors.text);
      expect(textRgb).not.toBeNull();
      const textLum = getRelativeLuminance(textRgb!.r, textRgb!.g, textRgb!.b);
      const whiteLum = getRelativeLuminance(255, 255, 255);
      const contrast = getContrastRatio(whiteLum, textLum);
      // WCAG AA requires at least 4.5:1 for normal text
      expect(contrast).toBeGreaterThanOrEqual(4.5);
    });

    it('dark mode text has sufficient contrast against dark background', () => {
      const colors = getChartThemeColors(true);
      const textRgb = hexToRgb(colors.text);
      expect(textRgb).not.toBeNull();
      const textLum = getRelativeLuminance(textRgb!.r, textRgb!.g, textRgb!.b);
      // Dark background approximated as #1e1e2e
      const bgLum = getRelativeLuminance(30, 30, 46);
      const contrast = getContrastRatio(textLum, bgLum);
      // WCAG AA large text requires at least 3:1
      expect(contrast).toBeGreaterThanOrEqual(3);
    });

    it('tooltip text has sufficient contrast against tooltip background', () => {
      // Both modes should have tooltip text readable against tooltip bg
      for (const isDark of [true, false]) {
        const colors = getChartThemeColors(isDark);
        const tooltipTextRgb = hexToRgb(colors.tooltipText);
        const tooltipBgRgb = parseRgb(colors.tooltipBg);
        expect(tooltipTextRgb).not.toBeNull();
        expect(tooltipBgRgb).not.toBeNull();
        const textLum = getRelativeLuminance(tooltipTextRgb!.r, tooltipTextRgb!.g, tooltipTextRgb!.b);
        const bgLum = getRelativeLuminance(tooltipBgRgb!.r, tooltipBgRgb!.g, tooltipBgRgb!.b);
        const contrast = getContrastRatio(textLum, bgLum);
        expect(contrast).toBeGreaterThanOrEqual(4.5);
      }
    });

    it('light and dark modes share the same tooltip border color', () => {
      const light = getChartThemeColors(false);
      const dark = getChartThemeColors(true);
      // The tooltip border is brand sky-blue in both modes
      expect(light.tooltipBorder).toBe(dark.tooltipBorder);
    });
  });

  describe('getChartPalette', () => {
    it('returns 10 colors for light mode', () => {
      expect(getChartPalette(false)).toHaveLength(10);
    });

    it('returns 10 colors for dark mode', () => {
      expect(getChartPalette(true)).toHaveLength(10);
    });

    it('each color has border, bg, and bgSubtle properties', () => {
      for (const isDark of [true, false]) {
        for (const color of getChartPalette(isDark)) {
          expect(color).toHaveProperty('border');
          expect(color).toHaveProperty('bg');
          expect(color).toHaveProperty('bgSubtle');
        }
      }
    });

    it('border colors are in rgb() format', () => {
      for (const isDark of [true, false]) {
        for (const color of getChartPalette(isDark)) {
          expect(color.border).toMatch(/^rgb\(\d+, \d+, \d+\)$/);
        }
      }
    });

    it('bg colors are in rgba() format with 0.6 alpha', () => {
      for (const isDark of [true, false]) {
        for (const color of getChartPalette(isDark)) {
          expect(color.bg).toMatch(/^rgba\(\d+, \d+, \d+, 0\.6\)$/);
        }
      }
    });

    it('bgSubtle colors are in rgba() format with 0.1 alpha', () => {
      for (const isDark of [true, false]) {
        for (const color of getChartPalette(isDark)) {
          expect(color.bgSubtle).toMatch(/^rgba\(\d+, \d+, \d+, 0\.1\)$/);
        }
      }
    });

    it('all colors within a palette are unique', () => {
      for (const isDark of [true, false]) {
        const palette = getChartPalette(isDark);
        const borders = palette.map(c => c.border);
        expect(new Set(borders).size).toBe(borders.length);
      }
    });

    it('dark palette colors are brighter than corresponding light palette colors', () => {
      const lightPalette = getChartPalette(false);
      const darkPalette = getChartPalette(true);

      let darkBrighter = 0;
      for (let i = 0; i < lightPalette.length; i++) {
        const lightRgb = parseRgb(lightPalette[i].border);
        const darkRgb = parseRgb(darkPalette[i].border);
        expect(lightRgb).not.toBeNull();
        expect(darkRgb).not.toBeNull();

        const lightLum = getRelativeLuminance(lightRgb!.r, lightRgb!.g, lightRgb!.b);
        const darkLum = getRelativeLuminance(darkRgb!.r, darkRgb!.g, darkRgb!.b);

        if (darkLum > lightLum) darkBrighter++;
      }
      // Most dark palette colors should be brighter
      expect(darkBrighter).toBeGreaterThanOrEqual(7);
    });

    it('light and dark palettes differ for every color', () => {
      const lightPalette = getChartPalette(false);
      const darkPalette = getChartPalette(true);

      for (let i = 0; i < lightPalette.length; i++) {
        expect(lightPalette[i].border).not.toBe(darkPalette[i].border);
      }
    });

    it('RGB values in border colors are within valid range (0-255)', () => {
      for (const isDark of [true, false]) {
        for (const color of getChartPalette(isDark)) {
          const rgb = parseRgb(color.border);
          expect(rgb).not.toBeNull();
          expect(rgb!.r).toBeGreaterThanOrEqual(0);
          expect(rgb!.r).toBeLessThanOrEqual(255);
          expect(rgb!.g).toBeGreaterThanOrEqual(0);
          expect(rgb!.g).toBeLessThanOrEqual(255);
          expect(rgb!.b).toBeGreaterThanOrEqual(0);
          expect(rgb!.b).toBeLessThanOrEqual(255);
        }
      }
    });

    it('bg and bgSubtle share the same RGB base as border', () => {
      for (const isDark of [true, false]) {
        for (const color of getChartPalette(isDark)) {
          const borderRgb = parseRgb(color.border);
          const bgRgb = parseRgb(color.bg);
          const subtleRgb = parseRgb(color.bgSubtle);
          expect(borderRgb).not.toBeNull();
          expect(bgRgb).not.toBeNull();
          expect(subtleRgb).not.toBeNull();
          // Same base RGB
          expect(bgRgb!.r).toBe(borderRgb!.r);
          expect(bgRgb!.g).toBe(borderRgb!.g);
          expect(bgRgb!.b).toBe(borderRgb!.b);
          expect(subtleRgb!.r).toBe(borderRgb!.r);
          expect(subtleRgb!.g).toBe(borderRgb!.g);
          expect(subtleRgb!.b).toBe(borderRgb!.b);
        }
      }
    });
  });

  describe('getDatasetColor', () => {
    it('returns correct color for index 0', () => {
      const palette = getChartPalette(false);
      const result = getDatasetColor(false, 0);
      expect(result).toEqual(palette[0]);
    });

    it('returns correct color for index 9 (last)', () => {
      const palette = getChartPalette(true);
      const result = getDatasetColor(true, 9);
      expect(result).toEqual(palette[9]);
    });

    it('wraps around when index exceeds palette length', () => {
      const c0 = getDatasetColor(false, 0);
      const c10 = getDatasetColor(false, 10);
      expect(c0).toEqual(c10);
    });

    it('wraps around for large indices', () => {
      const c3 = getDatasetColor(true, 3);
      const c13 = getDatasetColor(true, 13);
      const c23 = getDatasetColor(true, 23);
      expect(c3).toEqual(c13);
      expect(c3).toEqual(c23);
    });

    it('returns DatasetColor with all required properties', () => {
      const result = getDatasetColor(false, 5);
      expect(result).toHaveProperty('border');
      expect(result).toHaveProperty('bg');
      expect(result).toHaveProperty('bgSubtle');
    });

    it('returns different colors for different indices within palette', () => {
      for (let i = 0; i < 9; i++) {
        const a = getDatasetColor(false, i);
        const b = getDatasetColor(false, i + 1);
        expect(a.border).not.toBe(b.border);
      }
    });
  });

  describe('getCategoryColors', () => {
    it('returns colors for all known categories', () => {
      const cats = getCategoryColors(false);
      expect(cats).toHaveProperty('Sailboats');
      expect(cats).toHaveProperty('Motorboats');
      expect(cats).toHaveProperty('Catamarans');
      expect(cats).toHaveProperty('Yachts');
      expect(cats).toHaveProperty('General');
      expect(cats).toHaveProperty('Default');
    });

    it('returns DatasetColor objects for each category', () => {
      for (const isDark of [true, false]) {
        const cats = getCategoryColors(isDark);
        for (const [key, value] of Object.entries(cats)) {
          expect(value).toHaveProperty('border');
          expect(value).toHaveProperty('bg');
          expect(value).toHaveProperty('bgSubtle');
        }
      }
    });

    it('General category uses gray tones', () => {
      for (const isDark of [true, false]) {
        const cats = getCategoryColors(isDark);
        const rgb = parseRgb(cats['General'].border);
        expect(rgb).not.toBeNull();
        // Gray means R, G, B are relatively close to each other
        const spread = Math.max(rgb!.r, rgb!.g, rgb!.b) - Math.min(rgb!.r, rgb!.g, rgb!.b);
        expect(spread).toBeLessThanOrEqual(80);
      }
    });

    it('Sailboats category uses ocean-blue tones from palette[0]', () => {
      for (const isDark of [true, false]) {
        const cats = getCategoryColors(isDark);
        const palette = getChartPalette(isDark);
        expect(cats['Sailboats']).toEqual(palette[0]);
      }
    });

    it('Motorboats category maps to palette[1]', () => {
      for (const isDark of [true, false]) {
        const cats = getCategoryColors(isDark);
        const palette = getChartPalette(isDark);
        expect(cats['Motorboats']).toEqual(palette[1]);
      }
    });

    it('Default category maps to palette[2]', () => {
      for (const isDark of [true, false]) {
        const cats = getCategoryColors(isDark);
        const palette = getChartPalette(isDark);
        expect(cats['Default']).toEqual(palette[2]);
      }
    });

    it('all categories have unique border colors', () => {
      for (const isDark of [true, false]) {
        const cats = getCategoryColors(isDark);
        const borders = Object.values(cats).map(c => c.border);
        expect(new Set(borders).size).toBe(borders.length);
      }
    });

    it('light and dark category colors differ for each category', () => {
      const lightCats = getCategoryColors(false);
      const darkCats = getCategoryColors(true);
      for (const key of Object.keys(lightCats)) {
        expect(lightCats[key].border).not.toBe(darkCats[key].border);
      }
    });
  });

  describe('setupThemeWatcher', () => {
    let originalClassList: DOMTokenList;

    beforeEach(() => {
      originalClassList = document.documentElement.classList;
    });

    afterEach(() => {
      document.documentElement.classList.remove('dark');
    });

    it('returns isDark false when html element does not have dark class', () => {
      document.documentElement.classList.remove('dark');
      const result = setupThemeWatcher(() => {});
      expect(result.isDark).toBe(false);
      result.cleanup();
    });

    it('returns isDark true when html element has dark class', () => {
      document.documentElement.classList.add('dark');
      const result = setupThemeWatcher(() => {});
      expect(result.isDark).toBe(true);
      result.cleanup();
    });

    it('returns a cleanup function', () => {
      const result = setupThemeWatcher(() => {});
      expect(typeof result.cleanup).toBe('function');
      result.cleanup();
    });

    it('cleanup can be called multiple times without error', () => {
      const result = setupThemeWatcher(() => {});
      result.cleanup();
      result.cleanup(); // Should not throw
    });
  });

  describe('Theme consistency across functions', () => {
    it('palette index 0 matches Sailboats category color', () => {
      for (const isDark of [true, false]) {
        const cats = getCategoryColors(isDark);
        const first = getDatasetColor(isDark, 0);
        expect(cats['Sailboats'].border).toBe(first.border);
      }
    });

    it('getDatasetColor returns same reference from palette', () => {
      for (const isDark of [true, false]) {
        const palette = getChartPalette(isDark);
        for (let i = 0; i < palette.length; i++) {
          expect(getDatasetColor(isDark, i)).toBe(palette[i]);
        }
      }
    });

    it('both modes produce 10 palette colors consistently', () => {
      expect(getChartPalette(false).length).toBe(getChartPalette(true).length);
      expect(getChartPalette(false).length).toBe(10);
    });

    it('theme colors and palette are deterministic (same call returns same result)', () => {
      const a = getChartThemeColors(true);
      const b = getChartThemeColors(true);
      expect(a).toEqual(b);

      const pa = getChartPalette(false);
      const pb = getChartPalette(false);
      expect(pa).toEqual(pb);
    });
  });
});
