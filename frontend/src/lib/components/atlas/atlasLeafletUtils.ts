/**
 * Shared Leaflet utilities for Atlas geographic components.
 * Framework-free module — receives `L` (Leaflet namespace) and `map` as params.
 * Follows the VoyageRenderer.ts / JourneySailboatMarker.ts pattern.
 */

import type * as L from 'leaflet';

// Types

/** The Leaflet namespace object obtained from `import('leaflet')`. */
export type LeafletNamespace = typeof L;

export interface AtlasMapOptions {
  center: [number, number];
  zoom: number;
  minZoom?: number;
  maxZoom?: number;
  bounds?: [[number, number], [number, number]];
  scrollWheelZoom?: boolean;
  zoomControl?: boolean;
  dragging?: boolean;
  interactive?: boolean;
}

export interface AtlasMapHandle {
  map: L.Map;
  tileLayer: L.TileLayer;
}

export type PortType = 'port' | 'anchorage' | 'capital';

// Map Factory

/**
 * Creates a dark-themed Leaflet map with CARTO tiles, matching the
 * History Atlas / Journey Globe aesthetic.
 */
export function initAtlasMap(
  container: HTMLElement,
  L: LeafletNamespace,
  options: AtlasMapOptions
): AtlasMapHandle {
  // Prevent white flash while tiles load
  container.style.backgroundColor = '#040816';

  const mapOptions: L.MapOptions & Record<string, unknown> = {
    center: options.center,
    zoom: options.zoom,
    minZoom: options.minZoom ?? 2,
    maxZoom: options.maxZoom ?? 18,
    zoomControl: options.zoomControl ?? true,
    scrollWheelZoom: options.scrollWheelZoom ?? false,
    worldCopyJump: true,
  };

  if (options.interactive === false) {
    mapOptions.dragging = false;
    mapOptions.touchZoom = false;
    mapOptions.doubleClickZoom = false;
    mapOptions.boxZoom = false;
    mapOptions.keyboard = false;
  }

  if (options.dragging !== undefined) {
    mapOptions.dragging = options.dragging;
  }

  const map = L.map(container, mapOptions);

  // Dark nautical-chart tiles (CARTO Dark Matter)
  const tileLayer = L.tileLayer(
    'https://{s}.basemaps.cartocdn.com/dark_all/{z}/{x}/{y}{r}.png',
    {
      attribution: '&copy; <a href="https://carto.com/">CARTO</a>',
      subdomains: 'abcd',
      maxZoom: 19,
      crossOrigin: '',
    }
  ).addTo(map);

  // Fit to bounds if provided
  if (options.bounds) {
    map.fitBounds(options.bounds, { animate: false });
  }

  return { map, tileLayer };
}

// Port Markers

const PORT_STYLES: Record<PortType, { radius: number; fillColor: string; color: string }> = {
  capital:   { radius: 6, fillColor: '#f59e0b', color: '#fde68a' },
  port:      { radius: 5, fillColor: '#e2e8f0', color: '#94a3b8' },
  anchorage: { radius: 4.5, fillColor: '#22c55e', color: '#86efac' },
};

/**
 * Creates a styled circleMarker for a port/anchorage/capital.
 * Returns the marker (already added to the map).
 */
export function createPortMarker(
  L: LeafletNamespace,
  lat: number,
  lng: number,
  name: string,
  type: PortType,
  map: L.Map | L.LayerGroup
): L.CircleMarker {
  const style = PORT_STYLES[type] ?? PORT_STYLES.port;

  const marker = L.circleMarker([lat, lng], {
    radius: style.radius,
    color: style.color,
    fillColor: style.fillColor,
    fillOpacity: 0.9,
    weight: 1.5,
  }).addTo(map);

  marker.bindTooltip(name, {
    direction: 'top',
    offset: [0, -8],
    className: 'atlas-map-tooltip',
  });

  return marker;
}

// Wind Arrow Markers

/**
 * Creates a wind arrow divIcon marker at the given position.
 * Direction is meteorological (degrees wind is FROM).
 * Speed controls arrow size and opacity.
 */
