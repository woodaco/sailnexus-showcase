// Utility functions for boat-related formatting and calculations

// Derives the localized symbol for a currency code (e.g. '€' for 'EUR') so the
// compact formatter can prefix prices without hardcoding the USD '$'.
export function getCurrencySymbol(currency = 'USD'): string {
  const part = new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency,
  }).formatToParts(0).find((p) => p.type === 'currency');
  return part?.value ?? currency;
}

export function formatPrice(price: number | undefined | null, currency = 'USD'): string {
  if (price == null || price === 0) return 'Price on request';
  return new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency,
    minimumFractionDigits: 0,
    maximumFractionDigits: 0,
  }).format(price);
}

export function formatLength(length: number | undefined | null): string {
  if (length == null) return 'N/A';
  return `${length.toFixed(1)} ft`;
}

export function formatWeight(weight: number | undefined | null): string {
  if (weight == null) return 'N/A';
  return `${weight.toLocaleString()} lbs`;
}

export function getBoatAge(year: number | undefined | null): number | undefined {
  if (year == null) return undefined;
  return new Date().getFullYear() - year;
}

export function getPricePerFoot(price: number, length: number): number {
  if (!price || !length) return 0;
  return Math.round(price / length);
}

export function getRatingColor(rating: number | undefined): string {
  if (rating == null) return 'bg-gray-100';
  if (rating >= 8) return 'bg-green-100 text-green-800';
  if (rating >= 6) return 'bg-yellow-100 text-yellow-800';
  if (rating >= 4) return 'bg-orange-100 text-orange-800';
  return 'bg-red-100 text-red-800';
}

export function getRatingLabel(rating: number | undefined): string {
  if (rating == null) return 'Unrated';
  if (rating >= 8) return 'Excellent';
  if (rating >= 6) return 'Good';
  if (rating >= 4) return 'Fair';
  return 'Poor';
}

export function formatDisplacement(displacement: number | undefined | null): string {
  if (displacement == null) return 'N/A';
  return `${displacement.toLocaleString()} lbs`;
}

export function formatSailArea(sailArea: number | undefined | null): string {
  if (sailArea == null) return 'N/A';
  return `${sailArea.toLocaleString()} sq ft`;
}

export function formatDraft(draft: number | undefined | null): string {
  if (draft == null) return 'N/A';
  return `${draft.toFixed(1)} ft`;
}

export function formatBeam(beam: number | undefined | null): string {
  if (beam == null) return 'N/A';
  return `${beam.toFixed(1)} ft`;
}

export function formatPriceCompact(price: number | null | undefined, currency = 'USD'): string {
    if (price == null) return 'N/A';
    const symbol = getCurrencySymbol(currency);
    if (price >= 1000000) return `${symbol}${(price / 1000000).toFixed(1)}M`;
    if (price >= 1000) return `${symbol}${(price / 1000).toFixed(0)}K`;
    // Whole-dollar rendering for sub-thousand prices — toLocaleString() faithfully
    // preserves fractional cents on values like 769.231 ($/ft from Price/LOA) and
    // ships "$769.231/ft" to the UI. Round before formatting.
    return `${symbol}${Math.round(price).toLocaleString()}`;
}

export function formatCurrency(amount: number | null | undefined, currency: string = 'USD'): string {
    if (amount == null) return 'N/A';
    return new Intl.NumberFormat('en-US', { style: 'currency', currency }).format(amount);
}