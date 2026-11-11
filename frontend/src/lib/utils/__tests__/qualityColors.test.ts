import {
    getQualityTextColor,
    getQualityBgColor,
    getQualityColor,
    getQualityColorDark,
    getQualityIconColor,
    QUALITY_THRESHOLDS,
    getQualityLevelFromScore,
    formatQualityLevel,
    type QualityLevel
} from '../qualityColors';

// getQualityTextColor
describe('getQualityTextColor', () => {
    it('returns green for EXCELLENT', () => {
        expect(getQualityTextColor('EXCELLENT')).toBe('text-green-600');
    });

    it('returns blue for GOOD', () => {
        expect(getQualityTextColor('GOOD')).toBe('text-blue-600');
    });

    it('returns yellow for ACCEPTABLE', () => {
        expect(getQualityTextColor('ACCEPTABLE')).toBe('text-yellow-600');
    });

    it('returns orange for POOR', () => {
        expect(getQualityTextColor('POOR')).toBe('text-orange-600');
    });

    it('returns red for FAILED', () => {
        expect(getQualityTextColor('FAILED')).toBe('text-red-600');
    });

    it('returns gray for an unknown level', () => {
        expect(getQualityTextColor('UNKNOWN')).toBe('text-gray-600');
    });

    it('returns gray for an arbitrary unrecognized string', () => {
        expect(getQualityTextColor('something')).toBe('text-gray-600');
    });

    it('is case-insensitive (lowercase input)', () => {
        expect(getQualityTextColor('excellent')).toBe('text-green-600');
    });

    it('is case-insensitive (mixed case input)', () => {
        expect(getQualityTextColor('gOoD')).toBe('text-blue-600');
    });

    it('returns gray for null input', () => {
        expect(getQualityTextColor(null as unknown as string)).toBe('text-gray-600');
    });

    it('returns gray for undefined input', () => {
        expect(getQualityTextColor(undefined as unknown as string)).toBe('text-gray-600');
    });
});

// getQualityBgColor
describe('getQualityBgColor', () => {
    it('returns green bg for EXCELLENT', () => {
        expect(getQualityBgColor('EXCELLENT')).toBe('bg-green-100');
    });

    it('returns blue bg for GOOD', () => {
        expect(getQualityBgColor('GOOD')).toBe('bg-blue-100');
    });

    it('returns yellow bg for ACCEPTABLE', () => {
        expect(getQualityBgColor('ACCEPTABLE')).toBe('bg-yellow-100');
    });

    it('returns orange bg for POOR', () => {
        expect(getQualityBgColor('POOR')).toBe('bg-orange-100');
    });

    it('returns red bg for FAILED', () => {
        expect(getQualityBgColor('FAILED')).toBe('bg-red-100');
    });

    it('returns gray bg for unknown level', () => {
        expect(getQualityBgColor('UNKNOWN')).toBe('bg-gray-100');
    });

    it('is case-insensitive', () => {
        expect(getQualityBgColor('poor')).toBe('bg-orange-100');
    });

    it('returns gray bg for null', () => {
        expect(getQualityBgColor(null as unknown as string)).toBe('bg-gray-100');
    });

    it('returns gray bg for undefined', () => {
        expect(getQualityBgColor(undefined as unknown as string)).toBe('bg-gray-100');
    });
});

// getQualityColor (combined bg + text)
describe('getQualityColor', () => {
    it('returns combined classes for EXCELLENT', () => {
        expect(getQualityColor('EXCELLENT')).toBe('bg-green-100 text-green-700');
    });

    it('returns combined classes for GOOD', () => {
        expect(getQualityColor('GOOD')).toBe('bg-blue-100 text-blue-700');
    });

    it('returns combined classes for ACCEPTABLE', () => {
        expect(getQualityColor('ACCEPTABLE')).toBe('bg-yellow-100 text-yellow-700');
    });

    it('returns combined classes for POOR', () => {
        expect(getQualityColor('POOR')).toBe('bg-orange-100 text-orange-700');
    });

    it('returns combined classes for FAILED', () => {
        expect(getQualityColor('FAILED')).toBe('bg-red-100 text-red-700');
    });

    it('returns gray combined classes for unknown level', () => {
        expect(getQualityColor('OTHER')).toBe('bg-gray-100 text-gray-700');
    });

    it('is case-insensitive', () => {
        expect(getQualityColor('acceptable')).toBe('bg-yellow-100 text-yellow-700');
    });

    it('returns gray combined classes for null', () => {
        expect(getQualityColor(null as unknown as string)).toBe('bg-gray-100 text-gray-700');
    });

    it('returns gray combined classes for undefined', () => {
        expect(getQualityColor(undefined as unknown as string)).toBe('bg-gray-100 text-gray-700');
    });
});

