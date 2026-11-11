// Shared formatting + classification helpers for the Market Intelligence
// dashboard sections. Kept as plain functions so each section component can
// import only what it uses without duplicating logic.

import { TrendingUp, TrendingDown, Minus, type Icon } from '@lucide/svelte';

export const formatPrice = (value: number | undefined): string => {
	if (!value) return 'N/A';
	return new Intl.NumberFormat('en-US', {
		style: 'currency',
		currency: 'USD',
		maximumFractionDigits: 0
	}).format(value);
};

export const formatPercent = (value: number | undefined): string => {
	if (value == null) return 'N/A';
	return `${value.toFixed(1)}%`;
};

export const getTrendIcon = (trend: string | undefined): typeof Icon => {
	if (!trend) return Minus;
	const lower = trend.toLowerCase();
	if (lower.includes('up') || lower.includes('increas') || lower.includes('rising') || lower.includes('growing')) {
		return TrendingUp;
	}
	if (lower.includes('down') || lower.includes('decreas') || lower.includes('falling') || lower.includes('declining')) {
		return TrendingDown;
	}
	return Minus;
};

export const getTrendColor = (trend: string | undefined): string => {
	if (!trend) return 'text-gray-500';
	const lower = trend.toLowerCase();
	if (lower.includes('up') || lower.includes('increas') || lower.includes('rising') || lower.includes('growing')) {
		return 'text-green-600';
	}
	if (lower.includes('down') || lower.includes('decreas') || lower.includes('falling') || lower.includes('declining')) {
		return 'text-red-600';
	}
	return 'text-gray-500';
};

export const getDemandBadgeVariant = (
	level: string | undefined
): 'default' | 'secondary' | 'destructive' | 'outline' => {
	if (!level) return 'outline';
	const lower = level.toLowerCase();
	if (lower.includes('high') || lower.includes('strong')) return 'default';
	if (lower.includes('medium') || lower.includes('moderate')) return 'secondary';
	if (lower.includes('low') || lower.includes('weak')) return 'destructive';
	return 'outline';
};

export const getPositionBadgeVariant = (
	position: string | undefined
): 'default' | 'secondary' | 'destructive' | 'outline' => {
	if (!position) return 'outline';
	const lower = position.toLowerCase();
	if (lower === 'leader') return 'default';
	if (lower === 'challenger') return 'secondary';
	return 'outline';
};
