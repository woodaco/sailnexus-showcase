import { browser } from '$app/environment';

/**
 * Centralized chart color system for consistent dark/light mode support.
 * All Chart.js components should import from here instead of hardcoding RGB values.
 */

export interface ChartThemeColors {
  text: string;
  textSecondary: string;
  textMuted: string;
  grid: string;
  tooltipBg: string;
  tooltipText: string;
  tooltipBorder: string;
  pointBorder: string;
  legendText: string;
  cardBg: string;
}

/** Returns theme-aware colors for chart chrome (axes, tooltips, grid lines, etc.) */
export function getChartThemeColors(isDark: boolean): ChartThemeColors {
  if (isDark) {
    return {
      text: '#e5e5e5',
      textSecondary: '#a3a3a3',
      textMuted: '#737373',
      grid: 'rgba(148, 163, 184, 0.15)',
      tooltipBg: 'rgba(15, 23, 42, 0.95)',
      tooltipText: '#f5f5f5',
      tooltipBorder: 'rgb(14, 165, 233)',
      pointBorder: '#262626',
      legendText: '#a3a3a3',
      cardBg: 'rgba(23, 23, 23, 0.8)',
    };
  }
  return {
    text: '#1e293b',
    textSecondary: '#374151',
    textMuted: '#64748b',
    grid: 'rgba(148, 163, 184, 0.1)',
    tooltipBg: 'rgba(30, 41, 59, 0.95)',
    tooltipText: '#ffffff',
    tooltipBorder: 'rgb(14, 165, 233)',
    pointBorder: '#ffffff',
    legendText: '#374151',
    cardBg: '#ffffff',
  };
}

/** Dataset color with border (full opacity) and background (with alpha) */
export interface DatasetColor {
  border: string;
  bg: string;
  bgSubtle: string;
}

function makeDatasetColor(r: number, g: number, b: number): DatasetColor {
  return {
    border: `rgb(${r}, ${g}, ${b})`,
    bg: `rgba(${r}, ${g}, ${b}, 0.6)`,
    bgSubtle: `rgba(${r}, ${g}, ${b}, 0.1)`,
  };
}

/** 10-color dataset palette for light mode - slightly muted for white backgrounds */
const LIGHT_PALETTE: DatasetColor[] = [
  makeDatasetColor(14, 165, 233),   // Sky blue (ocean primary)
  makeDatasetColor(16, 185, 129),   // Emerald
  makeDatasetColor(99, 102, 241),   // Indigo
  makeDatasetColor(245, 158, 11),   // Amber
  makeDatasetColor(239, 68, 68),    // Red
  makeDatasetColor(139, 92, 246),   // Violet
  makeDatasetColor(6, 182, 212),    // Cyan
  makeDatasetColor(236, 72, 153),   // Pink
  makeDatasetColor(34, 197, 94),    // Green
  makeDatasetColor(249, 115, 22),   // Orange
];

/** 10-color dataset palette for dark mode - brighter/more saturated for dark backgrounds */
const DARK_PALETTE: DatasetColor[] = [
  makeDatasetColor(56, 189, 248),   // Sky blue (brighter)
  makeDatasetColor(52, 211, 153),   // Emerald (brighter)
  makeDatasetColor(129, 140, 248),  // Indigo (brighter)
  makeDatasetColor(251, 191, 36),   // Amber (brighter)
  makeDatasetColor(248, 113, 113),  // Red (brighter)
  makeDatasetColor(167, 139, 250),  // Violet (brighter)
  makeDatasetColor(34, 211, 238),   // Cyan (brighter)
  makeDatasetColor(244, 114, 182),  // Pink (brighter)
  makeDatasetColor(74, 222, 128),   // Green (brighter)
  makeDatasetColor(251, 146, 60),   // Orange (brighter)
];

/** Get the dataset color palette for the current theme */
export function getChartPalette(isDark: boolean): DatasetColor[] {
  return isDark ? DARK_PALETTE : LIGHT_PALETTE;
}

/** Get a single dataset color by index (wraps around if index > 9) */
export function getDatasetColor(isDark: boolean, index: number): DatasetColor {
  const palette = getChartPalette(isDark);
  return palette[index % palette.length];
}

/** Category-specific colors (for charts like ClusterAnalysis with named categories) */
export function getCategoryColors(isDark: boolean): Record<string, DatasetColor> {
  const p = getChartPalette(isDark);
  return {
    'Sailboats': p[0],
    'Motorboats': p[1],
    'Catamarans': p[3],
    'Yachts': p[5],
    'General': { border: isDark ? 'rgb(156, 163, 175)' : 'rgb(107, 114, 128)', bg: isDark ? 'rgba(156, 163, 175, 0.6)' : 'rgba(107, 114, 128, 0.6)', bgSubtle: isDark ? 'rgba(156, 163, 175, 0.1)' : 'rgba(107, 114, 128, 0.1)' },
    'Default': p[2],
  };
}

/**
 * Sets up a MutationObserver to watch for dark mode class changes on <html>.
 * Returns a cleanup function to disconnect the observer.
 *
 * Usage in a Svelte component:
 * ```ts
 * let isDark = $state(false);
 * let cleanupThemeWatch: (() => void) | undefined;
 *
 * onMount(() => {
 *   const result = setupThemeWatcher((dark) => {
 *     isDark = dark;
 *     if (chart) createChart();
 *   });
 *   isDark = result.isDark;
 *   cleanupThemeWatch = result.cleanup;
 * });
 *
 * onDestroy(() => cleanupThemeWatch?.());
 * ```
 */
export function setupThemeWatcher(onChange: (isDark: boolean) => void): { isDark: boolean; cleanup: () => void } {
  if (!browser) {
    return { isDark: false, cleanup: () => {} };
  }

  const currentIsDark = document.documentElement.classList.contains('dark');

  const observer = new MutationObserver((mutations) => {
    for (const mutation of mutations) {
      if (mutation.attributeName === 'class') {
        const newIsDark = document.documentElement.classList.contains('dark');
        onChange(newIsDark);
      }
    }
  });

  observer.observe(document.documentElement, { attributes: true });

  return {
    isDark: currentIsDark,
    cleanup: () => observer.disconnect(),
  };
}