// getQualityColorDark (dark theme)
describe('getQualityColorDark', () => {
    it('returns dark theme classes for EXCELLENT', () => {
        expect(getQualityColorDark('EXCELLENT')).toBe('bg-green-500/20 text-green-400');
    });

    it('returns dark theme classes for GOOD', () => {
        expect(getQualityColorDark('GOOD')).toBe('bg-blue-500/20 text-blue-400');
    });

    it('returns dark theme classes for ACCEPTABLE', () => {
        expect(getQualityColorDark('ACCEPTABLE')).toBe('bg-yellow-500/20 text-yellow-400');
    });

    it('returns dark theme classes for POOR', () => {
        expect(getQualityColorDark('POOR')).toBe('bg-orange-500/20 text-orange-400');
    });

    it('returns dark theme classes for FAILED', () => {
        expect(getQualityColorDark('FAILED')).toBe('bg-red-500/20 text-red-400');
    });

    it('returns gray dark theme classes for unknown level', () => {
        expect(getQualityColorDark('UNKNOWN')).toBe('bg-gray-500/20 text-gray-400');
    });

    it('is case-insensitive', () => {
        expect(getQualityColorDark('Failed')).toBe('bg-red-500/20 text-red-400');
    });

    it('returns gray dark theme classes for null', () => {
        expect(getQualityColorDark(null as unknown as string)).toBe('bg-gray-500/20 text-gray-400');
    });

    it('returns gray dark theme classes for undefined', () => {
        expect(getQualityColorDark(undefined as unknown as string)).toBe('bg-gray-500/20 text-gray-400');
    });
});

// getQualityIconColor
describe('getQualityIconColor', () => {
    it('returns green icon color for EXCELLENT', () => {
        expect(getQualityIconColor('EXCELLENT')).toBe('text-green-400');
    });

    it('returns blue icon color for GOOD', () => {
        expect(getQualityIconColor('GOOD')).toBe('text-blue-400');
    });

    it('returns yellow icon color for ACCEPTABLE', () => {
        expect(getQualityIconColor('ACCEPTABLE')).toBe('text-yellow-400');
    });

    it('returns orange icon color for POOR', () => {
        expect(getQualityIconColor('POOR')).toBe('text-orange-400');
    });

    it('returns red icon color for FAILED', () => {
        expect(getQualityIconColor('FAILED')).toBe('text-red-400');
    });

    it('returns gray icon color for unknown level', () => {
        expect(getQualityIconColor('UNKNOWN')).toBe('text-gray-400');
    });

    it('is case-insensitive', () => {
        expect(getQualityIconColor('good')).toBe('text-blue-400');
    });

    it('returns gray icon color for null', () => {
        expect(getQualityIconColor(null as unknown as string)).toBe('text-gray-400');
    });

    it('returns gray icon color for undefined', () => {
        expect(getQualityIconColor(undefined as unknown as string)).toBe('text-gray-400');
    });
});

// QUALITY_THRESHOLDS
describe('QUALITY_THRESHOLDS', () => {
    it('has EXCELLENT threshold of 0.9', () => {
        expect(QUALITY_THRESHOLDS.EXCELLENT).toBe(0.9);
    });

    it('has GOOD threshold of 0.75', () => {
        expect(QUALITY_THRESHOLDS.GOOD).toBe(0.75);
    });

    it('has ACCEPTABLE threshold of 0.5', () => {
        expect(QUALITY_THRESHOLDS.ACCEPTABLE).toBe(0.5);
    });

    it('has POOR threshold of 0.25', () => {
        expect(QUALITY_THRESHOLDS.POOR).toBe(0.25);
    });

    it('has FAILED threshold of 0', () => {
        expect(QUALITY_THRESHOLDS.FAILED).toBe(0);
    });

    it('thresholds are in descending order', () => {
        expect(QUALITY_THRESHOLDS.EXCELLENT).toBeGreaterThan(QUALITY_THRESHOLDS.GOOD);
        expect(QUALITY_THRESHOLDS.GOOD).toBeGreaterThan(QUALITY_THRESHOLDS.ACCEPTABLE);
        expect(QUALITY_THRESHOLDS.ACCEPTABLE).toBeGreaterThan(QUALITY_THRESHOLDS.POOR);
        expect(QUALITY_THRESHOLDS.POOR).toBeGreaterThan(QUALITY_THRESHOLDS.FAILED);
    });
});

