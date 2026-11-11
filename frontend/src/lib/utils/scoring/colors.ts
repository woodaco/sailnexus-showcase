// Shared color helpers for scoring visualizations.
// Used by Model Lab bar charts, grid cells, and the existing
// /admin/scrapers/compare ranking (extracted from inline logic).

export type ScoreColor = 'red' | 'yellow' | 'green';

/**
 * Map a value to red/yellow/green based on its rank among peers.
 * Bottom third red, middle third yellow, top third green.
 * Lower values win when ``lowerIsBetter`` is true (latency, cost).
 */
export function getPercentileColor(
    value: number,
    allValues: number[],
    lowerIsBetter: boolean = false,
): ScoreColor {
    if (allValues.length <= 1) return 'green';
    const sorted = [...allValues].sort((a, b) => a - b);
    const idx = sorted.indexOf(value);
    if (idx < 0) return 'yellow';
    const pct = idx / (sorted.length - 1);
    const effective = lowerIsBetter ? 1 - pct : pct;
    if (effective >= 2 / 3) return 'green';
    if (effective >= 1 / 3) return 'yellow';
    return 'red';
}

/** Absolute accuracy thresholds — 95+ green, 80+ yellow, else red. */
export function getAccuracyColor(pct: number): ScoreColor {
    if (pct >= 95) return 'green';
    if (pct >= 80) return 'yellow';
    return 'red';
}

export function colorToTailwindBg(c: ScoreColor): string {
    switch (c) {
        case 'green': return 'bg-emerald-500/20 text-emerald-300 border-emerald-500/50';
        case 'yellow': return 'bg-amber-500/20 text-amber-200 border-amber-500/50';
        case 'red': return 'bg-red-500/20 text-red-300 border-red-500/50';
    }
}

/**
 * Text-only color classes (no background, no border).  Used where the
 * score is surfaced inline in a table cell or metric card and the
 * surrounding row handles the background.
 */
export function colorToTailwindText(c: ScoreColor): string {
    switch (c) {
        case 'green': return 'text-green-600';
        case 'yellow': return 'text-yellow-600';
        case 'red': return 'text-red-600';
    }
}

/**
 * Solid background color (no opacity, no text/border wrapper).  Used
 * for bar-chart fills where the bar's parent container already sets
 * text/border.
 */
export function colorToTailwindBar(c: ScoreColor): string {
    switch (c) {
        case 'green': return 'bg-emerald-500';
        case 'yellow': return 'bg-amber-500';
        case 'red': return 'bg-red-500';
    }
}

export function colorToTailwindBorder(c: ScoreColor): string {
    switch (c) {
        case 'green': return 'border-emerald-500';
        case 'yellow': return 'border-amber-500';
        case 'red': return 'border-red-500';
    }
}

export function colorToBadgeVariant(c: ScoreColor): 'default' | 'secondary' | 'destructive' | 'outline' {
    switch (c) {
        case 'green': return 'default';
        case 'yellow': return 'secondary';
        case 'red': return 'destructive';
    }
}
