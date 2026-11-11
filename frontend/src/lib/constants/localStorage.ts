/**
 * Single source of truth for all localStorage key strings.
 * Every localStorage.getItem/setItem/removeItem call MUST reference
 * constants from this module instead of hardcoding string literals.
 */

export const LocalStorageKeys = {
	AuthToken: 'auth_token',
	RefreshToken: 'refresh_token',
	UserData: 'user_data',
	UserLocation: 'user_location',
	ListingDraft: 'sailboat_listing_draft',
	ModelDraft: 'sailboat_model_draft',
	ComparisonBoats: 'sailnexus_comparison_boats',
	ComparisonModels: 'sailnexus_comparison_models'
} as const;