// getQualityLevelFromScore
describe('getQualityLevelFromScore', () => {
    // Perfect and max scores
    it('returns EXCELLENT for a perfect score of 1.0', () => {
        expect(getQualityLevelFromScore(1.0)).toBe('EXCELLENT');
    });

    it('returns EXCELLENT for a score above 1.0', () => {
        expect(getQualityLevelFromScore(1.5)).toBe('EXCELLENT');
    });

    // EXCELLENT boundary
    it('returns EXCELLENT for score exactly at 0.9', () => {
        expect(getQualityLevelFromScore(0.9)).toBe('EXCELLENT');
    });

    it('returns EXCELLENT for score of 0.95', () => {
        expect(getQualityLevelFromScore(0.95)).toBe('EXCELLENT');
    });

    it('returns GOOD for score just below EXCELLENT (0.899)', () => {
        expect(getQualityLevelFromScore(0.899)).toBe('GOOD');
    });

    // GOOD boundary
    it('returns GOOD for score exactly at 0.75', () => {
        expect(getQualityLevelFromScore(0.75)).toBe('GOOD');
    });

    it('returns GOOD for score of 0.8', () => {
        expect(getQualityLevelFromScore(0.8)).toBe('GOOD');
    });

    it('returns ACCEPTABLE for score just below GOOD (0.749)', () => {
        expect(getQualityLevelFromScore(0.749)).toBe('ACCEPTABLE');
    });

    // ACCEPTABLE boundary
    it('returns ACCEPTABLE for score exactly at 0.5', () => {
        expect(getQualityLevelFromScore(0.5)).toBe('ACCEPTABLE');
    });

    it('returns ACCEPTABLE for score of 0.6', () => {
        expect(getQualityLevelFromScore(0.6)).toBe('ACCEPTABLE');
    });

    it('returns POOR for score just below ACCEPTABLE (0.499)', () => {
        expect(getQualityLevelFromScore(0.499)).toBe('POOR');
    });

    // POOR boundary
    it('returns POOR for score exactly at 0.25', () => {
        expect(getQualityLevelFromScore(0.25)).toBe('POOR');
    });

    it('returns POOR for score of 0.3', () => {
        expect(getQualityLevelFromScore(0.3)).toBe('POOR');
    });

    it('returns FAILED for score just below POOR (0.249)', () => {
        expect(getQualityLevelFromScore(0.249)).toBe('FAILED');
    });

    // FAILED range
    it('returns FAILED for score of 0', () => {
        expect(getQualityLevelFromScore(0)).toBe('FAILED');
    });

    it('returns FAILED for score of 0.1', () => {
        expect(getQualityLevelFromScore(0.1)).toBe('FAILED');
    });

    it('returns FAILED for negative score', () => {
        expect(getQualityLevelFromScore(-1)).toBe('FAILED');
    });

    it('returns FAILED for very large negative score', () => {
        expect(getQualityLevelFromScore(-100)).toBe('FAILED');
    });
});

// formatQualityLevel
describe('formatQualityLevel', () => {
    it('returns "Unknown" for empty string', () => {
        expect(formatQualityLevel('')).toBe('Unknown');
    });

    it('returns "Unknown" for null input', () => {
        expect(formatQualityLevel(null as unknown as string)).toBe('Unknown');
    });

    it('returns "Unknown" for undefined input', () => {
        expect(formatQualityLevel(undefined as unknown as string)).toBe('Unknown');
    });

    it('capitalizes first letter and lowercases rest for EXCELLENT', () => {
        expect(formatQualityLevel('EXCELLENT')).toBe('Excellent');
    });

    it('capitalizes first letter and lowercases rest for GOOD', () => {
        expect(formatQualityLevel('GOOD')).toBe('Good');
    });

    it('capitalizes first letter and lowercases rest for ACCEPTABLE', () => {
        expect(formatQualityLevel('ACCEPTABLE')).toBe('Acceptable');
    });

    it('capitalizes first letter and lowercases rest for POOR', () => {
        expect(formatQualityLevel('POOR')).toBe('Poor');
    });

    it('capitalizes first letter and lowercases rest for FAILED', () => {
        expect(formatQualityLevel('FAILED')).toBe('Failed');
    });

    it('handles already properly-cased input', () => {
        expect(formatQualityLevel('Excellent')).toBe('Excellent');
    });

    it('handles fully lowercase input', () => {
        expect(formatQualityLevel('poor')).toBe('Poor');
    });

    it('handles single character input', () => {
        expect(formatQualityLevel('a')).toBe('A');
    });
});
