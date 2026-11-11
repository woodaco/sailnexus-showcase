/**
 * Single source of truth for globe price-band → color mapping.
 *
 * Both the map markers (LeafletMapView) and the location boat list
 * (LocationBoatList) consume this. Any future legend should render
 * directly from `PRICE_BANDS`.
 */

export interface PriceBand {
  /** Inclusive lower bound of the band, in USD. */
  readonly min: number;
  /** Exclusive upper bound of the band, in USD. `null` means open-ended. */
  readonly max: number | null;
  /** Hex color used for markers and indicators in this band. */
  readonly color: string;
  /** Human-readable label for legends/tooltips. */
  readonly label: string;
}

export const PRICE_BANDS: ReadonlyArray<PriceBand> = [
  { min: 0,      max: 50000,  color: '#00ff88', label: 'Under $50k' },
  { min: 50000,  max: 200000, color: '#00aaff', label: '$50k–$200k' },
  { min: 200000, max: 500000, color: '#ffaa00', label: '$200k–$500k' },
  { min: 500000, max: null,   color: '#ff4444', label: '$500k+' },
];

/** Fallback color for missing/invalid prices — matches the top band so
 * unknown boats still render visibly on the dark globe. */
const FALLBACK_COLOR = PRICE_BANDS[PRICE_BANDS.length - 1].color;

/**
 * Returns the hex color for a given price by looking up the matching
 * price band. `null`/`NaN` prices fall back to the top band color.
 */
export function colorForPrice(price: number | null): string {
  if (price === null || !Number.isFinite(price)) return FALLBACK_COLOR;
  for (const band of PRICE_BANDS) {
    if (price >= band.min && (band.max === null || price < band.max)) {
      return band.color;
    }
  }
  return FALLBACK_COLOR;
}
