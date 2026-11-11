<script lang="ts">
  import { onMount, onDestroy } from 'svelte';
  import type { SegmentBoat } from '$lib/types/marketMap';

  interface Props {
    boats: readonly SegmentBoat[];
    height?: number;
  }

  let { boats, height = 280 }: Props = $props();

  let container = $state<HTMLDivElement>();
  let map: L.Map | undefined;
  let markerLayer: L.LayerGroup | undefined;
  let leaflet: typeof import('leaflet') | undefined;

  async function ensureMap() {
    if (!container || typeof window === 'undefined') return;
    if (!leaflet) {
      leaflet = await import('leaflet');
      await import('leaflet/dist/leaflet.css');
    }
    if (!map) {
      map = leaflet.map(container, {
        center: [37.8, -96],
        zoom: 3,
        scrollWheelZoom: false,
        attributionControl: false,
      });
      leaflet
        .tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
          maxZoom: 18,
        })
        .addTo(map);
      markerLayer = leaflet.layerGroup().addTo(map);
    }
    redrawMarkers();
  }

  function redrawMarkers() {
    if (!map || !leaflet || !markerLayer) return;
    markerLayer.clearLayers();
    const points: L.LatLngTuple[] = [];
    for (const b of boats) {
      if (b.latitude == null || b.longitude == null) continue;
      const lat = Number(b.latitude);
      const lon = Number(b.longitude);
      if (!Number.isFinite(lat) || !Number.isFinite(lon)) continue;
      points.push([lat, lon]);
      const marker = leaflet.circleMarker([lat, lon], {
        radius: 5,
        weight: 1,
        color: '#0ea5e9',
        fillColor: '#0ea5e9',
        fillOpacity: 0.7,
      });
      marker.bindTooltip(b.title);
      marker.on('click', () => {
        window.location.assign(`/app/boats/${b.boatListingId}`);
      });
      marker.addTo(markerLayer);
    }
    if (points.length > 0) {
      map.fitBounds(leaflet.latLngBounds(points), { padding: [20, 20] });
    }
  }

  $effect(() => {
    void boats;
    if (map) redrawMarkers();
  });

  onMount(() => {
    ensureMap();
  });

  onDestroy(() => {
    map?.remove();
    map = undefined;
    markerLayer = undefined;
  });
</script>

<div
  bind:this={container}
  data-testid="segment-map"
  role="region"
  aria-label="Geographic distribution of boats in this segment"
  class="overflow-hidden rounded-2xl border border-border bg-card"
  style:height={`${height}px`}
></div>
