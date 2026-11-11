/**
 * URL exclusion rule types — mirrors
 * DTOs/Configuration/UrlExclusionRuleDto.cs on the .NET side.
 *
 * Rule types map to the constants in
 * SailNexus.Constants.UrlClassificationDefaults.ExclusionRuleType:
 *   - 'keyword'      : case-insensitive substring match on URL path
 *   - 'path_pattern' : regex match against URL path
 *   - 'regex'        : regex match against the full URL
 */
export type UrlExclusionRuleType = 'keyword' | 'path_pattern' | 'regex';

export const URL_EXCLUSION_RULE_TYPES: { value: UrlExclusionRuleType; label: string }[] = [
	{ value: 'keyword', label: 'Keyword (substring in path)' },
	{ value: 'path_pattern', label: 'Path pattern (regex on path)' },
	{ value: 'regex', label: 'Regex (matches full URL)' }
];

export interface UrlExclusionRule {
	id: number;
	domain: string | null;
	ruleType: UrlExclusionRuleType;
	pattern: string;
	reason: string | null;
	isActive: boolean;
	priority: number;
	createdAt: string;
	updatedAt: string;
	createdByUserId: number | null;
}

export interface CreateUrlExclusionRuleRequest {
	domain?: string | null;
	ruleType?: UrlExclusionRuleType;
	pattern: string;
	reason?: string | null;
	isActive?: boolean;
	priority?: number;
}

export interface UpdateUrlExclusionRuleRequest {
	domain?: string | null;
	ruleType?: UrlExclusionRuleType;
	pattern?: string;
	reason?: string | null;
	isActive?: boolean;
	priority?: number;
}
