import {
	DollarSign,
	Ruler,
	Gauge,
	Anchor,
	Bed,
	TrendingDown,
} from '@lucide/svelte';
import type { BoatListing } from '$lib/types/boat';
import { getPricePerFoot } from '$lib/types/boat';
import { formatDealScore } from '$lib/utils/scoring/dealScore';

export type MetricHighlight = 'high' | 'low' | 'none';

export interface ComparisonMetric {
	key: string;
	label: string;
	format: (v: unknown) => string;
	highlight: MetricHighlight;
}

export interface MetricCategory {
	id: string;
	title: string;
	icon: typeof DollarSign;
	metrics: ComparisonMetric[];
}

const formatNumber = (v: unknown, suffix = ''): string => {
	if (typeof v === 'number' && v > 0) return `${v.toLocaleString()}${suffix}`;
	return 'N/A';
};
const formatDecimal = (v: unknown, decimals: number, suffix = ''): string => {
	if (typeof v === 'number' && v > 0) return `${v.toFixed(decimals)}${suffix}`;
	return 'N/A';
};
const formatString = (v: unknown): string => {
	if (typeof v === 'string' && v) return v;
	return 'N/A';
};

export const metricCategories: MetricCategory[] = [
	{
		id: 'basic',
		title: 'Price & Value',
		icon: DollarSign,
		metrics: [
			{ key: 'Price', label: 'Price', format: (v) => typeof v === 'number' && v ? `$${v.toLocaleString()}` : 'N/A', highlight: 'low' },
			{ key: 'PricePerFoot', label: 'Price per Foot', format: (v) => typeof v === 'number' && v > 0 ? `$${Math.round(v).toLocaleString()}` : 'N/A', highlight: 'low' },
			{ key: 'DealScore', label: 'Deal Score', format: (v) => typeof v === 'number' ? (formatDealScore(v) ?? 'N/A') : 'N/A', highlight: 'high' },
			{ key: 'DaysOnMarket', label: 'Days on Market', format: (v) => typeof v === 'number' && v ? `${v} days` : 'N/A', highlight: 'none' },
		]
	},
	{
		id: 'dimensions',
		title: 'Dimensions',
		icon: Ruler,
		metrics: [
			{ key: 'LengthOverall', label: 'Length (LOA)', format: (v) => typeof v === 'number' && v ? `${v}'` : 'N/A', highlight: 'high' },
			{ key: 'Beam', label: 'Beam', format: (v) => typeof v === 'number' && v ? `${v}'` : 'N/A', highlight: 'none' },
			{ key: 'Draft', label: 'Draft', format: (v) => typeof v === 'number' && v ? `${v}'` : 'N/A', highlight: 'none' },
			{ key: 'Displacement', label: 'Displacement', format: (v) => formatNumber(v, ' lbs'), highlight: 'none' },
			{ key: 'Ballast', label: 'Ballast', format: (v) => formatNumber(v, ' lbs'), highlight: 'none' },
		]
	},
	{
		id: 'engine',
		title: 'Engine & Systems',
		icon: Gauge,
		metrics: [
			{ key: 'EngineType', label: 'Engine Type', format: formatString, highlight: 'none' },
			{ key: 'EngineHP', label: 'Engine HP', format: (v) => typeof v === 'number' && v ? `${v} HP` : 'N/A', highlight: 'high' },
			{ key: 'EngineHours', label: 'Engine Hours', format: (v) => formatNumber(v, ' hrs'), highlight: 'low' },
			{ key: 'FuelCapacity', label: 'Fuel Capacity', format: (v) => typeof v === 'number' && v ? `${v} gal` : 'N/A', highlight: 'high' },
			{ key: 'WaterCapacity', label: 'Water Capacity', format: (v) => typeof v === 'number' && v ? `${v} gal` : 'N/A', highlight: 'high' },
			{ key: 'HoldingCapacity', label: 'Holding Tank', format: (v) => typeof v === 'number' && v ? `${v} gal` : 'N/A', highlight: 'none' },
		]
	},
	{
		id: 'construction',
		title: 'Construction & Rig',
		icon: Anchor,
		metrics: [
			{ key: 'HullMaterial', label: 'Hull Material', format: formatString, highlight: 'none' },
			{ key: 'RigType', label: 'Rig Type', format: formatString, highlight: 'none' },
			{ key: 'KeelType', label: 'Keel Type', format: formatString, highlight: 'none' },
			{ key: 'Condition', label: 'Condition', format: formatString, highlight: 'none' },
			{ key: 'Year', label: 'Year Built', format: (v) => typeof v === 'number' && v ? v.toString() : 'N/A', highlight: 'high' },
		]
	},
	{
		id: 'accommodations',
		title: 'Accommodations',
		icon: Bed,
		metrics: [
			{ key: 'Cabins', label: 'Cabins', format: (v) => typeof v === 'number' && v ? v.toString() : 'N/A', highlight: 'high' },
			{ key: 'Berths', label: 'Berths', format: (v) => typeof v === 'number' && v ? v.toString() : 'N/A', highlight: 'high' },
			{ key: 'Heads', label: 'Heads', format: (v) => typeof v === 'number' && v ? v.toString() : 'N/A', highlight: 'high' },
			{ key: 'Showers', label: 'Showers', format: (v) => typeof v === 'number' && v ? v.toString() : 'N/A', highlight: 'none' },
		]
	},
	{
		id: 'performance',
		title: 'Performance & Ratings',
		icon: TrendingDown,
		metrics: [
			{ key: 'SailArea', label: 'Sail Area', format: (v) => formatNumber(v, ' sq ft'), highlight: 'high' },
			{ key: 'ComfortRatio', label: 'Comfort Ratio', format: (v) => formatDecimal(v, 1), highlight: 'high' },
			{ key: 'CapsizeScreening', label: 'Capsize Screening', format: (v) => formatDecimal(v, 2), highlight: 'low' },
			{ key: 'HullSpeed', label: 'Hull Speed', format: (v) => formatDecimal(v, 1, ' kts'), highlight: 'high' },
		]
	},
];

