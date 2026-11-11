// Canonical Deal Score formatting.
//
// The backend persists `dealScore` on a 0–100 scale. Multiple components
// render this value, and prior to centralization they disagreed on the
// denominator (some used /10, some /100). All call sites must go through
// this helper so the user never sees the same score in two formats on
// the same page.
//
// Display contract: "{rounded}/100" (e.g. "35/100"). No decimals.

export const DEAL_SCORE_MAX = 100;

/**
 * Format a deal score (0–100 from the API) for display.
 * Returns null when the score is null/undefined so callers can render
 * a placeholder (em-dash, "—", etc.).
 */
export function formatDealScore(score: number | null | undefined): string | null {
    if (score == null || Number.isNaN(score)) return null;
    return `${Math.round(score)}/${DEAL_SCORE_MAX}`;
}

/**
 * Tailwind text-color class for a deal score on the canonical 0–100 scale.
 * Mirrors the thresholds used in the price-rail tile (BoatDetail page) so
 * every render site agrees on what counts as "good" vs "great" etc.
 */
export function dealScoreColorClass(score: number | null | undefined): string {
    if (score == null) return 'text-neutral-500 dark:text-neutral-400';
    if (score >= 80) return 'text-seafoam-600 dark:text-seafoam-400';
    if (score >= 60) return 'text-ocean-600 dark:text-ocean-400';
    if (score >= 40) return 'text-amber-600 dark:text-amber-400';
    return 'text-red-600 dark:text-red-400';
}
