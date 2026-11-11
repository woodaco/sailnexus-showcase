// Single source of truth for feature-flag names on the client.
// Matches the FeatureFlagKey enum in Constants/FeatureFlagKey.cs.

export const FEATURE_FLAG_KEYS = [
	'WatchedBoatRescrapeEnabled',
	'CatalogDomainEventsEnabled',
	'AlertSystemEnabled',
	'AlertSystemUserAllowlist',
	'EnrichmentEnabled'
] as const;

export type FeatureFlagKey = (typeof FEATURE_FLAG_KEYS)[number];

export type FeatureFlagKind = 'Bool' | 'String';

export type FeatureFlagValue = boolean | string | null;
