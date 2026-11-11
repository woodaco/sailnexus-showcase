/**
 * Pure HTML builders for Leaflet divIcon contents.
 *
 * Extracted from LeafletMapView.svelte. These are pure functions — they
 * do NOT touch Leaflet handles. The coordinator still wraps the returned
 * HTML in `L.divIcon({ html, ... })`.
 */
import type { BoatListing } from '$lib/types/boat';
import type { ProcessedMarker } from '$lib/utils/coordinateJitter';
import { colorForPrice } from '../priceColor';

export type MarkerTier = 'premium' | 'featured' | 'bluewater' | 'standard';

export function getMarkerTier(boat: BoatListing): MarkerTier {
  if ((boat.dealScore ?? 0) > 8 || boat.price > 500000) return 'premium';
  if (boat.hasPriceReduction) return 'featured';
  if ((boat.comfortRatio ?? 0) > 30) return 'bluewater';
  return 'standard';
}

export function getMarkerSize(boat: BoatListing): number {
  const tier = getMarkerTier(boat);
  const baseSize = 28;
  switch (tier) {
    case 'premium': return baseSize + 8;
    case 'featured': return baseSize + 4;
    case 'bluewater': return baseSize + 2;
    default: return baseSize;
  }
}

/** Darken/lighten a hex color by `amount`. Pure. */
export function adjustColor(hex: string, amount: number): string {
  const num = parseInt(hex.replace('#', ''), 16);
  const r = Math.min(255, Math.max(0, (num >> 16) + amount));
  const g = Math.min(255, Math.max(0, ((num >> 8) & 0x00FF) + amount));
  const b = Math.min(255, Math.max(0, (num & 0x0000FF) + amount));
  return `#${(1 << 24 | r << 16 | g << 8 | b).toString(16).slice(1)}`;
}

export function buildBoatMarkerHtml(
  boat: BoatListing,
  isSelected: boolean
): { html: string; size: number } {
  const color = colorForPrice(boat.price);
  const tier = getMarkerTier(boat);
  const size = getMarkerSize(boat);
  const tierClass = tier !== 'standard' ? `marker-${tier}` : '';
  const selectedClass = isSelected ? 'selected' : '';

  const html = `
    <div class="boat-marker ${tierClass} ${selectedClass}" style="--marker-color: ${color};">
      <svg class="marker-icon" viewBox="0 0 32 32" width="${size}" height="${size}" xmlns="http://www.w3.org/2000/svg">
        <ellipse cx="16" cy="28" rx="10" ry="2" fill="${color}" opacity="0.3"/>
        <path d="M6 24 L10 28 L22 28 L26 24 L24 22 L8 22 Z" fill="${color}" stroke="white" stroke-width="0.8"/>
        <rect x="10" y="21" width="12" height="2" fill="${color}" opacity="0.8"/>
        <rect x="15" y="6" width="2" height="16" fill="white" opacity="0.9"/>
        <path d="M17 7 L17 20 L26 20 Q24 14, 17 7 Z" fill="white" stroke="${color}" stroke-width="0.5" opacity="0.95"/>
        <path d="M15 8 L15 18 L8 18 Q10 13, 15 8 Z" fill="white" stroke="${color}" stroke-width="0.5" opacity="0.9"/>
        <path d="M16 4 L16 7 L20 5.5 Z" fill="${color}"/>
      </svg>
      ${tier === 'featured' ? '<span class="price-drop-badge">-$</span>' : ''}
      ${tier === 'premium' ? '<div class="premium-ring"></div>' : ''}
    </div>
  `;
  return { html, size };
}

export function buildBoatPopupHtml(
  boat: BoatListing,
  formatPrice: (p: number) => string
): string {
  return `
    <div class="leaflet-boat-popup">
      ${boat.mainImageUrl ? `<img src="${boat.mainImageUrl}" alt="${boat.make} ${boat.model}" />` : ''}
      <div class="popup-content">
        <div class="boat-title">${boat.year || ''} ${boat.make || ''} ${boat.model || ''}</div>
        <div class="boat-price">${formatPrice(boat.price)}</div>
        <div class="boat-location">${boat.city || ''}${boat.country ? `, ${boat.country}` : ''}</div>
      </div>
    </div>
  `;
}

export function buildClusterIconHtml(
  count: number,
  avgPrice: number,
  formatPrice: (p: number) => string
): { html: string; size: number } {
  const color = colorForPrice(avgPrice);
  const size = Math.min(64, 36 + Math.sqrt(count) * 5);
  const countDisplay = count > 99 ? '99+' : count.toString();
  const html = `
    <div class="cluster-marker" style="width: ${size}px; height: ${size}px;">
      <div class="cluster-circle" style="background: ${color};">
        <span class="cluster-count">${countDisplay}</span>
      </div>
      <div class="cluster-ring pulse-ring"></div>
      <div class="cluster-tooltip">
        ${count} boats<br>
        Avg: ${formatPrice(avgPrice)}
      </div>
    </div>
  `;
  return { html, size };
}

export function buildLocationGroupMarkerHtml(
  pm: ProcessedMarker
): { html: string; size: number; locationName: string } {
  const count = pm.count || pm.boats?.length || 0;
  const avgPrice = pm.avgPrice || 0;
  const color = colorForPrice(avgPrice);
  const size = Math.min(64, 40 + Math.sqrt(count) * 4);
  const countDisplay = count > 99 ? '99+' : count.toString();
  const firstBoat = pm.boats?.[0];
  const locationName = firstBoat?.city || 'Location';

  const html = `
    <div class="location-group-marker" style="width: ${size}px; height: ${size}px;">
      <div class="location-group-icon" style="background: linear-gradient(135deg, ${color} 0%, ${adjustColor(color, -30)} 100%);">
        <svg class="pin-icon" viewBox="0 0 24 24" fill="white" width="16" height="16">
          <path d="M12 2C8.13 2 5 5.13 5 9c0 5.25 7 13 7 13s7-7.75 7-13c0-3.87-3.13-7-7-7zm0 9.5c-1.38 0-2.5-1.12-2.5-2.5s1.12-2.5 2.5-2.5 2.5 1.12 2.5 2.5-1.12 2.5-2.5 2.5z"/>
        </svg>
        <span class="location-count">${countDisplay}</span>
      </div>
      <div class="location-pulse-ring"></div>
      <div class="location-tooltip">
        <strong>${locationName}</strong><br>
        ${count} boats here<br>
        <span class="tap-hint">Click to see list</span>
      </div>
    </div>
  `;
  return { html, size, locationName };
}
