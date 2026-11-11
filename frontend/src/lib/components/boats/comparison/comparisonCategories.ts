import {
  Sailboat,
  DollarSign,
  Ruler,
  Users,
  Star,
  Wind,
  BarChart3
} from '@lucide/svelte';
import type { BoatListing } from '$lib/types/boat';
import { formatPrice, formatLength, formatWeight } from '$lib/types/boat';

export interface ComparisonField {
  label: string;
  getValue: (boat: BoatListing) => string | number | undefined;
  format?: (value: string | number) => string | number;
  highlight?: 'highest' | 'lowest' | 'best';
  showTrend?: boolean;
  showRating?: boolean;
  tooltip?: string;
}

export interface ComparisonCategory {
  label: string;
  icon: typeof Sailboat;
  fields: ComparisonField[];
}

export function buildComparisonCategories(showAdvanced: boolean): ComparisonCategory[] {
  const baseCategories: ComparisonCategory[] = [
    {
      label: 'Overview',
      icon: Sailboat,
      fields: [
        {
          label: 'Make & Model',
          getValue: (boat) => `${boat.make} ${boat.model}`,
          format: (value) => value || 'N/A'
        },
        {
          label: 'Year Built',
          getValue: (boat) => boat.year,
          highlight: 'highest'
        },
        {
          label: 'Age',
          getValue: (boat) => boat.year ? new Date().getFullYear() - boat.year : undefined,
          format: (value) => value ? `${value} years old` : 'N/A',
          highlight: 'lowest'
        },
        {
          label: 'Location',
          getValue: (boat) => boat.city && boat.state ? `${boat.city}, ${boat.state}` : 'N/A',
          format: (value) => value || 'N/A'
        }
      ]
    },
    {
      label: 'Pricing & Value',
      icon: DollarSign,
      fields: [
        {
          label: 'Price',
          getValue: (boat) => boat.price,
          format: (value) => value ? formatPrice(Number(value)) : 'N/A',
          highlight: 'lowest',
          showTrend: true
        },
        {
          label: 'Price per Foot',
          getValue: (boat) => boat.price && boat.lengthOverall ? boat.price / boat.lengthOverall : undefined,
          format: (value) => value ? formatPrice(Number(value)) + '/ft' : 'N/A',
          highlight: 'lowest',
          showTrend: true
        },
        {
          label: 'Deal Score',
          getValue: (boat) => boat.dealScore ?? undefined,
          format: (value) => value ? `${Math.round(Number(value))}/100` : 'N/A',
          highlight: 'highest'
        }
      ]
    },
    {
      label: 'Dimensions & Performance',
      icon: Ruler,
      fields: [
        {
          label: 'Length Overall (LOA)',
          getValue: (boat) => boat.lengthOverall,
          format: (value) => value ? formatLength(Number(value)) : 'N/A',
          highlight: 'highest'
        },
        {
          label: 'Beam Width',
          getValue: (boat) => boat.beam,
          format: (value) => value ? formatLength(Number(value)) : 'N/A'
        },
        {
          label: 'Draft',
          getValue: (boat) => boat.draft,
          format: (value) => value ? formatLength(Number(value)) : 'N/A',
          highlight: 'lowest'
        },
        {
          label: 'Displacement',
          getValue: (boat) => boat.displacement,
          format: (value) => value ? formatWeight(Number(value)) : 'N/A'
        },
        {
          label: 'Sail Area',
          getValue: (boat) => boat.sailArea,
          format: (value) => value ? `${value} sq.ft` : 'N/A'
        },
        {
          label: 'Ballast Ratio',
          getValue: (boat) => boat.capsizeScreening,
          format: (value) => value ? `${Number(value).toFixed(1)}` : 'N/A'
        }
      ]
    },
    {
      label: 'Accommodations',
      icon: Users,
      fields: [
        { label: 'Berths', getValue: (boat) => boat.berths, highlight: 'highest' },
        { label: 'Cabins', getValue: (boat) => boat.cabins, highlight: 'highest' },
        { label: 'Heads', getValue: (boat) => boat.heads, highlight: 'highest' },
        { label: 'Showers', getValue: (boat) => boat.showers, highlight: 'highest' },
        {
          label: 'Water Capacity',
          getValue: (boat) => boat.waterCapacity,
          format: (value) => value ? `${value} gal` : 'N/A'
        },
        {
          label: 'Fuel Capacity',
          getValue: (boat) => boat.fuelCapacity,
          format: (value) => value ? `${value} gal` : 'N/A'
        }
      ]
    },
    {
      label: 'Ratings & Performance',
      icon: Star,
      fields: [
        {
          label: 'Blue Water Rating',
          getValue: (boat) => typeof boat.blueWaterRating === 'object' ? boat.blueWaterRating?.overall : boat.blueWaterRating,
          format: (value) => value ? `${Number(value).toFixed(1)}/10` : 'N/A',
          highlight: 'highest',
          showRating: true
        },
        {
          label: 'Comfort Rating',
          getValue: (boat) => boat.motionComfort,
          format: (value) => value ? `${Number(value).toFixed(1)}/10` : 'N/A',
          highlight: 'highest',
          showRating: true
        },
        {
          label: 'Condition Score',
          getValue: (boat) => boat.dealScore ?? undefined,
          format: (value) => value ? `${Math.round(Number(value))}/100` : 'N/A',
          highlight: 'highest',
          showRating: true
        },
        {
          label: 'Speed Potential',
          getValue: (boat) => typeof boat.blueWaterRating === 'object' ? boat.blueWaterRating?.handlingScore || 0 : 0,
          format: (value) => value ? `${Number(value).toFixed(1)}/10` : 'N/A',
          highlight: 'highest'
        },
        {
          label: 'Stability',
          getValue: (boat) => typeof boat.blueWaterRating === 'object' ? boat.blueWaterRating?.stability || 0 : 0,
          format: (value) => value ? `${Number(value).toFixed(1)}/10` : 'N/A',
          highlight: 'highest'
        }
      ]
    },
    {
      label: 'Design & Construction',
      icon: Wind,
      fields: [
        { label: 'Rig Type', getValue: (boat) => boat.rigType || 'N/A' },
        { label: 'Keel Type', getValue: (boat) => boat.keelType || 'N/A' },
        { label: 'Hull Material', getValue: (boat) => boat.hullMaterial || 'N/A' },
        { label: 'Designer', getValue: (boat) => boat.designer || 'N/A' },
        { label: 'Builder', getValue: (boat) => boat.builder || 'N/A' },
        { label: 'Category', getValue: (boat) => boat.category || 'N/A' }
      ]
    }
  ];

  if (showAdvanced) {
    baseCategories.push({
      label: 'Advanced Analysis',
      icon: BarChart3,
      fields: [
        {
          label: 'Comfort Index',
          getValue: (boat) => boat.motionComfort,
          format: (value) => value ? `${Number(value).toFixed(1)}/10` : 'N/A',
          highlight: 'highest'
        },
        {
          label: 'Motion Comfort',
          getValue: (boat) => boat.motionComfort,
          format: (value) => value ? `${Number(value).toFixed(1)}/10` : 'N/A',
          highlight: 'highest'
        },
        {
          label: 'Build Quality',
          getValue: (boat) => boat.dealScore ?? undefined,
          format: (value) => value ? `${Math.round(Number(value))}/100` : 'N/A',
          highlight: 'highest'
        },
        {
          label: 'Maintenance',
          getValue: (boat) => boat.dealScore ?? undefined,
          format: (value) => value ? `${Math.round(Number(value))}/100` : 'N/A',
          highlight: 'highest'
        }
      ]
    });
  }

  return baseCategories;
}

