import { RecommendationSortBy, type RecommendationFilters } from '$lib/types/recommendations';

export const popularMakes = [
	'Catalina',
	'Hunter',
	'Beneteau',
	'Jeanneau',
	'Pearson',
	'Island Packet',
	'Tartan',
	'Sabre',
	'Bavaria',
	'Sunfish',
	'Laser',
	'Hobie',
];

export const boatTypes = [
	'Sailboat',
	'Cruising',
	'Racing',
	'Blue Water',
	'Coastal',
	'Daysailer',
	'Catamaran',
	'Trimaran',
];

export const usStates = [
	'AL', 'AK', 'AZ', 'AR', 'CA', 'CO', 'CT', 'DE', 'FL', 'GA',
	'HI', 'ID', 'IL', 'IN', 'IA', 'KS', 'KY', 'LA', 'ME', 'MD',
	'MA', 'MI', 'MN', 'MS', 'MO', 'MT', 'NE', 'NV', 'NH', 'NJ',
	'NM', 'NY', 'NC', 'ND', 'OH', 'OK', 'OR', 'PA', 'RI', 'SC',
	'SD', 'TN', 'TX', 'UT', 'VT', 'VA', 'WA', 'WV', 'WI', 'WY',
];

export const sortOptions = [
	{ value: RecommendationSortBy.RECOMMENDATION_SCORE, label: 'Best Match' },
	{ value: RecommendationSortBy.PRICE_LOW, label: 'Price: Low to High' },
	{ value: RecommendationSortBy.PRICE_HIGH, label: 'Price: High to Low' },
	{ value: RecommendationSortBy.YEAR_NEW, label: 'Year: Newest First' },
	{ value: RecommendationSortBy.YEAR_OLD, label: 'Year: Oldest First' },
	{ value: RecommendationSortBy.LENGTH, label: 'Length' },
	{ value: RecommendationSortBy.DAYS_ON_MARKET, label: 'Recently Listed' },
	{ value: RecommendationSortBy.DEAL_SCORE, label: 'Best Deals' },
];

export function emptyRecommendationFilters(): RecommendationFilters {
	return {
		minPrice: null,
		maxPrice: null,
		location: '',
		state: '',
		maxDistance: 500,
		boatTypes: [],
		makes: [],
		minYear: null,
		maxYear: null,
		minLength: null,
		maxLength: null,
		count: 20,
		sortBy: RecommendationSortBy.RECOMMENDATION_SCORE,
		includeSeasonalDeals: false,
		onlyHighRated: false,
		maxTravelCost: null,
	};
}
