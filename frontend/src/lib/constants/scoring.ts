/**
 * Canonical deal-score thresholds. Mirrors backend
 * `Constants/DealScoreThresholds.cs` so badges, filters, and analytics
 * tabs all bucket scores identically. Update both files together when
 * the bucketing rule changes.
 *
 * Higher scores = better deals.
 */
export const DEAL_SCORE_AMAZING = 90;
export const DEAL_SCORE_EXCELLENT = 80;
export const DEAL_SCORE_GREAT = 70;
export const DEAL_SCORE_GOOD = 60;
export const DEAL_SCORE_ANY = 50;

/**
 * Map a numeric deal score to its canonical badge tier label, or `null`
 * if the score is below the "Any Deal" floor.
 */
export type DealTier = 'amazing' | 'excellent' | 'great' | 'good' | 'any' | null;

export function dealTierForScore(score: number): DealTier {
	if (score >= DEAL_SCORE_AMAZING) return 'amazing';
	if (score >= DEAL_SCORE_EXCELLENT) return 'excellent';
	if (score >= DEAL_SCORE_GREAT) return 'great';
	if (score >= DEAL_SCORE_GOOD) return 'good';
	if (score >= DEAL_SCORE_ANY) return 'any';
	return null;
}