function getHighlightedValue(field: ComparisonField, boats: BoatListing[]): number | null {
  if (!field.highlight) return null;
  const values = boats
    .map((boat) => field.getValue(boat))
    .filter((value) => value !== undefined && value !== null)
    .map((value) => (typeof value === 'string' ? parseFloat(value) || 0 : (value as number)));
  if (values.length === 0) return null;
  switch (field.highlight) {
    case 'highest': return Math.max(...values);
    case 'lowest': return Math.min(...values);
    case 'best': return Math.max(...values);
    default: return null;
  }
}

export function isHighlighted(field: ComparisonField, boat: BoatListing, boats: BoatListing[]): boolean {
  const highlightValue = getHighlightedValue(field, boats);
  if (highlightValue === null) return false;
  const boatValue = field.getValue(boat);
  if (boatValue === undefined || boatValue === null) return false;
  const numericValue = typeof boatValue === 'string' ? parseFloat(boatValue) || 0 : (boatValue as number);
  return Math.abs(numericValue - highlightValue) < 0.001;
}

export function getWinner(boats: BoatListing[]): { boat: BoatListing; reason: string } | null {
  if (boats.length === 0) return null;

  const scores = boats.map((boat) => {
    let score = 0;
    const reasons: string[] = [];

    if (boat.price && boat.lengthOverall) {
      const pricePerFoot = boat.price / boat.lengthOverall;
      const avgPricePerFoot =
        boats
          .filter((b) => b.price && b.lengthOverall)
          .reduce((sum, b) => sum + b.price! / b.lengthOverall!, 0) / boats.length;

      if (pricePerFoot < avgPricePerFoot) {
        score += 2;
        reasons.push('Best value');
      }
    }

    const blueWater =
      typeof boat.blueWaterRating === 'object'
        ? boat.blueWaterRating?.overall || 0
        : boat.blueWaterRating || 0;
    const comfort = boat.motionComfort || 0;
    const condition = boat.dealScore || 0;

    score += ((blueWater + comfort + condition) / 30) * 3;

    if (blueWater >= 8) reasons.push('Excellent blue water rating');
    if (comfort >= 8) reasons.push('High comfort rating');
    if (condition >= 8) reasons.push('Excellent condition');

    if (boat.year && boat.year > new Date().getFullYear() - 10) {
      score += 0.5;
      reasons.push('Recent model');
    }

    return { boat, score, reasons };
  });

  const winner = scores.sort((a, b) => b.score - a.score)[0];
  return winner ? { boat: winner.boat, reason: winner.reasons[0] || 'Best overall' } : null;
}
