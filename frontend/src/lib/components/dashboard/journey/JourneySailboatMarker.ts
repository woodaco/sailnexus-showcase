/**
 * Thin Leaflet helper that wires the SVG sailboat into an L.Marker and exposes
 * smooth animated movement via GSAP. Kept framework-free so the same helper
 * can drive both the hero globe and any thread-scoped mini-globe.
 *
 * Usage:
 *   import { createSailboatMarker } from './JourneySailboatMarker';
 *   const handle = createSailboatMarker(map, L, { lat: 38.97, lng: -76.49 });
 *   await handle.animateTo({ lat: 37.80, lng: -122.27 }, bearingDegrees, 1200);
 */

import type { default as LeafletNs, LatLngLiteral, Map as LeafletMap, Marker } from 'leaflet';
import { gsap } from 'gsap';
import { SAILBOAT_HTML_TEMPLATE } from './AnimatedSailboat.svelte';
import { flightArcPosition } from './journeyGeoUtils';

export type MarkerMode = 'sail' | 'fly';

/**
 * Inline plane SVG used when the current leg is a flight (inland waypoint on
 * either end). Styled to feel like a cousin to the sailboat — ocean blues
 * with a subtle altitude glow — so the morph between modes feels natural.
 */
export const PLANE_SVG_TEMPLATE = /* html */ `
<div class="boat-wrapper" style="
  width: 72px; height: 72px;
  transform-origin: 50% 50%;
  transition: transform 200ms ease-out, filter 400ms ease;
  filter: drop-shadow(0 6px 14px rgba(251, 191, 36, 0.45)) drop-shadow(0 0 18px rgba(253, 224, 71, 0.35));
">
  <svg viewBox="-36 -36 72 72" xmlns="http://www.w3.org/2000/svg" style="width: 100%; height: 100%; overflow: visible;">
    <!-- Contrail glow behind fuselage -->
    <ellipse cx="-12" cy="0" rx="22" ry="2" fill="url(#planeTrail)" opacity="0.7"/>
    <defs>
      <linearGradient id="planeTrail" x1="0%" y1="0%" x2="100%" y2="0%">
        <stop offset="0%" stop-color="#fef3c7" stop-opacity="0"/>
        <stop offset="100%" stop-color="#fbbf24" stop-opacity="0.9"/>
      </linearGradient>
      <linearGradient id="planeBody" x1="0%" y1="0%" x2="0%" y2="100%">
        <stop offset="0%" stop-color="#fde68a"/>
        <stop offset="100%" stop-color="#d97706"/>
      </linearGradient>
    </defs>
    <!-- Fuselage — a stretched ellipse with a pointed nose -->
    <path d="M -20 0 Q -15 -3 18 -2 L 24 0 L 18 2 Q -15 3 -20 0 Z" fill="url(#planeBody)" stroke="#92400e" stroke-width="0.6"/>
    <!-- Wings — main delta swept back -->
    <path d="M -2 -1 L -14 -15 L -6 -15 L 6 -1 Z" fill="#f59e0b" stroke="#92400e" stroke-width="0.5"/>
    <path d="M -2 1 L -14 15 L -6 15 L 6 1 Z" fill="#f59e0b" stroke="#92400e" stroke-width="0.5"/>
    <!-- Tail fin -->
    <path d="M -18 -1 L -22 -7 L -19 -7 L -16 -1 Z" fill="#f59e0b" stroke="#92400e" stroke-width="0.5"/>
    <!-- Cockpit glint -->
    <circle cx="16" cy="0" r="1.2" fill="#fef3c7"/>
  </svg>
</div>
`;

export interface AnimateToOptions {
  /**
   * When 'arc', the marker follows the parabolic flight arc between
   * {@link AnimateToOptions.from} and `latlng`, sampling position and bearing
   * each frame. The `bearing` parameter is ignored in this mode (bearing is
   * derived from the arc tangent). Requires `from` to be set.
   * When 'linear' (default), lerps lat/lng and bearing linearly.
   */
  path?: 'linear' | 'arc';
  /** Starting lat/lng. Required for 'arc' path; ignored for 'linear'. */
  from?: LatLngLiteral;
  /**
   * For arc path only: fraction of the arc already traversed. 0 = start at
   * `from`, 0.5 = start at arc midpoint, etc. Used for partial-leg resume
   * after a pause/scrub so the tween covers only the remainder of the arc.
   */
  startT?: number;
}

export interface SailboatMarkerHandle {
  marker: Marker;
  setPositionImmediate(latlng: LatLngLiteral, bearing: number): void;
  animateTo(
    latlng: LatLngLiteral,
    bearing: number,
    durationMs: number,
    options?: AnimateToOptions
  ): Promise<void>;
  /** Swap between sail and fly visuals. Safe to call every frame; only runs on change. */
  setMode(mode: MarkerMode): void;
  destroy(): void;
}