function toCamelCase(key: string): string {
	return key.charAt(0).toLowerCase() + key.slice(1);
}

export function getMetricValue(boat: BoatListing, key: string): string | number | undefined {
	// Derived fields: use the same sources the per-boat summary card and
	// detail page read so the spec table never disagrees with the row above.
	if (key === 'PricePerFoot') {
		const direct = boat.dealAnalysis?.pricePerFoot ?? boat.pricePerFoot;
		if (typeof direct === 'number' && direct > 0) return direct;
		const computed = getPricePerFoot(boat.price, boat.lengthOverall);
		return computed > 0 ? computed : undefined;
	}
	if (key === 'DealScore') {
		const score = boat.dealAnalysis?.dealScore ?? boat.dealScore;
		return typeof score === 'number' ? score : undefined;
	}

	const record = boat as unknown as Record<string, unknown>;
	return (record[key] ?? record[toCamelCase(key)]) as string | number | undefined;
}

export function getBestValue(boats: BoatListing[], key: string, highlightType: MetricHighlight): number | string | null {
	if (highlightType === 'none') return null;
	if (boats.length < 2) return null;

	const values = boats
		.map(boat => getMetricValue(boat, key))
		.filter((v): v is number => typeof v === 'number' && v > 0);

	if (values.length < 2) return null;
	const allSame = values.every(v => v === values[0]);
	if (allSame) return null;

	return highlightType === 'high' ? Math.max(...values) : Math.min(...values);
}

export function isHighlighted(boats: BoatListing[], boat: BoatListing, key: string, highlightType: MetricHighlight): boolean {
	if (highlightType === 'none') return false;
	const value = getMetricValue(boat, key);
	const bestValue = getBestValue(boats, key, highlightType);
	return bestValue !== null && value === bestValue;
}

export function rowHasDiff(boats: BoatListing[], key: string): boolean {
	if (boats.length < 2) return false;
	const values = boats
		.map((b) => getMetricValue(b, key))
		.filter((v) => v !== undefined && v !== null && v !== '' && !(typeof v === 'number' && v === 0));
	if (values.length < 2) return false;
	const first = values[0];
	return values.some((v) => v !== first);
}

export function getBlueWaterScore(boat: BoatListing): number {
	if (typeof boat.blueWaterRating === 'number') return boat.blueWaterRating;
	if (boat.blueWaterRating && typeof boat.blueWaterRating === 'object') {
		return (boat.blueWaterRating as { OverallScore?: number; overall?: number }).OverallScore ||
			(boat.blueWaterRating as { overall?: number }).overall || 0;
	}
	return 0;
}

export function getStaggerDelay(index: number): number {
	return Math.min(index * 100, 500);
}
