import {
	Ruler,
	Gauge,
	Wind,
	Anchor,
	Sailboat,
	DollarSign,
	Bed,
	Fuel,
} from '@lucide/svelte';
import type { Boat } from '$lib/types/boat';
import { formatPrice } from '$lib/types/boat';

export interface ComparisonField {
	label: string;
	getValue: (boat: Boat) => string | number | undefined | null;
	format?: (value: string | number) => string | number;
	highlight?: 'highest' | 'lowest' | 'none';
	tooltip?: string;
	unit?: string;
}

export interface ComparisonCategory {
	id: string;
	label: string;
	icon: typeof Sailboat;
	fields: ComparisonField[];
}

export function getComparisonCategories(): ComparisonCategory[] {
	return [
		{
			id: 'overview',
			label: 'Overview',
			icon: Sailboat,
			fields: [
				{
					label: 'Make / Model',
					getValue: (boat) => `${boat.make || ''} ${boat.model || ''}`.trim(),
					format: (v) => v || 'N/A',
					highlight: 'none',
				},
				{
					label: 'Designer',
					getValue: (boat) => boat.designer || boat.designerFull,
					format: (v) => v || 'N/A',
					highlight: 'none',
				},
				{
					label: 'Builder',
					getValue: (boat) => boat.builder,
					format: (v) => v || 'N/A',
					highlight: 'none',
				},
				{
					label: 'Production Years',
					getValue: (boat) => {
						if (!boat.yearIntroduced && !boat.yearDiscontinued) return undefined;
						const start = boat.yearIntroduced || '?';
						const end = boat.yearDiscontinued || 'present';
						return `${start} - ${end}`;
					},
					format: (v) => v || 'N/A',
					highlight: 'none',
				},
				{
					label: 'Units Built',
					getValue: (boat) => boat.unitsBuilt,
					format: (v) => (typeof v === 'number' ? v.toLocaleString() : 'N/A'),
					highlight: 'highest',
				},
			],
		},
		{
			id: 'dimensions',
			label: 'Dimensions',
			icon: Ruler,
			fields: [
				{
					label: 'Length Overall',
					getValue: (boat) => boat.lengthOverall,
					format: (v) => (typeof v === 'number' ? `${v}'` : 'N/A'),
					highlight: 'highest',
					unit: 'ft',
				},
				{
					label: 'Length Waterline',
					getValue: (boat) => boat.lengthWaterline,
					format: (v) => (typeof v === 'number' ? `${v}'` : 'N/A'),
					highlight: 'highest',
					unit: 'ft',
				},
				{
					label: 'Beam',
					getValue: (boat) => boat.beam,
					format: (v) => (typeof v === 'number' ? `${v}'` : 'N/A'),
					highlight: 'none',
					unit: 'ft',
				},
				{
					label: 'Draft (Min)',
					getValue: (boat) => boat.draftMinimum ?? boat.draft,
					format: (v) => (typeof v === 'number' ? `${v}'` : 'N/A'),
					highlight: 'lowest',
					unit: 'ft',
				},
				{
					label: 'Draft (Max)',
					getValue: (boat) => boat.draftMaximum ?? boat.draft,
					format: (v) => (typeof v === 'number' ? `${v}'` : 'N/A'),
					highlight: 'none',
					unit: 'ft',
				},
				{
					label: 'Displacement',
					getValue: (boat) => boat.displacement,
					format: (v) => (typeof v === 'number' ? `${v.toLocaleString()} lbs` : 'N/A'),
					highlight: 'none',
					unit: 'lbs',
				},
				{
					label: 'Ballast',
					getValue: (boat) => boat.ballast,
					format: (v) => (typeof v === 'number' ? `${v.toLocaleString()} lbs` : 'N/A'),
					highlight: 'none',
					unit: 'lbs',
				},
			],
		},
		{
			id: 'performance',
			label: 'Performance',
			icon: Gauge,
			fields: [
				{
					label: 'Comfort Ratio',
					getValue: (boat) => boat.comfortRatio,
					format: (v) => (typeof v === 'number' ? v.toFixed(1) : 'N/A'),
					highlight: 'highest',
					tooltip: 'Higher is more comfortable. >30 is considered very comfortable.',
				},
				{
					label: 'Capsize Screening',
					getValue: (boat) => boat.capsizeScreeningFormula,
					format: (v) => (typeof v === 'number' ? v.toFixed(2) : 'N/A'),
					highlight: 'lowest',
					tooltip: 'Lower is safer. <2.0 is considered suitable for offshore.',
				},
				{
					label: 'SA/Disp Ratio',
					getValue: (boat) => boat.sailAreaDisplacementRatio,
					format: (v) => (typeof v === 'number' ? v.toFixed(2) : 'N/A'),
					highlight: 'highest',
					tooltip: 'Higher means faster in light air. 16-20 is typical.',
				},
				{
					label: 'Disp/Length Ratio',
					getValue: (boat) => boat.displacementLengthRatio,
					format: (v) => (typeof v === 'number' ? v.toFixed(0) : 'N/A'),
					highlight: 'none',
					tooltip: '<200 = light, 200-300 = moderate, >300 = heavy displacement.',
				},
				{
					label: 'Hull Speed',
					getValue: (boat) => boat.hullSpeed,
					format: (v) => (typeof v === 'number' ? `${v.toFixed(1)} kts` : 'N/A'),
					highlight: 'highest',
					tooltip: 'Theoretical maximum speed under displacement sailing.',
				},
			],
		},
		{
			id: 'sailplan',
			label: 'Sail Plan',
			icon: Wind,
			fields: [
				{
					label: 'Total Sail Area',
					getValue: (boat) => boat.sailAreaTotal ?? boat.sailArea,
					format: (v) => (typeof v === 'number' ? `${v.toLocaleString()} sq ft` : 'N/A'),
					highlight: 'highest',
					unit: 'sq ft',
				},
				{
					label: 'Main Sail Area',
					getValue: (boat) => boat.sailAreaMain,
					format: (v) => (typeof v === 'number' ? `${v.toLocaleString()} sq ft` : 'N/A'),
					highlight: 'none',
					unit: 'sq ft',
				},
				{
					label: 'Jib Area',
					getValue: (boat) => boat.sailAreaJib,
					format: (v) => (typeof v === 'number' ? `${v.toLocaleString()} sq ft` : 'N/A'),
					highlight: 'none',
					unit: 'sq ft',
				},
				{
					label: 'Mast Height',
					getValue: (boat) => boat.mastHeight,
					format: (v) => (typeof v === 'number' ? `${v}'` : 'N/A'),
					highlight: 'none',
					unit: 'ft',
				},
				{
					label: 'Rigging Type',
					getValue: (boat) => boat.riggingTypeDetailed ?? boat.rigType,
					format: (v) => v || 'N/A',
					highlight: 'none',
				},
			],
		},
		{
			id: 'construction',
			label: 'Construction',
			icon: Anchor,
			fields: [
				{
					label: 'Hull Type',
					getValue: (boat) => boat.hullTypeDetailed ?? boat.hullType,
					format: (v) => v || 'N/A',
					highlight: 'none',
				},
				{
					label: 'Hull Material',
					getValue: (boat) => boat.hullMaterial,
					format: (v) => v || 'N/A',
					highlight: 'none',
				},
				{
					label: 'Keel Type',
					getValue: (boat) => boat.keelType,
					format: (v) => v || 'N/A',
					highlight: 'none',
				},
				{
					label: 'Keel Options',
					getValue: (boat) => boat.keelOptions,
					format: (v) => v || 'N/A',
					highlight: 'none',
				},
			],
		},
		{
			id: 'accommodations',
			label: 'Accommodations',
			icon: Bed,
			fields: [
				{
					label: 'Cabins',
					getValue: (boat) => boat.cabins,
					format: (v) => (typeof v === 'number' ? v.toString() : 'N/A'),
					highlight: 'highest',
				},
				{
					label: 'Berths',
					getValue: (boat) => boat.berths,
					format: (v) => (typeof v === 'number' ? v.toString() : 'N/A'),
					highlight: 'highest',
				},
				{
					label: 'Heads',
					getValue: (boat) => boat.heads,
					format: (v) => (typeof v === 'number' ? v.toString() : 'N/A'),
					highlight: 'highest',
				},
				{
					label: 'Showers',
					getValue: (boat) => boat.showers,
					format: (v) => (typeof v === 'number' ? v.toString() : 'N/A'),
					highlight: 'highest',
				},
				{
					label: 'Headroom',
					getValue: (boat) => {
						const record = boat as unknown as Record<string, unknown>;
						return (record['headroom'] ?? record['Headroom']) as number | undefined;
					},
					format: (v) => (typeof v === 'number' ? `${v}'` : 'N/A'),
					highlight: 'highest',
					unit: 'ft',
				},
			],
		},
		{
			id: 'engine',
			label: 'Engine & Tanks',
			icon: Fuel,
			fields: [
				{
					label: 'Standard Engine',
					getValue: (boat) => boat.engineStandard ?? boat.engine,
					format: (v) => v || 'N/A',
					highlight: 'none',
				},
				{
					label: 'Engine HP',
					getValue: (boat) => boat.engineHorsepowerStandard ?? boat.engineHP,
					format: (v) => (typeof v === 'number' ? `${v} HP` : 'N/A'),
					highlight: 'highest',
				},
				{
					label: 'Fuel Capacity',
					getValue: (boat) => boat.fuelCapacity,
					format: (v) => (typeof v === 'number' ? `${v} gal` : 'N/A'),
					highlight: 'highest',
					unit: 'gal',
				},
				{
					label: 'Water Capacity',
					getValue: (boat) => boat.waterCapacity,
					format: (v) => (typeof v === 'number' ? `${v} gal` : 'N/A'),
					highlight: 'highest',
					unit: 'gal',
				},
				{
					label: 'Holding Tank',
					getValue: (boat) => boat.holdingCapacity,
					format: (v) => (typeof v === 'number' ? `${v} gal` : 'N/A'),
					highlight: 'none',
					unit: 'gal',
				},
			],
		},
		{
			id: 'market',
			label: 'Market',
			icon: DollarSign,
			fields: [
				{
					label: 'Listing Count',
					getValue: (boat) => boat.listingCount,
					format: (v) => (typeof v === 'number' ? v.toLocaleString() : 'N/A'),
					highlight: 'highest',
				},
				{
					label: 'Avg Listing Price',
					getValue: (boat) => boat.averageListingPrice,
					format: (v) => (typeof v === 'number' ? formatPrice(v) : 'N/A'),
					highlight: 'lowest',
				},
				{
					label: 'Median Listing Price',
					getValue: (boat) => boat.medianListingPrice,
					format: (v) => (typeof v === 'number' ? formatPrice(v) : 'N/A'),
					highlight: 'lowest',
				},
			],
		},
	];
}

export function getHighlightedValue(
	field: ComparisonField,
	boats: Boat[],
): number | null {
	if (!field.highlight || field.highlight === 'none') return null;

	const values = boats
		.map((boat) => field.getValue(boat))
		.filter((v): v is number => typeof v === 'number' && Number.isFinite(v));

	if (values.length < 2) return null;
	const allSame = values.every((v) => v === values[0]);
	if (allSame) return null;

	return field.highlight === 'highest' ? Math.max(...values) : Math.min(...values);
}

export function isFieldHighlighted(
	field: ComparisonField,
	boat: Boat,
	boats: Boat[],
): boolean {
	const bestValue = getHighlightedValue(field, boats);
	if (bestValue === null) return false;
	const value = field.getValue(boat);
	if (typeof value !== 'number') return false;
	return Math.abs(value - bestValue) < 0.001;
}