export function createSailboatMarker(
  map: LeafletMap,
  L: typeof LeafletNs,
  initial: LatLngLiteral
): SailboatMarkerHandle {
  // Size matches the SAILBOAT_HTML_TEMPLATE viewBox (-40 -55 80 100) scaled
  // to 72×90 px. Anchor at [36, 45] puts the lat/lng at the HTML wrapper's
  // geometric center — which is also the rotation origin — so the boat
  // spins in place rather than swinging in an arc around an off-center
  // pivot when the bearing changes.
  const sailIcon = L.divIcon({
    className: 'journey-sailboat-icon',
    html: SAILBOAT_HTML_TEMPLATE,
    iconSize: [72, 90],
    iconAnchor: [36, 45]
  });
  const flyIcon = L.divIcon({
    className: 'journey-sailboat-icon journey-plane-icon',
    html: PLANE_SVG_TEMPLATE,
    iconSize: [72, 72],
    iconAnchor: [36, 36]
  });

  const marker = L.marker(initial, {
    icon: sailIcon,
    zIndexOffset: 1000,
    interactive: false,
    keyboard: false
  }).addTo(map);

  let currentBearing = 0;
  let currentMode: MarkerMode = 'sail';
  let activeTween: gsap.core.Tween | null = null;

  function applyBearing(bearing: number) {
    const el = marker.getElement() as HTMLElement | null;
    if (!el) return;
    const wrapper = el.querySelector<HTMLElement>('.boat-wrapper');
    if (wrapper) {
      wrapper.style.transform = `rotate(${bearing}deg)`;
    }
    currentBearing = bearing;
  }

  function setPositionImmediate(latlng: LatLngLiteral, bearing: number) {
    activeTween?.kill();
    activeTween = null;
    marker.setLatLng(latlng);
    applyBearing(bearing);
  }

  function prefersReducedMotion(): boolean {
    if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') {
      return false;
    }
    return window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  }

  function animateTo(
    latlng: LatLngLiteral,
    bearing: number,
    durationMs: number,
    options?: AnimateToOptions
  ): Promise<void> {
    activeTween?.kill();

    // Reduced motion: snap instantly, no tween.
    if (prefersReducedMotion()) {
      marker.setLatLng(latlng);
      applyBearing(bearing);
      return Promise.resolve();
    }

    const path = options?.path ?? 'linear';

    if (path === 'arc' && options?.from) {
      const arcFrom = options.from;
      const startT = Math.max(0, Math.min(0.999, options.startT ?? 0));
      const tSpan = 1 - startT;
      return new Promise((resolve) => {
        const state = { t: 0 };
        activeTween = gsap.to(state, {
          t: 1,
          duration: Math.max(0.001, durationMs / 1000),
          ease: 'power2.inOut',
          onUpdate: () => {
            // Sample the parabolic arc at the cursor-aligned fraction —
            // position and bearing both come from the curve tangent, so the
            // plane glyph stays aligned with the dashed arc polyline.
            const arcT = startT + state.t * tSpan;
            const sample = flightArcPosition(arcFrom, latlng, arcT);
            marker.setLatLng([sample.position.lat, sample.position.lng]);
            applyBearing(sample.bearing);
          },
          onComplete: () => {
            marker.setLatLng(latlng);
            applyBearing(bearing);
            activeTween = null;
            resolve();
          }
        });
      });
    }

    const start = marker.getLatLng();
    const startBearing = currentBearing;
    const dLat = latlng.lat - start.lat;
    const dLng = latlng.lng - start.lng;
    // Shortest-arc bearing interpolation (handle the 0/360 wrap)
    let dBearing = bearing - startBearing;
    if (dBearing > 180) dBearing -= 360;
    if (dBearing < -180) dBearing += 360;

    return new Promise((resolve) => {
      const state = { t: 0 };
      activeTween = gsap.to(state, {
        t: 1,
        duration: Math.max(0.001, durationMs / 1000),
        ease: 'power2.inOut',
        onUpdate: () => {
          const t = state.t;
          marker.setLatLng([start.lat + dLat * t, start.lng + dLng * t]);
          applyBearing(startBearing + dBearing * t);
        },
        onComplete: () => {
          // Final snap to destination to defend against floating-point drift.
          marker.setLatLng(latlng);
          applyBearing(bearing);
          activeTween = null;
          resolve();
        }
      });
    });
  }

  function setMode(mode: MarkerMode) {
    if (mode === currentMode) return;
    currentMode = mode;
    marker.setIcon(mode === 'fly' ? flyIcon : sailIcon);
    // Re-apply bearing after the DOM element is recreated by setIcon.
    queueMicrotask(() => applyBearing(currentBearing));
  }

  function destroy() {
    activeTween?.kill();
    activeTween = null;
    marker.remove();
  }

  return { marker, setPositionImmediate, animateTo, setMode, destroy };
}