export function createWindArrow(
  L: LeafletNamespace,
  lat: number,
  lng: number,
  direction: number,
  speed: number,
  map: L.Map | L.LayerGroup,
  label?: string,
  color: string = '#38bdf8'
): L.Marker {
  const size = 20 + Math.min(speed, 30) * 0.5;
  const opacity = 0.4 + Math.min(speed, 30) * 0.018;
  // Arrow points in the direction wind is going TO (meteorological convention + 180)
  const toAngle = (direction + 180) % 360;

  const html = `<div style="width:${size}px;height:${size}px;display:flex;align-items:center;justify-content:center;">
    <svg width="${size}" height="${size}" viewBox="0 0 24 24" style="transform:rotate(${toAngle}deg);opacity:${opacity.toFixed(2)};">
      <line x1="12" y1="20" x2="12" y2="4" stroke="${color}" stroke-width="2.5" stroke-linecap="round"/>
      <polygon points="6,10 12,2 18,10" fill="${color}" opacity="0.7"/>
    </svg>
    ${label ? `<span style="position:absolute;top:-14px;left:50%;transform:translateX(-50%);font-size:9px;font-weight:600;color:${color};opacity:0.8;white-space:nowrap;">${label}</span>` : ''}
  </div>`;

  const icon = L.divIcon({
    className: 'atlas-wind-arrow',
    html,
    iconSize: [size, size],
    iconAnchor: [size / 2, size / 2],
  });

  return L.marker([lat, lng], {
    icon,
    interactive: false,
    keyboard: false,
  }).addTo(map);
}

// Control Overlay Isolation

/**
 * Prevents click and scroll events on a DOM element from propagating
 * to the underlying Leaflet map. Use on overlay controls, panels, sliders.
 */
export function disableMapInteraction(element: HTMLElement, L: LeafletNamespace): void {
  L.DomEvent.disableClickPropagation(element);
  L.DomEvent.disableScrollPropagation(element);
}

// Animated Track

export interface AnimatedTrackHandle {
  /** Update visible portion of the track (0 = nothing, 1 = full track). */
  setProgress(t: number): void;
  /** Get the interpolated position at a given progress value. */
  getPosition(t: number): { lat: number; lng: number } | null;
  /** Remove all layers from the map. */
  destroy(): void;
}

/**
 * Creates a graduated-color polyline track on the map.
 * Segments can have different colors (e.g., for hurricane category progression).
 * Returns a handle with setProgress() for animation.
 */
export function createAnimatedTrack(
  L: LeafletNamespace,
  map: L.Map,
  points: Array<{ lat: number; lng: number }>,
  segmentColors?: string[],
  defaultColor: string = '#38bdf8',
  weight: number = 3
): AnimatedTrackHandle {
  const latLngs: [number, number][] = points.map(p => [p.lat, p.lng]);
  const fullPolylines: L.Polyline[] = [];
  let currentProgress = 1;

  // Build full track polylines (one per segment for graduated color)
  if (segmentColors && segmentColors.length === points.length - 1) {
    for (let i = 0; i < points.length - 1; i++) {
      const polyline = L.polyline(
        [[points[i].lat, points[i].lng], [points[i + 1].lat, points[i + 1].lng]],
        {
          color: segmentColors[i],
          weight,
          opacity: 0.8,
          lineCap: 'round',
          lineJoin: 'round',
        }
      ).addTo(map);
      fullPolylines.push(polyline);
    }
  } else {
    const polyline = L.polyline(latLngs, {
      color: defaultColor,
      weight,
      opacity: 0.8,
      lineCap: 'round',
      lineJoin: 'round',
    }).addTo(map);
    fullPolylines.push(polyline);
  }

  function setProgress(t: number) {
    currentProgress = Math.max(0, Math.min(1, t));
    const visibleCount = Math.floor(currentProgress * (points.length - 1));

    if (segmentColors && segmentColors.length === points.length - 1) {
      for (let i = 0; i < fullPolylines.length; i++) {
        fullPolylines[i].setStyle({
          opacity: i <= visibleCount ? 0.8 : 0.15,
        });
      }
    }
  }

  function getPosition(t: number): { lat: number; lng: number } | null {
    if (points.length < 2) return null;
    const clamped = Math.max(0, Math.min(1, t));
    const idx = clamped * (points.length - 1);
    const i = Math.floor(idx);
    const frac = idx - i;
    const p0 = points[Math.min(i, points.length - 1)];
    const p1 = points[Math.min(i + 1, points.length - 1)];
    return {
      lat: p0.lat + (p1.lat - p0.lat) * frac,
      lng: p0.lng + (p1.lng - p0.lng) * frac,
    };
  }

  function destroy() {
    for (const p of fullPolylines) {
      map.removeLayer(p);
    }
    fullPolylines.length = 0;
  }

  return { setProgress, getPosition, destroy };
}

// Tooltip CSS class

/**
 * CSS class name for atlas map tooltips. Components should include matching
 * :global styles or use the History Atlas tooltip classes.
 */
export const ATLAS_TOOLTIP_CLASS = 'atlas-map-tooltip';
