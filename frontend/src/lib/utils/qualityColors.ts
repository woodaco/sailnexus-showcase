/**
 * Shared quality color utilities for extraction pipeline and review UI
 * Consolidates duplicate color functions across the codebase
 */

export type QualityLevel = 'EXCELLENT' | 'GOOD' | 'ACCEPTABLE' | 'POOR' | 'FAILED' | 'UNKNOWN';

/**
 * Get text color class for quality level
 */
export function getQualityTextColor(level: string): string {
    switch (level?.toUpperCase()) {
        case 'EXCELLENT': return 'text-green-600';
        case 'GOOD': return 'text-blue-600';
        case 'ACCEPTABLE': return 'text-yellow-600';
        case 'POOR': return 'text-orange-600';
        case 'FAILED': return 'text-red-600';
        default: return 'text-gray-600';
    }
}

/**
 * Get background color class for quality level
 */
export function getQualityBgColor(level: string): string {
    switch (level?.toUpperCase()) {
        case 'EXCELLENT': return 'bg-green-100';
        case 'GOOD': return 'bg-blue-100';
        case 'ACCEPTABLE': return 'bg-yellow-100';
        case 'POOR': return 'bg-orange-100';
        case 'FAILED': return 'bg-red-100';
        default: return 'bg-gray-100';
    }
}

/**
 * Get combined background + text color classes for quality badges
 */
export function getQualityColor(level: string): string {
    switch (level?.toUpperCase()) {
        case 'EXCELLENT': return 'bg-green-100 text-green-700';
        case 'GOOD': return 'bg-blue-100 text-blue-700';
        case 'ACCEPTABLE': return 'bg-yellow-100 text-yellow-700';
        case 'POOR': return 'bg-orange-100 text-orange-700';
        case 'FAILED': return 'bg-red-100 text-red-700';
        default: return 'bg-gray-100 text-gray-700';
    }
}

/**
 * Get dark theme color classes for quality badges (cyber theme)
 */
export function getQualityColorDark(level: string): string {
    switch (level?.toUpperCase()) {
        case 'EXCELLENT': return 'bg-green-500/20 text-green-400';
        case 'GOOD': return 'bg-blue-500/20 text-blue-400';
        case 'ACCEPTABLE': return 'bg-yellow-500/20 text-yellow-400';
        case 'POOR': return 'bg-orange-500/20 text-orange-400';
        case 'FAILED': return 'bg-red-500/20 text-red-400';
        default: return 'bg-gray-500/20 text-gray-400';
    }
}

/**
 * Get icon color class for quality level (for Lucide icons)
 */
export function getQualityIconColor(level: string): string {
    switch (level?.toUpperCase()) {
        case 'EXCELLENT': return 'text-green-400';
        case 'GOOD': return 'text-blue-400';
        case 'ACCEPTABLE': return 'text-yellow-400';
        case 'POOR': return 'text-orange-400';
        case 'FAILED': return 'text-red-400';
        default: return 'text-gray-400';
    }
}

/**
 * Get quality score thresholds
 */
export const QUALITY_THRESHOLDS = {
    EXCELLENT: 0.9,
    GOOD: 0.75,
    ACCEPTABLE: 0.5,
    POOR: 0.25,
    FAILED: 0
} as const;

/**
 * Get quality level from numeric score
 */
export function getQualityLevelFromScore(score: number): QualityLevel {
    if (score >= QUALITY_THRESHOLDS.EXCELLENT) return 'EXCELLENT';
    if (score >= QUALITY_THRESHOLDS.GOOD) return 'GOOD';
    if (score >= QUALITY_THRESHOLDS.ACCEPTABLE) return 'ACCEPTABLE';
    if (score >= QUALITY_THRESHOLDS.POOR) return 'POOR';
    return 'FAILED';
}

/**
 * Format quality level for display
 */
export function formatQualityLevel(level: string): string {
    if (!level) return 'Unknown';
    return level.charAt(0).toUpperCase() + level.slice(1).toLowerCase();
}
